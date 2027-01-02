// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Launcher.Tests
{
    using System;
    using System.ComponentModel;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Channels;
    using System.Threading.Tasks;

    // Drives the bootstrap server as a client would, line by line, and hands it over to the hypha this
    // solution built.
    [TestFixture]
    public class BootstrapServerTests
    {
        private const string Initialize =
            """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"test","version":"1.0"}}}""";

        private static readonly BootstrapOptions Options = new("1.6.0", "hypha 1.6.0 is being downloaded.")
        {
            Grace = TimeSpan.FromSeconds(2),
            ContainerPatience = TimeSpan.FromSeconds(2),
            OffersSkills = true,
        };

        private DirectoryInfo workspace = null!;
        private Lines toServer = null!;
        private Lines fromServer = null!;
        private TaskCompletionSource<LaunchTarget> download = null!;
        private Task<int> server = null!;
        private Win32Exception? refusal;

        [SetUp]
        public void SetUp()
        {
            this.refusal = null;
            this.workspace = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"hypha-bootstrap-{Guid.NewGuid():N}"));
            this.toServer = new Lines();
            this.fromServer = new Lines();
            this.download = new TaskCompletionSource<LaunchTarget>(TaskCreationOptions.RunContinuationsAsynchronously);
            this.server = BootstrapServer.RunAsync(this.toServer, this.fromServer.AsWriter(), this.download.Task, this.Start, Options);
        }

        [TearDown]
        public async Task TearDown()
        {
            this.toServer.Close();
            await this.server.WaitAsync(TimeSpan.FromMinutes(1));
            this.server.Dispose();
            this.toServer.Dispose();
            this.fromServer.Dispose();
            this.workspace.Delete(recursive: true);
        }

        [Test]
        public async Task The_client_is_answered_at_once_and_gets_the_real_tools_once_hypha_is_there()
        {
            this.toServer.Send(Initialize);
            var initialize = await this.fromServer.Next();
            this.toServer.Send("""{"jsonrpc":"2.0","method":"notifications/initialized"}""");
            this.toServer.Send("""{"jsonrpc":"2.0","id":2,"method":"tools/list"}""");
            var during = await this.fromServer.Next();

            this.download.SetResult(LaunchTarget.Found(TestHypha.Executable(), "1.6.0"));
            var changed = new[] { await this.fromServer.Next(), await this.fromServer.Next(), await this.fromServer.Next() };
            this.toServer.Send("""{"jsonrpc":"2.0","id":3,"method":"tools/list"}""");
            var after = await this.fromServer.Next();

            Assert.Multiple(() =>
            {
                Assert.That((string?)initialize["result"]!["serverInfo"]!["version"], Is.EqualTo("1.6.0"));
                Assert.That((bool?)initialize["result"]!["capabilities"]!["tools"]!["listChanged"], Is.True);
                Assert.That((string?)initialize["result"]!["instructions"], Does.Contain("being downloaded"));
                Assert.That(during["result"]!["tools"]!.AsArray().Select(tool => (string?)tool!["name"]), Is.EqualTo(new[] { "hypha_status" }));
                Assert.That(
                    changed.Select(message => (string?)message["method"]),
                    Is.EqualTo(new[] { "notifications/tools/list_changed", "notifications/resources/list_changed", "notifications/prompts/list_changed" }));
                Assert.That((int?)after["id"], Is.EqualTo(3), "the answer to the replayed initialize never reaches the client");
                Assert.That(after["result"]!["tools"]!.AsArray().Select(tool => (string?)tool!["name"]), Does.Contain("hypha_metaclass"));
            });
        }

        [Test]
        public async Task A_download_that_fails_leaves_hypha_status_saying_why()
        {
            this.toServer.Send(Initialize);
            await this.fromServer.Next();

            this.download.SetResult(LaunchTarget.Missing("hypha 1.6.0 for win-x64 could not be downloaded: no route."));
            var changed = await this.fromServer.Next();
            this.toServer.Send("""{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"hypha_status"}}""");
            var status = await this.fromServer.Next();

            Assert.Multiple(() =>
            {
                Assert.That((string?)changed["method"], Is.EqualTo("notifications/tools/list_changed"));
                Assert.That((string?)status["result"]!["content"]![0]!["text"], Is.EqualTo("hypha could not start: hypha 1.6.0 for win-x64 could not be downloaded: no route."));
            });
        }

        [Test]
        public async Task A_downloaded_hypha_that_Windows_refuses_to_start_leaves_hypha_status_saying_why()
        {
            this.refusal = new Win32Exception(5, "Access is denied.");
            this.toServer.Send(Initialize);
            await this.fromServer.Next();

            this.download.SetResult(LaunchTarget.Found(TestHypha.Executable(), "1.6.0"));
            var changed = await this.fromServer.Next();
            this.toServer.Send("""{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"hypha_status"}}""");
            var status = (string?)(await this.fromServer.Next())["result"]!["content"]![0]!["text"];

            Assert.Multiple(() =>
            {
                Assert.That((string?)changed["method"], Is.EqualTo("notifications/tools/list_changed"));
                Assert.That(status, Does.Contain("was downloaded but could not be started (Access is denied.)."));
                Assert.That(status, OperatingSystem.IsWindows()
                    ? Does.Contain("security policy").And.Contain("HYPHA_CONTAINER").And.Not.Contain("HYPHA_BIN")
                    : Does.Contain("HYPHA_BIN"));
            });
        }

        [Test]
        public async Task A_container_engine_that_cannot_be_started_is_not_called_a_download()
        {
            this.refusal = new Win32Exception(5, "Access is denied.");
            this.download.SetResult(LaunchTarget.InContainer(new FileInfo("podman"), ["run"], "1.6.0"));
            this.toServer.Send(Initialize);

            var instructions = (string?)(await this.fromServer.Next())["result"]!["instructions"];

            Assert.That(instructions, Does.Contain("podman could not be started (Access is denied.).").And.Contain("turn the container setting off").And.Not.Contain("downloaded"));
        }

        [Test]
        public async Task A_download_that_finishes_before_the_client_initializes_hands_its_initialize_straight_over()
        {
            this.download.SetResult(LaunchTarget.Found(TestHypha.Executable(), "1.6.0"));
            await Task.Delay(200);

            this.toServer.Send(Initialize);
            var initialize = await this.fromServer.Next();

            Assert.Multiple(() =>
            {
                Assert.That((int?)initialize["id"], Is.EqualTo(1));
                Assert.That((string?)initialize["result"]!["instructions"], Does.Contain("NORMATIVE"), "the real server's");
            });
        }

        [Test]
        public async Task A_download_that_finishes_soon_after_the_client_initializes_still_gets_its_initialize()
        {
            this.toServer.Send(Initialize);
            await Task.Delay(200);
            this.download.SetResult(LaunchTarget.Found(TestHypha.Executable(), "1.6.0"));

            var initialize = await this.fromServer.Next();

            Assert.That((string?)initialize["result"]!["instructions"], Does.Contain("NORMATIVE"), "the real server's");
        }

        [Test]
        public async Task The_skills_are_announced_and_a_request_for_them_is_answered_once_hypha_is_there()
        {
            this.toServer.Send(Initialize);
            var initialize = await this.fromServer.Next();
            this.toServer.Send("""{"jsonrpc":"2.0","method":"notifications/initialized"}""");
            this.toServer.Send("""{"jsonrpc":"2.0","id":2,"method":"skills/list"}""");
            this.toServer.Send("""{"jsonrpc":"2.0","id":3,"method":"ping"}""");
            var next = await this.fromServer.Next();

            this.download.SetResult(LaunchTarget.Found(TestHypha.Executable(), "1.6.0"));
            var skills = await this.Answer(2);

            Assert.Multiple(() =>
            {
                Assert.That(initialize["result"]!["capabilities"]!["extensions"]!["io.modelcontextprotocol/skills"], Is.Not.Null);
                Assert.That((int?)next["id"], Is.EqualTo(3), "the request for the skills waits, and nothing else does");
                Assert.That(skills["result"]!["skills"]!.AsArray().Select(skill => (string?)skill!["frontmatter"]!["name"]), Does.Contain("spec-citation"));
            });
        }

        [Test]
        public async Task A_request_for_the_skills_is_answered_too_when_hypha_never_comes()
        {
            this.toServer.Send(Initialize);
            await this.fromServer.Next();
            this.toServer.Send("""{"jsonrpc":"2.0","id":2,"method":"skills/list"}""");
            await Task.Delay(200);

            this.download.SetResult(LaunchTarget.Missing("no route."));

            Assert.That((int?)(await this.Answer(2))["error"]!["code"], Is.EqualTo(-32601));
        }

        [TestCase(true, TestName = "After the launcher answered initialize")]
        [TestCase(false, TestName = "With the client's initialize still to answer")]
        public async Task A_container_that_starts_and_never_answers_is_ended_and_the_client_told(bool first)
        {
            var stalled = LaunchTarget.InContainer(FakeEngine.Podman, [FakeEngine.Hanging], "1.6.0");
            string? instructions = null;
            if (first)
            {
                this.toServer.Send(Initialize);
                await this.fromServer.Next();
                this.download.SetResult(stalled);
                Assert.That((string?)(await this.fromServer.Next())["method"], Is.EqualTo("notifications/tools/list_changed"));
            }
            else
            {
                this.download.SetResult(stalled);
                this.toServer.Send(Initialize);
                instructions = (string?)(await this.fromServer.Next())["result"]!["instructions"];
            }

            this.toServer.Send("""{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"hypha_status"}}""");
            var status = (string?)(await this.Answer(2))["result"]!["content"]![0]!["text"];

            Assert.Multiple(() =>
            {
                Assert.That(status, Does.Contain("the container of hypha 1.6.0 did not start properly, with podman: it did not answer within 2 seconds. Check"));
                Assert.That(instructions, first ? Is.Null : Does.Contain("did not answer within 2 seconds"));
            });
        }

        private async Task<JsonNode> Answer(int id)
        {
            while (true)
            {
                var message = await this.fromServer.Next();
                if ((int?)message["id"] == id)
                {
                    return message;
                }
            }
        }

        private Process Start(LaunchTarget target)
        {
            if (this.refusal is not null)
            {
                throw this.refusal;
            }

            var start = new ProcessStartInfo(target.Executable!.FullName)
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardInputEncoding = new UTF8Encoding(false),
                StandardOutputEncoding = new UTF8Encoding(false),
            };
            foreach (var argument in target.Arguments ?? ["serve", "--repository-root", this.workspace.FullName])
            {
                start.ArgumentList.Add(argument);
            }

            return Process.Start(start)!;
        }

        // One side of the line-by-line conversation: what is written becomes lines to read.
        private sealed class Lines : TextReader
        {
            private readonly Channel<string> lines = Channel.CreateUnbounded<string>();
            private readonly StringBuilder partial = new();

            public void Send(string line) => this.lines.Writer.TryWrite(line);

            public override void Close() => this.lines.Writer.TryComplete();

            public async Task<JsonNode> Next() =>
                JsonNode.Parse(await this.lines.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromMinutes(1)))!;

            public override async ValueTask<string?> ReadLineAsync(CancellationToken cancellationToken)
            {
                try
                {
                    return await this.lines.Reader.ReadAsync(cancellationToken);
                }
                catch (ChannelClosedException)
                {
                    return null;
                }
            }

            public TextWriter AsWriter() => new Writer(this);

            public void Accept(string text)
            {
                foreach (var character in text)
                {
                    if (character == '\n')
                    {
                        this.lines.Writer.TryWrite(this.partial.ToString());
                        this.partial.Clear();
                    }
                    else
                    {
                        this.partial.Append(character);
                    }
                }
            }

            private sealed class Writer(Lines lines) : TextWriter
            {
                public override Encoding Encoding => Encoding.UTF8;

                public override void Write(char value) => lines.Accept(value.ToString());

                public override Task WriteAsync(string? value)
                {
                    lines.Accept(value ?? string.Empty);

                    return Task.CompletedTask;
                }

                public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;
            }
        }
    }
}
