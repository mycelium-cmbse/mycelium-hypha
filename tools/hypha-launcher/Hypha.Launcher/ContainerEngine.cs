// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Launcher
{
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Runs <c>hypha</c> in its container image with Podman or Docker, for a machine whose security policy
    /// blocks the executable the launcher would download.
    /// </summary>
    /// <remarks>
    /// Only when the user asks for it, through <see cref="Variable"/> or the client package's setting that fills
    /// it in: a program that is blocked is not started in another way on the launcher's own initiative. The
    /// image is the one the package pins by its digest, as it pins the hash of each archive.
    /// </remarks>
    internal sealed class ContainerEngine
    {
        /// <summary>The environment variable that asks for the container.</summary>
        public const string Variable = "HYPHA_CONTAINER";

        /// <summary>The volume that keeps the installed releases, the one the documentation uses too.</summary>
        public const string Volume = "mycelium-hypha";

        /// <summary>What precedes the digest in the name of a pinned image.</summary>
        private const string DigestMarker = "@sha256:";

        /// <summary>The engines, in the order they are looked for.</summary>
        private static readonly string[] Engines = ["podman", "docker"];

        /// <summary>The values that ask for whichever engine is there.</summary>
        private static readonly string[] On = ["on", "true", "yes", "1"];

        /// <summary>The values that ask for none.</summary>
        private static readonly string[] Off = ["off", "false", "no", "0"];

        /// <summary>
        /// The variables <c>hypha</c> reads that are passed on into the container, by name only, so that no
        /// token shows in the process list.
        /// </summary>
        private static readonly string[] PassedOn = ["GITHUB_TOKEN", "GH_TOKEN", "HTTPS_PROXY", "HTTP_PROXY", "NO_PROXY", Launch.SkillsVariable];

        /// <summary>
        /// Where the engines are on macOS and Linux when a client started from the desktop has a <c>PATH</c>
        /// without them.
        /// </summary>
        private static readonly string[] UnixFolders = ["/usr/local/bin", "/opt/homebrew/bin", "/opt/podman/bin", "/usr/bin"];

        /// <summary>How long an engine may take to say whether it has the image.</summary>
        private static readonly TimeSpan InspectTimeout = TimeSpan.FromSeconds(10);

        /// <summary>Reads an environment variable.</summary>
        private readonly Func<string, string?> getEnvironmentVariable;

        /// <summary>Initializes a new instance of the <see cref="ContainerEngine"/> class.</summary>
        /// <param name="getEnvironmentVariable">Reads an environment variable.</param>
        /// <exception cref="ArgumentNullException"><paramref name="getEnvironmentVariable"/> is <c>null</c>.</exception>
        public ContainerEngine(Func<string, string?> getEnvironmentVariable)
        {
            ArgumentNullException.ThrowIfNull(getEnvironmentVariable);

            this.getEnvironmentVariable = getEnvironmentVariable;
        }

        /// <summary>Gets a value indicating whether <see cref="Variable"/> asks for the container.</summary>
        /// <remarks>
        /// A value that still is a client's placeholder, <c>${...}</c>, is a setting the client did not fill in,
        /// so it asks for nothing.
        /// </remarks>
        public bool IsRequested =>
            this.Setting is { Length: > 0 } setting
            && !setting.StartsWith("${", StringComparison.Ordinal)
            && !Off.Contains(setting, StringComparer.OrdinalIgnoreCase);

        /// <summary>Gets what <see cref="Variable"/> is set to, without surrounding blanks.</summary>
        private string? Setting => this.getEnvironmentVariable(Variable)?.Trim();

        /// <summary>Whether a package pins an image by its digest, rather than by a name that can move.</summary>
        /// <param name="image">The image the package names.</param>
        /// <returns><c>true</c> when the name ends in a SHA-256 digest.</returns>
        public static bool IsPinned(string? image)
        {
            var at = image?.IndexOf(DigestMarker, StringComparison.Ordinal) ?? -1;

            return at > 0
                   && char.IsAsciiLetterOrDigit(image![0])
                   && image.Length == at + DigestMarker.Length + 64
                   && image[(at + DigestMarker.Length)..].All(char.IsAsciiHexDigitLower);
        }

        /// <summary>Finds the engine <see cref="Variable"/> asks for.</summary>
        /// <param name="failure">Why there is none, and how to fix it; <c>null</c> when there is one.</param>
        /// <returns>The engine's executable, or <c>null</c>.</returns>
        public FileInfo? Find(out string? failure)
        {
            var setting = this.Setting ?? string.Empty;
            var wanted = On.Contains(setting, StringComparer.OrdinalIgnoreCase)
                ? Engines
                : Engines.Where(engine => engine.Equals(setting, StringComparison.OrdinalIgnoreCase)).ToArray();

            if (wanted.Length == 0)
            {
                failure = $"{Variable} is '{setting}', but can only be on, off, podman or docker.";

                return null;
            }

            // Looked up here rather than by the operating system, which on Windows would also start a podman.exe
            // from the folder the client happens to run in.
            var folders = (this.getEnvironmentVariable("PATH") ?? string.Empty)
                .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(folder => folder.Trim('"'))
                .Where(Path.IsPathFullyQualified)
                .Concat(OperatingSystem.IsWindows() ? [] : UnixFolders)
                .ToList();

            var found = wanted
                .SelectMany(engine => folders.Select(folder => new FileInfo(Path.Combine(folder, OperatingSystem.IsWindows() ? engine + ".exe" : engine))))
                .FirstOrDefault(file => file.Exists);

            failure = found is null
                ? $"hypha is set to run in a container, but {string.Join(" or ", wanted)} was not found on the PATH. "
                  + "Install it, restart the client, or turn the setting off."
                : null;

            return found;
        }

        /// <summary>Whether the engine has an image already, so that it can be started at once.</summary>
        /// <param name="engine">The engine.</param>
        /// <param name="image">The pinned image.</param>
        /// <param name="patience">How long it may take to say so; ten seconds when <c>null</c>.</param>
        /// <param name="cancellationToken">Stops asking.</param>
        /// <returns><c>true</c> when it has; <c>false</c> when it has not, or cannot be asked.</returns>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
        public static async Task<bool> HasImageAsync(FileInfo engine, string image, TimeSpan? patience = null, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(engine);
            ArgumentException.ThrowIfNullOrWhiteSpace(image);

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(patience ?? InspectTimeout);

            try
            {
                return (await RunAsync(engine, ["image", "inspect", image], timeout.Token)).ExitCode == 0;
            }
            catch (Exception exception) when ((exception is OperationCanceledException && !cancellationToken.IsCancellationRequested) || exception is Win32Exception)
            {
                // Whatever is wrong, pulling the image meets it too, and that failure reaches the user.
                return false;
            }
        }

        /// <summary>Pulls an image.</summary>
        /// <param name="engine">The engine.</param>
        /// <param name="image">The pinned image.</param>
        /// <param name="cancellationToken">Stops waiting for it.</param>
        /// <returns>Why it could not be pulled, in the engine's own words; <c>null</c> once it is there.</returns>
        public static async Task<string?> PullAsync(FileInfo engine, string image, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(engine);
            ArgumentException.ThrowIfNullOrWhiteSpace(image);

            try
            {
                var (exitCode, error) = await RunAsync(engine, ["pull", "--quiet", image], cancellationToken);

                return exitCode == 0
                    ? null
                    : error.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault() ?? $"exit code {exitCode}";
            }
            catch (Win32Exception exception)
            {
                return exception.Message;
            }
        }

        /// <summary>The engine's arguments that start <c>hypha</c> in the image, up to <c>hypha</c>'s own.</summary>
        /// <param name="image">The pinned image.</param>
        /// <param name="environment">Variables to set in the container, besides the ones passed on from this machine.</param>
        /// <returns>The arguments.</returns>
        public IReadOnlyList<string> RunArguments(string image, IReadOnlyDictionary<string, string> environment)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(image);
            ArgumentNullException.ThrowIfNull(environment);

            return
            [
                "run", "-i", "--rm",
                "--read-only", "--tmpfs", "/tmp:exec", "--cap-drop=all", "--security-opt=no-new-privileges",
                "-v", $"{Volume}:/data",
                .. PassedOn.Where(name => !string.IsNullOrEmpty(this.getEnvironmentVariable(name))).SelectMany(name => new[] { "-e", name }),
                .. environment.SelectMany(variable => new[] { "-e", $"{variable.Key}={variable.Value}" }),
                image,
            ];
        }

        /// <summary>Runs the engine, away from the client's standard input and output.</summary>
        /// <param name="engine">The engine.</param>
        /// <param name="arguments">Its arguments.</param>
        /// <param name="cancellationToken">Ends it.</param>
        /// <returns>Its exit code and what it wrote to standard error.</returns>
        /// <exception cref="Win32Exception">The engine could not be started.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
        private static async Task<(int ExitCode, string Error)> RunAsync(FileInfo engine, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
        {
            var start = new ProcessStartInfo(engine.FullName, arguments)
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            using var process = Process.Start(start) ?? throw new Win32Exception($"{engine.FullName} did not start");
            process.StandardInput.Close();

            try
            {
                var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
                var error = process.StandardError.ReadToEndAsync(cancellationToken);
                await process.WaitForExitAsync(cancellationToken);
                await output;

                return (process.ExitCode, await error);
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                throw;
            }
        }
    }
}
