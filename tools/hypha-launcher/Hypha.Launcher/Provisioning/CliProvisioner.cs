// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Launcher.Provisioning
{
    using System;
    using System.IO;
    using System.IO.Compression;
    using System.Linq;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Net.Http.Json;
    using System.Security.Cryptography;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Ensures the real, full <c>hypha</c> CLI is cached on disk, downloading, checksum-verifying and
    /// extracting it from the pinned <c>tools-v*</c> GitHub release the first time it is needed.
    /// </summary>
    /// <remarks>
    /// Never throws past a public method: any failure here (offline, rate-limited, corrupt download)
    /// means this session's sync is simply skipped, silently, and retried automatically next session:
    /// there is no throttling upstream of this to make a failure here rare enough to be worth alarming
    /// the user over every time.
    /// </remarks>
    public sealed class CliProvisioner
    {
        /// <summary>The suffix of the folder a download is extracted into before it is renamed into the cache.</summary>
        public const string StagingSuffix = ".staging";

        /// <summary>The GitHub repository, <c>owner/name</c>, whose releases carry the CLI builds.</summary>
        private const string Repository = "mycelium-cmbse/mycelium-hypha";

        /// <summary>The client the GitHub API and the asset downloads go through.</summary>
        private readonly HttpClient client;

        /// <summary>
        /// Initializes a new instance of the <see cref="CliProvisioner"/> class.
        /// </summary>
        /// <param name="client">
        /// The client the GitHub API and the asset downloads go through, its base address the API root
        /// (see <see cref="CreateClient"/>).
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="client"/> is <c>null</c>.</exception>
        public CliProvisioner(HttpClient client)
        {
            ArgumentNullException.ThrowIfNull(client);

            this.client = client;
        }

        /// <summary>
        /// Gets why the last <see cref="EnsureAsync"/> returned <c>null</c>, for a person; <c>null</c> when it
        /// returned the executable.
        /// </summary>
        public string? LastFailure { get; private set; }

        /// <summary>Builds an <see cref="HttpClient"/> configured the way GitHub's API requires.</summary>
        /// <remarks>
        /// Authenticates with <c>GITHUB_TOKEN</c>, or else <c>GH_TOKEN</c>, when either is set, and
        /// gives up on a request after 30 seconds.
        /// </remarks>
        /// <returns>The client; the caller owns and disposes it.</returns>
        public static HttpClient CreateClient()
        {
            var client = new HttpClient
            {
                BaseAddress = new Uri("https://api.github.com/"),
                Timeout = TimeSpan.FromSeconds(30),
            };

            client.DefaultRequestHeaders.UserAgent.ParseAdd("mycelium-hypha");
            client.DefaultRequestHeaders.Accept.Add(
                new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

            var token = Environment.GetEnvironmentVariable("GITHUB_TOKEN");
            if (string.IsNullOrWhiteSpace(token))
            {
                token = Environment.GetEnvironmentVariable("GH_TOKEN");
            }

            if (!string.IsNullOrWhiteSpace(token))
            {
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            return client;
        }

        /// <summary>Whether the CLI for this version/RID is already cached, verified against the pinned SHA-256.</summary>
        /// <param name="cache">The cache to look in.</param>
        /// <param name="version">The CLI version.</param>
        /// <param name="rid">The runtime identifier the build targets.</param>
        /// <param name="expectedSha256">The SHA-256 the package pins for the archive, as hexadecimal in either case.</param>
        /// <returns>
        /// <c>true</c> when the executable exists and its <c>.ok</c> marker records that SHA-256: a copy verified
        /// against another archive, such as one the release held before, is not taken for this one.
        /// </returns>
        public static bool IsCached(CacheLayout cache, string version, string rid, string expectedSha256)
        {
            var executable = cache.CliExecutable(version, rid);
            var marker = cache.OkMarker(version, rid);

            executable.Refresh();
            marker.Refresh();

            if (!executable.Exists || !marker.Exists)
            {
                return false;
            }

            try
            {
                return string.Equals(File.ReadAllText(marker.FullName).Trim(), expectedSha256.Trim(), StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>
        /// Ensures the CLI is cached, downloading it if necessary.
        /// </summary>
        /// <remarks>
        /// The archive is checked against the SHA-256 the package pins, not against anything the release itself
        /// says, so an archive replaced in the release afterwards is refused. Every failure is appended to
        /// <see cref="CacheLayout.DownloadErrorLog"/>, and named by <see cref="LastFailure"/>: a download that
        /// fails, and a release or archive that is refused (no asset for the platform, an archive that does not
        /// match the pinned SHA-256, or no executable in the archive).
        /// </remarks>
        /// <param name="cache">The cache the CLI is provisioned into.</param>
        /// <param name="version">The CLI version, whose <c>tools-v&lt;version&gt;</c> release is downloaded.</param>
        /// <param name="rid">The runtime identifier the build targets.</param>
        /// <param name="expectedSha256">The SHA-256 the package pins for the archive, as hexadecimal in either case.</param>
        /// <param name="cancellationToken">Cancels the download.</param>
        /// <returns>The cached executable, or <c>null</c> when it could not be provisioned.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="cache"/> is <c>null</c>.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="version"/>, <paramref name="rid"/> or <paramref name="expectedSha256"/> is <c>null</c>,
        /// empty or white space.
        /// </exception>
        public async Task<FileInfo?> EnsureAsync(
            CacheLayout cache, string version, string rid, string expectedSha256, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(cache);
            ArgumentException.ThrowIfNullOrWhiteSpace(version);
            ArgumentException.ThrowIfNullOrWhiteSpace(rid);
            ArgumentException.ThrowIfNullOrWhiteSpace(expectedSha256);

            var executable = cache.CliExecutable(version, rid);
            this.LastFailure = null;

            if (IsCached(cache, version, rid, expectedSha256))
            {
                return executable;
            }

            try
            {
                var assetName = $"hypha-{version}-{rid}.zip";

                var response = await this.client.GetAsync(
                    $"repos/{Repository}/releases/tags/tools-v{version}", cancellationToken);
                response.EnsureSuccessStatusCode();

                var release = await response.Content.ReadFromJsonAsync(
                    ProvisioningJsonContext.Default.GitHubRelease, cancellationToken);

                var asset = release?.Assets?.FirstOrDefault(
                    candidate => string.Equals(candidate.Name, assetName, StringComparison.Ordinal));

                if (asset?.BrowserDownloadUrl is not { Length: > 0 } downloadUrl)
                {
                    return this.Refuse(cache, $"the release tools-v{version} has no {assetName}");
                }

                // Downloaded and extracted beside the cache under a name of its own, then renamed into place:
                // several clients share HYPHA_HOME, and two launchers starting at once must neither write
                // into one folder together nor overwrite a hypha the other is already running.
                var binDirectory = cache.BinDirectory(version, rid);
                Directory.CreateDirectory(binDirectory.Parent!.FullName);
                ClearAbandonedStaging(binDirectory);

                var stagingPath = $"{binDirectory.FullName}.{Guid.NewGuid():N}{StagingSuffix}";
                var staging = Directory.CreateDirectory(stagingPath);

                try
                {
                    var archivePath = Path.Combine(staging.FullName, assetName + ".download");

                    await using (var archiveStream = File.Create(archivePath))
                    await using (var downloadStream = await this.client.GetStreamAsync(downloadUrl, cancellationToken))
                    {
                        await downloadStream.CopyToAsync(archiveStream, cancellationToken);
                    }

                    if (!VerifySha256(archivePath, expectedSha256))
                    {
                        return this.Refuse(cache, $"{assetName} in the release tools-v{version} did not match the SHA-256 this package pins for it");
                    }

                    await ZipFile.ExtractToDirectoryAsync(
                        archivePath, staging.FullName, overwriteFiles: true, cancellationToken);
                    File.Delete(archivePath);

                    var staged = new FileInfo(Path.Combine(staging.FullName, executable.Name));
                    if (!staged.Exists)
                    {
                        return this.Refuse(cache, $"{assetName} holds no {executable.Name}");
                    }

                    if (!OperatingSystem.IsWindows())
                    {
                        File.SetUnixFileMode(
                            staged.FullName,
                            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                            | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
                            | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
                    }

                    // Written last, only once extraction succeeded: its presence is what IsCached trusts
                    // to skip the network on every later run.
                    await File.WriteAllTextAsync(Path.Combine(staging.FullName, cache.OkMarker(version, rid).Name), expectedSha256, cancellationToken);

                    return this.MoveIntoPlace(staging, binDirectory, cache, version, rid, expectedSha256);
                }
                finally
                {
                    // By its path: once renamed into place, the staging DirectoryInfo names the cache itself.
                    TryDelete(new DirectoryInfo(stagingPath));
                }
            }
            catch (Exception exception) when (
                exception is HttpRequestException or IOException or JsonException
                or TaskCanceledException or InvalidOperationException or UnauthorizedAccessException)
            {
                TryLog(cache, $"{exception.GetType().Name}: {exception.Message}");
                this.LastFailure = $"downloading hypha {version} for {rid} from GitHub failed: {exception.Message}";

                return null;
            }
        }

        /// <summary>
        /// Renames a verified download into the cache, unless another launcher already put one there.
        /// </summary>
        /// <param name="staging">The verified download, with its <c>.ok</c> marker.</param>
        /// <param name="binDirectory">Where it goes.</param>
        /// <param name="cache">The cache.</param>
        /// <param name="version">The CLI version.</param>
        /// <param name="rid">The runtime identifier.</param>
        /// <param name="expectedSha256">The SHA-256 the package pins for the archive.</param>
        /// <returns>The cached executable.</returns>
        /// <exception cref="IOException">The cache holds a folder that is neither verified nor removable.</exception>
        private FileInfo MoveIntoPlace(DirectoryInfo staging, DirectoryInfo binDirectory, CacheLayout cache, string version, string rid, string expectedSha256)
        {
            var executable = cache.CliExecutable(version, rid);

            if (!IsCached(cache, version, rid, expectedSha256))
            {
                // Left by an interrupted run before the rename was used; never a verified one.
                binDirectory.Refresh();
                if (binDirectory.Exists)
                {
                    binDirectory.Delete(recursive: true);
                }

                try
                {
                    staging.MoveTo(binDirectory.FullName);
                }
                catch (IOException) when (IsCached(cache, version, rid, expectedSha256))
                {
                    // Another launcher renamed its own verified copy into place first; that one serves.
                }
            }

            executable.Refresh();
            this.LastFailure = null;

            return executable;
        }

        /// <summary>Removes the temporary folders of downloads that were abandoned an hour ago or more.</summary>
        /// <param name="binDirectory">The cache folder the downloads were for.</param>
        private static void ClearAbandonedStaging(DirectoryInfo binDirectory)
        {
            try
            {
                foreach (var abandoned in binDirectory.Parent!.EnumerateDirectories($"{binDirectory.Name}.*{StagingSuffix}")
                             .Where(folder => folder.LastWriteTimeUtc < DateTime.UtcNow.AddHours(-1)))
                {
                    TryDelete(abandoned);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Only housekeeping.
            }
        }

        /// <summary>Deletes a folder if it still exists, ignoring a failure to.</summary>
        /// <param name="folder">The folder.</param>
        private static void TryDelete(DirectoryInfo folder)
        {
            try
            {
                folder.Refresh();
                if (folder.Exists)
                {
                    folder.Delete(recursive: true);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Cleared by a later run, an hour on.
            }
        }

        /// <summary>Whether the file at <paramref name="path"/> has the SHA256 <paramref name="expectedHex"/>.</summary>
        /// <param name="path">The file to hash.</param>
        /// <param name="expectedHex">The expected digest, as hexadecimal in either case.</param>
        /// <returns><c>true</c> when the digests match.</returns>
        private static bool VerifySha256(string path, string expectedHex)
        {
            using var stream = File.OpenRead(path);
            var actual = Convert.ToHexStringLower(SHA256.HashData(stream));

            return string.Equals(actual, expectedHex, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Refuses a release or an archive: names the reason in <see cref="LastFailure"/> and appends it
        /// to <see cref="CacheLayout.DownloadErrorLog"/>.
        /// </summary>
        /// <param name="cache">The cache whose state folder holds the log.</param>
        /// <param name="reason">Why it was refused.</param>
        /// <returns><c>null</c>, as <see cref="EnsureAsync"/> returns it.</returns>
        private FileInfo? Refuse(CacheLayout cache, string reason)
        {
            TryLog(cache, $"Refused: {reason}");
            this.LastFailure = reason;

            return null;
        }

        /// <summary>
        /// Appends a line to <see cref="CacheLayout.DownloadErrorLog"/>, ignoring any I/O failure in
        /// doing so.
        /// </summary>
        /// <param name="cache">The cache whose state folder holds the log.</param>
        /// <param name="entry">The failure to record, without its time.</param>
        private static void TryLog(CacheLayout cache, string entry)
        {
            try
            {
                cache.StateDirectory.Create();
                File.AppendAllText(
                    cache.DownloadErrorLog.FullName,
                    $"[{DateTimeOffset.UtcNow:O}] {entry}{Environment.NewLine}");
            }
            catch (Exception logging) when (logging is IOException or UnauthorizedAccessException)
            {
                // Nothing more useful to do: this is diagnostic-only, and the session must still exit.
            }
        }
    }
}
