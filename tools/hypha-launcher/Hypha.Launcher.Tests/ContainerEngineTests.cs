// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Launcher.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    [TestFixture]
    public class ContainerEngineTests
    {
        private const string Image = "ghcr.io/mycelium-cmbse/mycelium-hypha@sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

        private DirectoryInfo workspace = null!;

        [SetUp]
        public void SetUp() =>
            this.workspace = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"hypha-engine-{Guid.NewGuid():N}"));

        [TearDown]
        public void TearDown() => this.workspace.Delete(recursive: true);

        [TestCase(null, false)]
        [TestCase("", false)]
        [TestCase("  ", false)]
        [TestCase("off", false)]
        [TestCase("false", false)]
        [TestCase("0", false)]
        [TestCase("${user_config.container}", false, TestName = "A setting the client did not fill in")]
        [TestCase("on", true)]
        [TestCase(" True ", true)]
        [TestCase("docker", true)]
        [TestCase("nonsense", true, TestName = "Anything else is asked for, and then refused by name")]
        public void The_container_is_used_only_when_asked_for(string? value, bool requested)
        {
            Assert.That(Engine(("HYPHA_CONTAINER", value)).IsRequested, Is.EqualTo(requested));
        }

        [TestCase(Image, true)]
        [TestCase(null, false)]
        [TestCase("", false)]
        [TestCase("ghcr.io/mycelium-cmbse/mycelium-hypha:3.1.0", false)]
        [TestCase("ghcr.io/mycelium-cmbse/mycelium-hypha@sha256:0123", false)]
        [TestCase("@sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef", false)]
        [TestCase("--privileged@sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef", false)]
        public void Only_an_image_named_by_its_digest_counts_as_pinned(string? image, bool pinned)
        {
            Assert.That(ContainerEngine.IsPinned(image), Is.EqualTo(pinned));
        }

        [TestCase("on", "podman")]
        [TestCase("podman", "podman")]
        [TestCase("Docker", "docker")]
        public void Podman_comes_before_docker_unless_one_is_named(string value, string expected)
        {
            var docker = this.Place("first", "docker");
            var podman = this.Place("second", "podman");

            var found = Engine(("HYPHA_CONTAINER", value), ("PATH", $"relative{Path.PathSeparator}{docker}{Path.PathSeparator}\"{podman}\"")).Find(out var failure);

            Assert.Multiple(() =>
            {
                Assert.That(Path.GetFileNameWithoutExtension(found?.Name), Is.EqualTo(expected));
                Assert.That(failure, Is.Null);
            });
        }

        [Test]
        public void An_engine_in_a_relative_folder_of_the_PATH_is_not_used()
        {
            // The client chooses the working directory, so a program in it is not one the user installed.
            var here = Directory.CreateDirectory(Path.Combine(Environment.CurrentDirectory, $"engine-{Guid.NewGuid():N}"));
            try
            {
                File.WriteAllText(Path.Combine(here.FullName, OperatingSystem.IsWindows() ? "podman.exe" : "podman"), string.Empty);

                var found = Engine(("HYPHA_CONTAINER", "podman"), ("PATH", here.Name)).Find(out _);

                Assert.That(found?.DirectoryName, Is.Not.EqualTo(here.FullName));
            }
            finally
            {
                here.Delete(recursive: true);
            }
        }

        [Test]
        public async Task An_engine_that_cannot_be_started_is_a_reason_and_not_an_exception()
        {
            var engine = new DirectoryInfo(this.Place("broken", "podman")).EnumerateFiles().Single();

            var refusal = await ContainerEngine.PullAsync(engine, Image);
            var there = await ContainerEngine.HasImageAsync(engine, Image);

            Assert.Multiple(() =>
            {
                Assert.That(there, Is.False);
                Assert.That(refusal, Is.Not.Empty);
            });
        }

        [Test]
        public async Task A_pull_that_fails_without_a_word_gives_its_exit_code()
        {
            Assert.That(await ContainerEngine.PullAsync(FakeEngine.Podman, FakeEngine.Silent), Is.EqualTo("exit code 3"));
        }

        [Test]
        public async Task An_engine_that_does_not_answer_is_not_waited_for()
        {
            var started = Stopwatch.StartNew();
            var there = await ContainerEngine.HasImageAsync(FakeEngine.Podman, FakeEngine.Hanging, TimeSpan.FromSeconds(1));

            Assert.Multiple(() =>
            {
                Assert.That(there, Is.False);
                Assert.That(started.Elapsed, Is.LessThan(TimeSpan.FromSeconds(30)));
            });
        }

        [Test]
        public void Asking_for_an_image_ends_when_the_client_has_gone()
        {
            using var gone = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));

            Assert.That(
                () => ContainerEngine.HasImageAsync(FakeEngine.Podman, FakeEngine.Hanging, TimeSpan.FromMinutes(1), gone.Token),
                Throws.InstanceOf<OperationCanceledException>());
        }

        [Test]
        public void A_value_that_names_no_engine_says_which_ones_there_are()
        {
            var found = Engine(("HYPHA_CONTAINER", "lxc"), ("PATH", this.Place("bin", "podman"))).Find(out var failure);

            Assert.Multiple(() =>
            {
                Assert.That(found, Is.Null);
                Assert.That(failure, Does.Contain("'lxc'").And.Contain("podman or docker"));
            });
        }

        [Test]
        [Platform(Include = "Win", Reason = "On macOS and Linux an engine can also be in one of the usual folders.")]
        public void Without_an_engine_it_says_what_to_install()
        {
            var found = Engine(("HYPHA_CONTAINER", "on"), ("PATH", this.workspace.FullName)).Find(out var failure);

            Assert.Multiple(() =>
            {
                Assert.That(found, Is.Null);
                Assert.That(failure, Does.Contain("podman or docker was not found").And.Contain("turn the setting off"));
            });
        }

        [Test]
        public void The_container_is_locked_down_and_gets_no_value_of_a_token_on_its_command_line()
        {
            var arguments = Engine(("GITHUB_TOKEN", "secret"), ("HTTPS_PROXY", "http://proxy:8080"), ("GH_TOKEN", string.Empty))
                .RunArguments(Image, new Dictionary<string, string> { ["HYPHA_SKILLS"] = "off" });

            Assert.That(arguments, Is.EqualTo(new[]
            {
                "run", "-i", "--rm",
                "--read-only", "--tmpfs", "/tmp:exec", "--cap-drop=all", "--security-opt=no-new-privileges",
                "-v", "mycelium-hypha:/data",
                "-e", "GITHUB_TOKEN", "-e", "HTTPS_PROXY", "-e", "HYPHA_SKILLS=off",
                Image,
            }));
        }

        [TestCase("GITHUB_TOKEN")]
        [TestCase("GH_TOKEN")]
        [TestCase("HTTPS_PROXY")]
        [TestCase("HTTP_PROXY")]
        [TestCase("NO_PROXY")]
        [TestCase("HYPHA_SKILLS")]
        public void A_variable_hypha_reads_is_passed_on_by_its_name(string name)
        {
            var arguments = Engine((name, "value")).RunArguments(Image, new Dictionary<string, string>());

            Assert.That(arguments.TakeLast(3), Is.EqualTo(new[] { "-e", name, Image }));
        }

        private static ContainerEngine Engine(params (string Name, string? Value)[] environment) =>
            new(name => environment.FirstOrDefault(variable => variable.Name == name).Value);

        private string Place(string folder, string engine)
        {
            var path = Directory.CreateDirectory(Path.Combine(this.workspace.FullName, folder)).FullName;
            File.WriteAllText(Path.Combine(path, OperatingSystem.IsWindows() ? engine + ".exe" : engine), string.Empty);

            return path;
        }
    }
}
