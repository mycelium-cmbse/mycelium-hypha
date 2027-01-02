// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Launcher.Tests
{
    using System;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Threading.Tasks;

    // Starts hypha-launch in a package of its own, with the container setting on and FakeEngine as podman.
    [TestFixture]
    public class ContainerLaunchTests
    {
        private const string Image = "ghcr.io/mycelium-cmbse/mycelium-hypha@sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

        private DirectoryInfo workspace = null!;
        private DirectoryInfo bin = null!;
        private DirectoryInfo state = null!;
        private DirectoryInfo engines = null!;

        [SetUp]
        public void SetUp()
        {
            this.workspace = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"hypha-container-{Guid.NewGuid():N}"));
            this.state = this.workspace.CreateSubdirectory("state");
            this.bin = this.workspace.CreateSubdirectory("plugin").CreateSubdirectory("bin");
            this.engines = FakeEngine.Podman.Directory!;

            foreach (var file in new[] { "hypha-launch.dll", "hypha-launch.runtimeconfig.json", "hypha-launch.deps.json" })
            {
                File.Copy(Path.Combine(AppContext.BaseDirectory, file), Path.Combine(this.bin.FullName, file));
            }

            this.Manifest($$"""{"hyphaVersion": "3.1.0", "image": "{{Image}}"}""");
        }

        [TearDown]
        public void TearDown() => this.workspace.Delete(recursive: true);

        [Test]
        public async Task An_image_that_is_there_is_started_and_answers_the_client_itself()
        {
            File.WriteAllText(Path.Combine(this.state.FullName, "images"), Image);

            using var session = this.Start();
            var initialize = await session.Initialize();

            Assert.Multiple(() =>
            {
                Assert.That((string?)initialize["result"]?["instructions"], Does.Contain("NORMATIVE"), "the real server's instructions");
                Assert.That(initialize["result"]?["capabilities"]?["extensions"], Is.Not.Null, "this package has no skills, so the server offers them");
                Assert.That(FakeEngine.Log(this.state), Has.Count.EqualTo(2).And.Some.StartsWith("run -i --rm --read-only").And.None.StartsWith("pull"));
            });
        }

        [Test]
        public async Task An_image_that_is_not_there_is_pulled_while_the_client_is_answered()
        {
            using var session = this.Start((FakeEngine.StallVariable, "pull 5"));
            var initialize = await session.Initialize();
            await session.Notification("notifications/tools/list_changed");
            var tools = await session.Ask("tools/list");

            Assert.Multiple(() =>
            {
                Assert.That((string?)initialize["result"]?["serverInfo"]?["version"], Is.EqualTo("3.1.0"));
                Assert.That((string?)initialize["result"]?["instructions"], Does.Contain("being started in a container"));
                Assert.That(initialize["result"]?["capabilities"]?["extensions"]?["io.modelcontextprotocol/skills"], Is.Not.Null, "the skills follow");
                Assert.That(tools["result"]!["tools"]!.AsArray().Select(tool => (string?)tool!["name"]), Does.Contain("hypha_metaclass"));
                Assert.That(FakeEngine.Log(this.state).Select(line => line.Split(' ')[0]), Is.EqualTo(new[] { "image", "pull", "run" }));
            });
        }

        [Test]
        public async Task An_image_that_cannot_be_pulled_gives_the_engine_s_own_reason()
        {
            using var session = this.Start((FakeEngine.RefusalVariable, "Error: cannot connect to Podman"), (FakeEngine.StallVariable, "pull 5"));
            await session.Initialize();
            await session.Notification("notifications/tools/list_changed");
            var status = await session.Ask("tools/call", """{"name":"hypha_status","arguments":{}}""");

            Assert.That(
                status.ToJsonString(),
                Does.Contain("could not be pulled with podman").And.Contain("cannot connect to Podman. Check the network").And.Contain("podman machine start").And.Not.Contain("Trying to pull"));
        }

        [Test]
        public async Task A_package_that_carries_the_skills_turns_the_server_s_off()
        {
            this.bin.Parent!.CreateSubdirectory("skills");
            File.WriteAllText(Path.Combine(this.state.FullName, "images"), Image);

            using var session = this.Start();
            var initialize = await session.Initialize();

            Assert.Multiple(() =>
            {
                Assert.That(initialize["result"]?["capabilities"]?["tools"], Is.Not.Null);
                Assert.That(initialize["result"]?["capabilities"]?["extensions"], Is.Null);
                Assert.That(FakeEngine.Log(this.state)[^1], Does.Contain("-e HYPHA_SKILLS=off"));
            });
        }

        [TestCase("off", true, false)]
        [TestCase("off", false, false)]
        [TestCase("on", true, true)]
        public async Task The_user_s_own_choice_about_the_skills_reaches_the_container(string skills, bool packaged, bool served)
        {
            File.WriteAllText(Path.Combine(this.state.FullName, "images"), Image);
            if (packaged)
            {
                this.bin.Parent!.CreateSubdirectory("skills");
            }

            using var session = this.Start(("HYPHA_SKILLS", skills));
            var initialize = await session.Initialize();

            Assert.Multiple(() =>
            {
                Assert.That(initialize["result"]?["capabilities"]?["tools"], Is.Not.Null);
                Assert.That(initialize["result"]?["capabilities"]?["extensions"] is not null, Is.EqualTo(served));
            });
        }

        [Test]
        public async Task A_container_that_ends_at_once_after_a_pull_leaves_hypha_status_saying_why()
        {
            using var session = this.Start((FakeEngine.RunRefusalVariable, "Error: no space left on device."), (FakeEngine.StallVariable, "pull 5"));
            await session.Initialize();
            await session.Notification("notifications/tools/list_changed");
            var tools = await session.Ask("tools/list");
            var status = await session.Ask("tools/call", """{"name":"hypha_status","arguments":{}}""");

            Assert.Multiple(() =>
            {
                Assert.That(tools["result"]!["tools"]!.AsArray().Select(tool => (string?)tool!["name"]), Is.EqualTo(new[] { "hypha_status" }));
                Assert.That(
                    (string?)status["result"]!["content"]![0]!["text"],
                    Does.Contain("the container of hypha 3.1.0 ended as it started, with podman (exit code 126): Error: no space left on device. Check"));
            });
        }

        [Test]
        public async Task A_container_that_ends_at_once_answers_the_client_with_the_reason_when_its_image_was_there()
        {
            File.WriteAllText(Path.Combine(this.state.FullName, "images"), Image);

            using var session = this.Start((FakeEngine.RunRefusalVariable, "Error: no space left on device."));
            var initialize = await session.Initialize();
            var status = await session.Ask("tools/call", """{"name":"hypha_status","arguments":{}}""");

            Assert.Multiple(() =>
            {
                Assert.That((string?)initialize["result"]?["instructions"], Does.Contain("no space left on device").And.Contain("turn the setting off"));
                Assert.That((string?)status["result"]!["content"]![0]!["text"], Does.Contain("no space left on device"));
            });
        }

        [Test]
        public async Task An_engine_that_stalls_when_asked_for_the_image_does_not_keep_the_client_waiting()
        {
            using var session = this.Start((FakeEngine.StallVariable, "image"));
            var started = Stopwatch.StartNew();
            var initialize = await session.Initialize();
            var status = await session.Ask("tools/call", """{"name":"hypha_status","arguments":{}}""");

            Assert.Multiple(() =>
            {
                Assert.That(started.Elapsed, Is.LessThan(TimeSpan.FromSeconds(9)), "sooner than the ten seconds the engine is given");
                Assert.That((string?)initialize["result"]?["serverInfo"]?["version"], Is.EqualTo("3.1.0"));
                Assert.That((string?)status["result"]!["content"]![0]!["text"], Does.Contain("check that the container engine is running"));
            });
        }

        [TestCase("""{"hyphaVersion": "3.0.0"}""", TestName = "No image")]
        [TestCase("""{"hyphaVersion": "3.0.0", "image": "ghcr.io/mycelium-cmbse/mycelium-hypha:3.0.0"}""", TestName = "An image named by its tag")]
        public async Task A_package_that_pins_no_image_says_so_and_starts_nothing(string manifest)
        {
            this.Manifest(manifest);

            using var session = this.Start();
            var initialize = await session.Initialize();

            Assert.Multiple(() =>
            {
                Assert.That((string?)initialize["result"]?["instructions"], Does.Contain("pins no container image of hypha 3.0.0"));
                Assert.That(this.state.EnumerateFiles("log"), Is.Empty);
            });
        }

        [Test]
        public async Task A_hypha_the_user_names_comes_before_the_container()
        {
            using var session = this.Start(("HYPHA_BIN", TestHypha.Executable().FullName));
            var initialize = await session.Initialize();

            Assert.Multiple(() =>
            {
                Assert.That((string?)initialize["result"]?["instructions"], Does.Contain("NORMATIVE"));
                Assert.That(this.state.EnumerateFiles("log"), Is.Empty);
            });
        }

        [TestCase("", false)]
        [TestCase("on", true, TestName = "Unless the user decided otherwise")]
        public async Task Without_a_container_the_skills_are_turned_off_in_the_same_way(string skills, bool served)
        {
            this.bin.Parent!.CreateSubdirectory("skills");

            using var session = this.Start(("HYPHA_BIN", TestHypha.Executable().FullName), ("HYPHA_SKILLS", skills));
            var initialize = await session.Initialize();

            Assert.That(initialize["result"]?["capabilities"]?["extensions"] is not null, Is.EqualTo(served));
        }

        private void Manifest(string json) => File.WriteAllText(Path.Combine(this.bin.FullName, LaunchManifest.FileName), json);

        private Session Start(params (string Name, string Value)[] environment)
        {
            var start = new ProcessStartInfo("dotnet", [Path.Combine(this.bin.FullName, "hypha-launch.dll")])
            {
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                WorkingDirectory = this.workspace.FullName,
            };

            start.Environment["HYPHA_BIN"] = string.Empty;
            start.Environment["HYPHA_SKILLS"] = string.Empty;
            start.Environment["HYPHA_CONTAINER"] = "podman";
            start.Environment["HYPHA_HOME"] = this.state.FullName;
            start.Environment[FakeEngine.StateVariable] = this.state.FullName;
            start.Environment["PATH"] = this.engines.FullName + Path.PathSeparator + start.Environment["PATH"];
            foreach (var (name, value) in environment)
            {
                start.Environment[name] = value;
            }

            return new Session(Process.Start(start)!);
        }

        // One client's conversation with the launcher.
        private sealed class Session : IDisposable
        {
            private static readonly TimeSpan Patience = TimeSpan.FromMinutes(1);

            private readonly Process launch;
            private int id;

            public Session(Process launch)
            {
                this.launch = launch;
                this.launch.ErrorDataReceived += (_, _) => { };
                this.launch.BeginErrorReadLine();
            }

            public async Task<JsonNode> Initialize()
            {
                var answer = await this.Ask("initialize", """{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"test","version":"1.0"}}""");
                await this.Send("""{"jsonrpc":"2.0","method":"notifications/initialized"}""");

                return answer;
            }

            public async Task<JsonNode> Ask(string method, string parameters = "{}")
            {
                var request = ++this.id;
                await this.Send($$"""{"jsonrpc":"2.0","id":{{request}},"method":"{{method}}","params":{{parameters}}}""");

                return await this.Next(message => (int?)message["id"] == request);
            }

            public Task<JsonNode> Notification(string method) => this.Next(message => (string?)message["method"] == method);

            public void Dispose()
            {
                this.launch.StandardInput.Close();
                if (!this.launch.WaitForExit(Patience))
                {
                    this.launch.Kill(entireProcessTree: true);
                }

                this.launch.Dispose();
            }

            private async Task Send(string line)
            {
                await this.launch.StandardInput.WriteLineAsync(line);
                await this.launch.StandardInput.FlushAsync();
            }

            // Every line has to be a message: what an engine writes must never reach the client.
            private async Task<JsonNode> Next(Func<JsonNode, bool> wanted)
            {
                while (await this.launch.StandardOutput.ReadLineAsync().WaitAsync(Patience) is { } line)
                {
                    if (JsonNode.Parse(line) is { } message && wanted(message))
                    {
                        return message;
                    }
                }

                throw new InvalidOperationException("the launcher closed standard output first");
            }
        }
    }
}
