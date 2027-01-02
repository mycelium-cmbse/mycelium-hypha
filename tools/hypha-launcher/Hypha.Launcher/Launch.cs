// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Launcher
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;

    using Hypha.Launcher.Provisioning;

    /// <summary>
    /// Finds the <c>hypha</c> a client package starts: <c>HYPHA_BIN</c> when it is set, otherwise the
    /// version <c>bin/hypha-launch.json</c> names, provisioned into <c>HYPHA_HOME/bin/</c>.
    /// </summary>
    /// <remarks>
    /// It resolves the package from its own location and <c>HYPHA_HOME</c> itself, and never reads a
    /// client's path variables (<c>CLAUDE_PLUGIN_ROOT</c> and the like), so one launcher serves every
    /// package format.
    /// </remarks>
    internal sealed class Launch
    {
        /// <summary>The environment variable naming a <c>hypha</c> to start instead of provisioning one.</summary>
        public const string BinVariable = "HYPHA_BIN";

        /// <summary>The first <c>hypha</c> that has <c>serve</c>; an older one prints its help on standard output instead.</summary>
        public const string MinimumVersion = "2.0.0";

        /// <summary>How many folders above the launcher <c>bin/hypha-launch.json</c> may be: <c>bin/</c> on Windows, <c>bin/&lt;rid&gt;/</c> elsewhere.</summary>
        private const int ManifestSearchDepth = 3;

        /// <summary>The variable that turns the skills <c>hypha serve</c> offers off; an older <c>hypha</c> ignores it.</summary>
        public const string SkillsVariable = "HYPHA_SKILLS";

        /// <summary>The folder of a client package that holds its skills, beside <c>bin/</c>.</summary>
        private const string SkillsFolder = "skills";

        /// <summary>Reads an environment variable.</summary>
        private readonly Func<string, string?> getEnvironmentVariable;

        /// <summary>Resolves a special folder to its path.</summary>
        private readonly Func<Environment.SpecialFolder, string> getFolderPath;

        /// <summary>Downloads and verifies a <c>hypha</c> release.</summary>
        private readonly CliProvisioner provisioner;

        /// <summary>Runs <c>hypha</c> in a container, when the user asks for that.</summary>
        private readonly ContainerEngine containers;

        /// <summary>Initializes a new instance of the <see cref="Launch"/> class.</summary>
        /// <param name="getEnvironmentVariable">Reads an environment variable.</param>
        /// <param name="getFolderPath">Resolves a special folder to its path.</param>
        /// <param name="provisioner">Downloads and verifies a <c>hypha</c> release.</param>
        /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
        public Launch(Func<string, string?> getEnvironmentVariable, Func<Environment.SpecialFolder, string> getFolderPath, CliProvisioner provisioner)
        {
            ArgumentNullException.ThrowIfNull(getEnvironmentVariable);
            ArgumentNullException.ThrowIfNull(getFolderPath);
            ArgumentNullException.ThrowIfNull(provisioner);

            this.getEnvironmentVariable = getEnvironmentVariable;
            this.getFolderPath = getFolderPath;
            this.provisioner = provisioner;
            this.containers = new ContainerEngine(getEnvironmentVariable);
        }

        /// <summary>Finds <c>bin/hypha-launch.json</c> above the launcher.</summary>
        /// <param name="baseDirectory">The launcher's own folder.</param>
        /// <returns>The manifest, or <c>null</c> when none is within reach.</returns>
        public static FileInfo? FindManifest(DirectoryInfo baseDirectory)
        {
            ArgumentNullException.ThrowIfNull(baseDirectory);

            var folder = baseDirectory;
            for (var depth = 0; depth < ManifestSearchDepth && folder is not null; depth++, folder = folder.Parent)
            {
                var manifest = new FileInfo(Path.Combine(folder.FullName, LaunchManifest.FileName));
                if (manifest.Exists)
                {
                    return manifest;
                }
            }

            return null;
        }

        /// <summary>Reads the version a manifest names.</summary>
        /// <param name="manifest">The manifest.</param>
        /// <returns>The version, or <c>null</c> when the manifest names none or cannot be read.</returns>
        public static string? ReadVersion(FileInfo manifest) =>
            Read(manifest) is { HyphaVersion: { } version } && !string.IsNullOrWhiteSpace(version) ? version.Trim() : null;

        /// <summary>Reads the SHA-256 a manifest pins for one platform's archive.</summary>
        /// <param name="manifest">The manifest.</param>
        /// <param name="rid">The runtime identifier, such as <c>win-x64</c>.</param>
        /// <returns>The SHA-256 as hexadecimal, or <c>null</c> when the manifest pins none for that platform or cannot be read.</returns>
        public static string? ReadSha256(FileInfo manifest, string rid)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(rid);

            return Read(manifest)?.Sha256 is { } pinned && pinned.TryGetValue(rid, out var sha256) && !string.IsNullOrWhiteSpace(sha256)
                ? sha256.Trim()
                : null;
        }

        /// <summary>
        /// The variables to start <c>hypha</c> with, besides the launcher's own: a package that carries the skills
        /// turns off the ones the server offers, or its user would see each of them twice.
        /// </summary>
        /// <param name="baseDirectory">The launcher's own folder, where the package's <c>bin/</c> is.</param>
        /// <returns>The variables; none when the package has no skills, or the user decided about them already.</returns>
        public IReadOnlyDictionary<string, string> ServerEnvironment(DirectoryInfo baseDirectory)
        {
            ArgumentNullException.ThrowIfNull(baseDirectory);

            var package = FindManifest(baseDirectory)?.Directory?.Parent;
            var turnedOff = package is not null
                            && Directory.Exists(Path.Combine(package.FullName, SkillsFolder))
                            && string.IsNullOrWhiteSpace(this.getEnvironmentVariable(SkillsVariable));

            return turnedOff ? new Dictionary<string, string> { [SkillsVariable] = "off" } : new Dictionary<string, string>();
        }

        /// <summary>Whether the <c>hypha</c> started with <see cref="ServerEnvironment"/> offers its skills to the client.</summary>
        /// <param name="baseDirectory">The launcher's own folder, where the package's <c>bin/</c> is.</param>
        /// <returns><c>false</c> when they are turned off.</returns>
        public bool OffersSkills(DirectoryInfo baseDirectory) =>
            !string.Equals(
                this.ServerEnvironment(baseDirectory).GetValueOrDefault(SkillsVariable) ?? this.getEnvironmentVariable(SkillsVariable)?.Trim(),
                "off",
                StringComparison.OrdinalIgnoreCase);

        /// <summary>Finds, or provisions, the <c>hypha</c> to start.</summary>
        /// <param name="baseDirectory">The launcher's own folder, where the package's <c>bin/</c> is.</param>
        /// <param name="rid">The runtime identifier of this platform, such as <c>win-x64</c>.</param>
        /// <param name="cancellationToken">Cancels a download.</param>
        /// <returns>The executable, or why there is none and how to fix it.</returns>
        public async Task<LaunchTarget> FindAsync(DirectoryInfo baseDirectory, string rid, CancellationToken cancellationToken = default)
        {
            var located = this.Locate(baseDirectory, rid);

            return located.NeedsDownload ? await this.DownloadAsync(located, baseDirectory, rid, cancellationToken) : located;
        }

        /// <summary>
        /// Finds the <c>hypha</c> to start without the network: <c>HYPHA_BIN</c>, or the version the package
        /// names when it is cached already; otherwise the download it still needs, or why there is none. It asks no
        /// container engine anything, since one that stalls would keep the client waiting: whether the image is
        /// there is for <see cref="DownloadAsync"/> to find out.
        /// </summary>
        /// <param name="baseDirectory">The launcher's own folder, where the package's <c>bin/</c> is.</param>
        /// <param name="rid">The runtime identifier of this platform, such as <c>win-x64</c>.</param>
        /// <returns>The executable, the pending download, or why there is none and how to fix it.</returns>
        public LaunchTarget Locate(DirectoryInfo baseDirectory, string rid)
        {
            ArgumentNullException.ThrowIfNull(baseDirectory);
            ArgumentException.ThrowIfNullOrWhiteSpace(rid);

            if (this.getEnvironmentVariable(BinVariable)?.Trim() is { Length: > 0 } configured)
            {
                // A relative path would be resolved against whatever folder the client starts the server
                // in, which differs between clients and between their sessions.
                if (!Path.IsPathFullyQualified(configured))
                {
                    return LaunchTarget.Missing(
                        $"{BinVariable} must be an absolute path to an installed hypha {MinimumVersion} or later, but is '{configured}'. "
                        + "Give its full path, or unset it to let the launcher download one.");
                }

                var executable = new FileInfo(configured);

                return executable.Exists
                    ? LaunchTarget.Found(executable, null)
                    : LaunchTarget.Missing($"{BinVariable} names '{configured}', which does not exist. Point it at an installed hypha {MinimumVersion} or later, or unset it to let the launcher download one.");
            }

            var manifest = FindManifest(baseDirectory);
            var version = manifest is null ? null : ReadVersion(manifest);
            if (version is null)
            {
                return LaunchTarget.Missing(
                    $"this package carries no {LaunchManifest.FileName} naming the hypha version to start, so it is damaged. "
                    + $"Reinstall it, or set {BinVariable} to an installed hypha {MinimumVersion} or later.");
            }

            if (this.containers.IsRequested)
            {
                return this.LocateImage(manifest!, version);
            }

            DirectoryInfo home;
            try
            {
                home = HomeFolder.Resolve(this.getEnvironmentVariable, this.getFolderPath);
            }
            catch (InvalidOperationException exception)
            {
                return LaunchTarget.Missing($"{exception.Message}.", version);
            }

            // Without a pinned SHA-256 there is nothing outside the release to check a download against,
            // so no archive is trusted, not even one cached before.
            var sha256 = ReadSha256(manifest!, rid);
            if (sha256 is null)
            {
                return LaunchTarget.Missing(
                    $"this package pins no SHA-256 for the hypha {version} archive for {rid}, so a download of it cannot be checked. "
                    + $"Update the package, or install hypha {MinimumVersion} or later yourself and set {BinVariable} to it.",
                    version);
            }

            var cache = new CacheLayout(home, CacheLayout.ComputeInstallKey(manifest!.DirectoryName!));

            return CliProvisioner.IsCached(cache, version, rid, sha256)
                ? LaunchTarget.Found(cache.CliExecutable(version, rid), version)
                : LaunchTarget.Pending(version, cache, sha256);
        }

        /// <summary>Finds the container image of the version a package names.</summary>
        /// <param name="manifest">The package's manifest.</param>
        /// <param name="version">The version it names.</param>
        /// <returns>The image to start, or why there is none.</returns>
        private LaunchTarget LocateImage(FileInfo manifest, string version)
        {
            var image = Read(manifest)?.Image;
            if (!ContainerEngine.IsPinned(image))
            {
                return LaunchTarget.Missing(
                    $"hypha is set to run in a container, but this package pins no container image of hypha {version}. "
                    + "Update the package, or turn the setting off.",
                    version);
            }

            var engine = this.containers.Find(out var failure);
            if (engine is null)
            {
                return LaunchTarget.Missing(failure!, version);
            }

            return LaunchTarget.PendingImage(version, engine, image!);
        }

        /// <summary>The container to start once its image is there.</summary>
        /// <param name="baseDirectory">The launcher's own folder.</param>
        /// <param name="engine">The container engine.</param>
        /// <param name="image">The image.</param>
        /// <param name="version">The version in it.</param>
        /// <returns>The target.</returns>
        private LaunchTarget InContainer(DirectoryInfo baseDirectory, FileInfo engine, string image, string version) =>
            LaunchTarget.InContainer(engine, this.containers.RunArguments(image, this.ServerEnvironment(baseDirectory)), version);

        /// <summary>Reads a manifest.</summary>
        /// <param name="manifest">The manifest.</param>
        /// <returns>The manifest, or <c>null</c> when it cannot be read.</returns>
        private static LaunchManifest? Read(FileInfo manifest)
        {
            ArgumentNullException.ThrowIfNull(manifest);

            try
            {
                return JsonSerializer.Deserialize(File.ReadAllText(manifest.FullName), LauncherJsonContext.Default.LaunchManifest);
            }
            catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>Downloads the version a <see cref="Locate"/> result still needs, or pulls its image unless the engine has it.</summary>
        /// <param name="pending">The pending download.</param>
        /// <param name="baseDirectory">The launcher's own folder, where the package's <c>bin/</c> is.</param>
        /// <param name="rid">The runtime identifier of this platform.</param>
        /// <param name="cancellationToken">
        /// Cancels a download, or asking the engine for an image. A pull that has begun goes on, so that the next
        /// start finds the image.
        /// </param>
        /// <returns>The executable, or why there is none and how to fix it; an exception only when cancelled.</returns>
        /// <exception cref="ArgumentException"><paramref name="pending"/> needs no download.</exception>
        public async Task<LaunchTarget> DownloadAsync(LaunchTarget pending, DirectoryInfo baseDirectory, string rid, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(pending);
            if (!pending.NeedsDownload)
            {
                throw new ArgumentException("the target needs no download", nameof(pending));
            }

            var version = pending.Version!;

            if (pending is { Engine: { } engine, Image: { } image })
            {
                var refusal = await ContainerEngine.HasImageAsync(engine, image, cancellationToken: cancellationToken)
                    ? null
                    : await ContainerEngine.PullAsync(engine, image, CancellationToken.None);

                return refusal is null
                    ? this.InContainer(baseDirectory, engine, image, version)
                    : LaunchTarget.Missing(
                        $"the container image of hypha {version} could not be pulled with {Path.GetFileNameWithoutExtension(engine.Name)}: {refusal.TrimEnd('.')}. "
                        + "Check the network connection and that the container engine is running (podman machine start, or Docker Desktop), then "
                        + "restart this server in the client. To run hypha without a container, turn the setting off.",
                        version);
            }

            FileInfo? found;
            string? reason;
            try
            {
                found = await this.provisioner.EnsureAsync(pending.Cache!, version, rid, pending.Sha256!, cancellationToken);
                reason = this.provisioner.LastFailure;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Whatever went wrong, the client is told through hypha_status rather than left without a server.
                found = null;
                reason = exception.Message;
            }

            return found is not null
                ? LaunchTarget.Found(found, version)
                : LaunchTarget.Missing(
                    $"hypha {version} for {rid} could not be downloaded: {reason ?? "the download failed"}. "
                    + "Check the network connection, and a proxy through HTTPS_PROXY if one is needed; an unauthenticated GitHub "
                    + $"API allows 60 requests an hour, so set GITHUB_TOKEN if that is the limit met. Or install hypha {MinimumVersion} "
                    + $"or later yourself and set {BinVariable} to it.",
                    version);
        }
    }
}
