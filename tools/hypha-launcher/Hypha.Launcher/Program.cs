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
    using System.Reflection;
    using System.Runtime.InteropServices;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    using Hypha.Launcher.Provisioning;

    /// <summary>
    /// <c>hypha-launch</c>: the command every client package starts. It finds or provisions the matching
    /// <c>hypha</c>, then runs <c>hypha serve</c> on the same standard input and output, so the client
    /// talks to the server directly. When the user asks for a container, that <c>hypha</c> runs in its
    /// container image instead (<see cref="ContainerEngine"/>).
    /// </summary>
    /// <remarks>
    /// Three ways, depending on what is there. A <c>hypha</c> that is cached (or named by <c>HYPHA_BIN</c>)
    /// inherits the launcher's standard input and output, and the launcher only waits for it. A first start
    /// answers the client at once and downloads meanwhile, then hands over (<see cref="BootstrapServer"/>). A
    /// container is handed over to in the same way, also when its image is there: an engine can stall, or start
    /// and still refuse the container, and only the launcher can then tell the client why.
    /// Without a <c>hypha</c> to start, the launcher answers itself, saying why (<see cref="FallbackServer"/>).
    /// Whatever goes wrong before the client is answered ends in one of those, never in a crash: a client
    /// shows a server that dies at its start only as "failed to start".
    /// </remarks>
    public static class Program
    {
        /// <summary>
        /// How long the client's first message may wait for the container. Asking the engine for an image it has
        /// mostly takes less, and then the client gets the real server's first answer.
        /// </summary>
        private static readonly TimeSpan ContainerGrace = TimeSpan.FromSeconds(3);

        /// <summary>How long ending an engine that is still being asked may take.</summary>
        private static readonly TimeSpan EngineEndTimeout = TimeSpan.FromSeconds(1);

        /// <summary>Starts the server, or the launcher's own server when there is no <c>hypha</c> to start yet.</summary>
        /// <param name="args">Passed on to <c>hypha serve</c>, such as <c>--log-level Debug</c>.</param>
        /// <returns><c>hypha serve</c>'s exit code; 0 once the launcher's own server's client has gone.</returns>
        public static async Task<int> Main(string[] args)
        {
            ArgumentNullException.ThrowIfNull(args);

            var rid = RuntimeInformation.RuntimeIdentifier;
            using var client = CliProvisioner.CreateClient();
            var launch = new Launch(Environment.GetEnvironmentVariable, Environment.GetFolderPath, new CliProvisioner(client));

            var folder = new DirectoryInfo(AppContext.BaseDirectory);
            LaunchTarget located;
            try
            {
                located = launch.Locate(folder, rid);
            }
            catch (Exception exception)
            {
                located = LaunchTarget.Missing($"the launcher could not look for hypha ({exception.GetType().Name}: {exception.Message}). Reinstall the package, or set {Launch.BinVariable} to an installed hypha {Launch.MinimumVersion} or later.");
            }

            var version = located.Version ?? LauncherVersion;
            var failure = located.Failure;

            var environment = launch.ServerEnvironment(folder);

            if (located.Executable is { } executable)
            {
                try
                {
                    return await ServeAsync(located, args, environment);
                }
                catch (Win32Exception exception)
                {
                    // Nothing has reached the client yet, so the launcher can still answer it.
                    failure = StartFailure.Describe(
                        executable.FullName,
                        exception,
                        $"Reinstall the package, or set {Launch.BinVariable} to a hypha {Launch.MinimumVersion} or later that runs on this machine.",
                        OperatingSystem.IsWindows());
                }
            }

            var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
            using var input = new StreamReader(Console.OpenStandardInput(), encoding);
            await using var output = new StreamWriter(Console.OpenStandardOutput(), encoding);

            if (located.NeedsDownload)
            {
                var inContainer = located.Image is not null;
                await Console.Error.WriteLineAsync(
                    $"hypha-launch: {(inContainer ? $"starting hypha {version} in a container" : $"downloading hypha {version} for {rid}")}, then handing over to it");

                var options = new BootstrapOptions(
                    version,
                    inContainer
                        ? $"hypha {version} is being started in a container. The first time its image is downloaded, which can take a few minutes. If it gets no further, check that the container engine is running."
                        : $"hypha {version} is being downloaded, which takes up to a minute or so.")
                {
                    Grace = inContainer ? ContainerGrace : TimeSpan.Zero,
                    OffersSkills = launch.OffersSkills(folder),
                };

                using var gone = new CancellationTokenSource();
                var download = launch.DownloadAsync(located, folder, rid, inContainer ? gone.Token : CancellationToken.None);
                var exitCode = await BootstrapServer.RunAsync(
                    input, output, download, downloaded => StartRedirected(downloaded, args, environment, encoding), options);

                if (!download.IsCompleted)
                {
                    // The client left first: an engine that was asked for the image and never answers must not stay behind.
                    await gone.CancelAsync();
                    await Task.WhenAny(download, Task.Delay(EngineEndTimeout));
                }

                return exitCode;
            }

            await Console.Error.WriteLineAsync($"hypha-launch: {failure}");
            await FallbackServer.RunAsync(input, output, failure!, version);

            return 0;
        }

        /// <summary>Gets the launcher's own version, reported when the package names no <c>hypha</c> version.</summary>
        private static string LauncherVersion =>
            typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";

        /// <summary>
        /// Runs <c>hypha serve</c>, which inherits the launcher's standard input, output and error, and waits
        /// for it: the client closing standard input ends it.
        /// </summary>
        /// <param name="target">The <c>hypha</c> to start.</param>
        /// <param name="args">Passed on after <c>serve</c>.</param>
        /// <param name="environment">The variables to start it with, besides the launcher's own.</param>
        /// <returns>Its exit code.</returns>
        /// <exception cref="Win32Exception">The executable could not be started.</exception>
        private static async Task<int> ServeAsync(LaunchTarget target, string[] args, IReadOnlyDictionary<string, string> environment)
        {
            using var serve = Process.Start(Serve(target, args, environment))
                ?? throw new InvalidOperationException($"{target.Executable!.FullName} did not start");

            await serve.WaitForExitAsync();

            return serve.ExitCode;
        }

        /// <summary>
        /// Starts <c>hypha serve</c> with its standard input, output and error redirected, for the bootstrap
        /// server to hand the session over to.
        /// </summary>
        /// <param name="target">The <c>hypha</c> to start.</param>
        /// <param name="args">Passed on after <c>serve</c>.</param>
        /// <param name="environment">The variables to start it with, besides the launcher's own.</param>
        /// <param name="encoding">The protocol's encoding, UTF-8 without a byte order mark.</param>
        /// <returns>The started process.</returns>
        /// <exception cref="Win32Exception">The executable could not be started.</exception>
        private static Process StartRedirected(LaunchTarget target, string[] args, IReadOnlyDictionary<string, string> environment, Encoding encoding)
        {
            var start = Serve(target, args, environment);
            start.RedirectStandardInput = true;
            start.RedirectStandardOutput = true;
            start.RedirectStandardError = true;
            start.StandardInputEncoding = encoding;
            start.StandardOutputEncoding = encoding;

            return Process.Start(start) ?? throw new Win32Exception($"{target.Executable!.FullName} did not start");
        }

        /// <summary>The start of <c>hypha serve</c> with the launcher's arguments.</summary>
        /// <param name="target">The <c>hypha</c> to start.</param>
        /// <param name="args">Passed on after <c>serve</c>.</param>
        /// <param name="environment">The variables to start it with, besides the launcher's own.</param>
        /// <returns>The start information.</returns>
        private static ProcessStartInfo Serve(LaunchTarget target, string[] args, IReadOnlyDictionary<string, string> environment)
        {
            var start = new ProcessStartInfo(target.Executable!.FullName) { UseShellExecute = false };
            foreach (var argument in (target.Arguments ?? []).Append("serve").Concat(args))
            {
                start.ArgumentList.Add(argument);
            }

            foreach (var (name, value) in environment)
            {
                start.Environment[name] = value;
            }

            return start;
        }
    }
}
