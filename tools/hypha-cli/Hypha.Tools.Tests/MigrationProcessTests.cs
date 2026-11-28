// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Tools.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;

    using Hypha.Knowledge.Hosting;
    using Hypha.Knowledge.Layout;
    using Hypha.Knowledge.Migration;
    using Hypha.Knowledge.Releases;

    using Microsoft.Extensions.Logging.Abstractions;

    using ModelContextProtocol.Client;

    // The one-time copy into an empty HYPHA_HOME, through a real hypha process, as Program.Run starts it
    // before a verb, or beside serve. HYPHA_HOME and the Claude configuration folder (CLAUDE_CONFIG_DIR) are
    // scratch folders, and so, on Linux, are the editors' settings (XDG_CONFIG_HOME). On Windows and macOS
    // the editors' settings are the roaming application data folder and ~/Library/Application Support,
    // which XDG_CONFIG_HOME does not move: the migration only reads them, and may copy in what a real
    // VS Code extension installed there, so these tests tell the plugin's copy by the commit it records.
    [TestFixture]
    public class MigrationProcessTests
    {
        private const string Tag = "2026-05";

        private DirectoryInfo workspace = null!;

        [SetUp]
        public void SetUp() => this.workspace = Directory.CreateTempSubdirectory("hypha-migration-");

        [TearDown]
        public void TearDown() => this.workspace.Delete(recursive: true);

        [Test]
        public async Task The_first_verb_against_an_empty_home_copies_in_what_the_plugin_installed_and_answers_from_it()
        {
            var home = this.Folder("home");
            var claude = this.Folder("claude");
            var plugin = new KnowledgeLayout(new DirectoryInfo(Path.Combine(claude.FullName, "plugins", "cache", "marketplace", LegacyInstallLocator.PluginName, "1.5.0")));
            new TemporaryInstall(plugin).Release(Tag);

            var (exitCode, output, error) = await this.Run(["list"], home, claude);

            Assert.Multiple(() =>
            {
                Assert.That(exitCode, Is.Zero, error);
                Assert.That(output, Does.Contain(Tag), "list answers from the copy");
                Assert.That(CopiedCommit(home), Is.EqualTo(TemporaryInstall.PluginCommit), "HYPHA_HOME records the plugin's copy");
                Assert.That(plugin.InstalledTags, Does.Contain(Tag), "the plugin's own install is left as it was");
            });
        }

        [Test]
        public async Task Under_serve_the_copy_runs_beside_the_server_so_a_client_connects_at_once()
        {
            var home = this.Folder("home");
            var claude = this.Folder("claude");
            var plugin = new KnowledgeLayout(new DirectoryInfo(Path.Combine(claude.FullName, "plugins", "cache", "marketplace", LegacyInstallLocator.PluginName, "1.5.0")));
            new TemporaryInstall(plugin).Release(Tag);

            // Held here, the lock on HYPHA_HOME keeps the copy waiting, so a server that copied before it
            // answered could not answer until the lock is released.
            var held = await new ReleaseOperationLock(new KnowledgeLayout(home), new SystemProcessProbe(), NullLogger<ReleaseOperationLock>.Instance)
                .AcquireAsync();

            var transport = new StdioClientTransport(new StdioClientTransportOptions
            {
                Name = "hypha",
                Command = "dotnet",
                Arguments = [Path.Combine(AppContext.BaseDirectory, "hypha.dll"), "serve", "--no-logo"],
                WorkingDirectory = this.Folder("elsewhere").FullName,
                EnvironmentVariables = this.Environment(home, claude),
            });

            await using var server = await McpClient.CreateAsync(transport).WaitAsync(TimeSpan.FromMinutes(1));
            var copiedWhileConnecting = CopiedCommit(home);
            await held.DisposeAsync();

            var deadline = DateTime.UtcNow.AddMinutes(1);
            while (CopiedCommit(home) is null && DateTime.UtcNow < deadline)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(200));
            }

            Assert.Multiple(() =>
            {
                Assert.That(copiedWhileConnecting, Is.Null, "the client connected before the copy ran");
                Assert.That(CopiedCommit(home), Is.EqualTo(TemporaryInstall.PluginCommit), "the copy ran once the lock was free");
            });
        }

        // The commit HYPHA_HOME records for the release, or null before it is copied in.
        private static string? CopiedCommit(DirectoryInfo home) =>
            VersionManifestFile.ReadIfPresent(new KnowledgeLayout(home).VersionManifest.FullName)?
                .Versions.FirstOrDefault(version => version.Tag == Tag)?.Release.Commit;

        private Dictionary<string, string?> Environment(DirectoryInfo home, DirectoryInfo claude) => new()
        {
            [HyphaHome.EnvironmentVariable] = home.FullName,
            ["CLAUDE_CONFIG_DIR"] = claude.FullName,
            ["XDG_CONFIG_HOME"] = this.Folder("config").FullName,
        };

        [Test]
        public async Task A_home_that_already_holds_a_release_is_not_copied_into()
        {
            var home = this.Folder("home");
            new TemporaryInstall(new KnowledgeLayout(home)).Release("2026-04");
            var claude = this.Folder("claude");
            var plugin = new KnowledgeLayout(new DirectoryInfo(Path.Combine(claude.FullName, "plugins", "cache", "marketplace", LegacyInstallLocator.PluginName, "1.5.0")));
            new TemporaryInstall(plugin).Release(Tag);

            var (exitCode, _, error) = await this.Run(["list"], home, claude);

            Assert.Multiple(() =>
            {
                Assert.That(exitCode, Is.Zero, error);
                Assert.That(new KnowledgeLayout(home).InstalledTags, Is.EqualTo(new[] { "2026-04" }));
            });
        }

        private DirectoryInfo Folder(string name) => Directory.CreateDirectory(Path.Combine(this.workspace.FullName, name));

        private async Task<(int ExitCode, string Output, string Error)> Run(string[] arguments, DirectoryInfo home, DirectoryInfo claude)
        {
            // Outside any checkout, so the knowledge folder is HYPHA_HOME's.
            var start = new ProcessStartInfo("dotnet")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                WorkingDirectory = this.Folder("elsewhere").FullName,
            };

            start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "hypha.dll"));
            foreach (var argument in arguments.Append("--no-logo"))
            {
                start.ArgumentList.Add(argument);
            }

            foreach (var (name, value) in this.Environment(home, claude))
            {
                start.Environment[name] = value;
            }

            using var process = Process.Start(start) ?? throw new InvalidOperationException("dotnet did not start.");
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromMinutes(1));

            return (process.ExitCode, await output, await error);
        }

        // A release in the current format, as a plugin installed it: the golden metamodel and a manifest.
        private sealed class TemporaryInstall(KnowledgeLayout layout)
        {
            // No real install records it, so a release that carries it was copied from this one.
            public const string PluginCommit = "commit-of-the-test-plugin-copy";

            public void Release(string tag)
            {
                var golden = Path.Combine(
                    KnowledgeLayout.Discover()!.Root.FullName, "tools", "metamodel-gen", "Hypha.Knowledge.Metamodel.Tests", "Expected", "metamodel");
                Directory.CreateDirectory(layout.Metamodel(tag).FullName);
                File.Copy(Path.Combine(golden, "metamodel.json"), layout.MetamodelGraph(tag).FullName);
                File.Copy(Path.Combine(golden, "index.json"), layout.MetamodelIndex(tag).FullName);

                var versions = new List<InstalledVersion>
                {
                    new(tag, new UpstreamReference(Upstream.ReleaseRepository, PluginCommit),
                        new UpstreamReference(Upstream.PilotRepository, "def")),
                };
                VersionManifestFile.Write(
                    VersionManifest.Build(tag, versions), layout.VersionManifest.FullName);
            }
        }
    }
}
