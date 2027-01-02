// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Tools.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;

    using Hypha.Knowledge.Layout;

    // The drift check: every client manifest in the repository is what manifest.source.json renders to.
    // After changing the source (a version bump, a new description), run the explicit Bless test:
    //   dotnet test mycelium-hypha.slnx --filter "FullyQualifiedName~PackageManifestTests.Bless_the_manifests"
    [TestFixture]
    public class PackageManifestTests
    {
        private static readonly DirectoryInfo Root = FindRoot();

        private JsonObject source = null!;

        [SetUp]
        public void SetUp() => this.source = PackageManifests.ReadSource(Root);

        public static IEnumerable<string> Generated() =>
            PackageManifests.Render(PackageManifests.ReadSource(Root)).Keys;

        [TestCaseSource(nameof(Generated))]
        public void A_manifest_is_what_the_source_renders(string path)
        {
            var expected = PackageManifests.Render(this.source)[path];

            Assert.That(
                Read(path),
                Is.EqualTo(expected),
                $"{path} differs from {PackageManifests.Source}. Change the source and run the Bless_the_manifests test, never the manifest.");
        }

        [Test]
        public void The_marketplace_installs_the_package_version_s_tag()
        {
            var committed = Read(PackageManifests.ClaudeMarketplace);

            Assert.That(
                committed,
                Is.EqualTo(PackageManifests.RenderMarketplace(this.source, committed)),
                $"the hypha entry of {PackageManifests.ClaudeMarketplace} must install from the tag v<version> of {PackageManifests.Source}.");
        }

        [Test]
        [Explicit("Writes the committed manifests from manifest.source.json; run after changing the source.")]
        public void Bless_the_manifests()
        {
            foreach (var (path, content) in PackageManifests.Render(this.source))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Absolute(path))!);
                File.WriteAllText(Absolute(path), content);
            }

            File.WriteAllText(
                Absolute(PackageManifests.ClaudeMarketplace),
                PackageManifests.RenderMarketplace(this.source, Read(PackageManifests.ClaudeMarketplace)));
        }

        [Test]
        public void The_desktop_bundle_starts_the_launcher_it_carries_on_every_platform()
        {
            var manifest = JsonNode.Parse(PackageManifests.Render(this.source)[PackageManifests.DesktopBundle])!.AsObject();
            var server = manifest["server"]!.AsObject();
            var config = server["mcp_config"]!.AsObject();

            Assert.Multiple(() =>
            {
                // What the bundle format requires of a manifest.
                foreach (var required in new[] { "manifest_version", "name", "version", "description", "author", "server" })
                {
                    Assert.That(manifest.ContainsKey(required), Is.True, required);
                }

                Assert.That(manifest["author"]!["name"]!.GetValue<string>(), Is.Not.Empty);
                Assert.That(manifest["version"]!.GetValue<string>(), Is.EqualTo(this.source["version"]!.GetValue<string>()));

                // The bundle's server/ folder is the plugin's bin/ folder, so the same dispatch applies:
                // the script on macOS and Linux, and the .exe beside it on Windows.
                Assert.That(server["type"]!.GetValue<string>(), Is.EqualTo("binary"));
                Assert.That(server["entry_point"]!.GetValue<string>(), Is.EqualTo("server/hypha-launch"));
                Assert.That(config["command"]!.GetValue<string>(), Is.EqualTo("${__dirname}/server/hypha-launch"));
                Assert.That(
                    config["platform_overrides"]!["win32"]!["command"]!.GetValue<string>(),
                    Is.EqualTo("${__dirname}/server/hypha-launch.exe"));
                Assert.That(config["args"]!.AsArray(), Is.Empty, "the launcher adds serve itself, and no folder is named");
                Assert.That(manifest["tools_generated"]!.GetValue<bool>(), Is.True, "the server lists its own tools");
                Assert.That(
                    manifest["compatibility"]!["platforms"]!.AsArray().Select(platform => platform!.GetValue<string>()),
                    Is.EquivalentTo(new[] { "darwin", "win32", "linux" }));
            });
        }

        [Test]
        public void The_container_setting_is_off_by_default_and_reaches_the_launcher()
        {
            var plugin = JsonNode.Parse(PackageManifests.Render(this.source)[PackageManifests.ClaudePlugin])!;
            var bundle = JsonNode.Parse(PackageManifests.Render(this.source)[PackageManifests.DesktopBundle])!;

            Assert.Multiple(() =>
            {
                Assert.That(plugin["userConfig"]!["container"]!["default"]!.GetValue<bool>(), Is.False);
                Assert.That(bundle["user_config"]!["container"]!["default"]!.GetValue<bool>(), Is.False);
                Assert.That((string?)plugin["mcpServers"]!["hypha"]!["env"]!["HYPHA_CONTAINER"], Is.EqualTo("${user_config.container}"));
                Assert.That((string?)bundle["server"]!["mcp_config"]!["env"]!["HYPHA_CONTAINER"], Is.EqualTo("${user_config.container}"));
            });
        }

        [Test]
        public void The_package_pins_the_container_image_of_its_hypha_by_digest()
        {
            var image = (string?)this.source["hyphaImage"];

            // The first image is the one of the first tools release after 3.0.0.
            if (this.source["hyphaVersion"]!.GetValue<string>() == "3.0.0")
            {
                Assert.That(image, Is.Null);
            }
            else
            {
                Assert.That(image, Does.Match("^ghcr\\.io/mycelium-cmbse/mycelium-hypha@sha256:[0-9a-f]{64}$"));
            }
        }

        [TestCase("hypha-launch.exe")]
        [TestCase("linux-x64/hypha-launch")]
        [TestCase("linux-arm64/hypha-launch")]
        [TestCase("osx-x64/hypha-launch")]
        [TestCase("osx-arm64/hypha-launch")]
        public void The_committed_launchers_know_the_container_once_an_image_is_pinned(string launcher)
        {
            if (this.source["hyphaImage"] is null)
            {
                Assert.Ignore("No image is pinned yet.");
            }

            // A launcher from before the setting would ignore it and download the hypha that is blocked. Run
            // the Launcher binaries workflow when this fails.
            var binary = File.ReadAllBytes(Path.Combine(Root.FullName, "bin", launcher));

            Assert.Multiple(() =>
            {
                foreach (var variable in new[] { "HYPHA_CONTAINER", "HYPHA_SKILLS" })
                {
                    Assert.That(binary.AsSpan().IndexOf(Encoding.Unicode.GetBytes(variable)), Is.GreaterThanOrEqualTo(0), variable);
                }
            });
        }

        [Test]
        public void A_change_to_what_the_container_image_is_built_from_tests_the_image()
        {
            var copied = Read("packaging/container/Containerfile").Split('\n')
                .Where(line => line.StartsWith("COPY ", StringComparison.Ordinal) && !line.Contains("--from=", StringComparison.Ordinal))
                .SelectMany(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1..^1])
                .Select(source => Directory.Exists(Path.Combine(Root.FullName, source)) ? source + "/**" : source)
                .ToList();
            var watched = Read(".github/workflows/container-image-test.yml").Split('\n')
                .Select(line => line.Trim())
                .Where(line => line.StartsWith("- ", StringComparison.Ordinal))
                .Select(line => line[2..])
                .ToList();

            Assert.Multiple(() =>
            {
                Assert.That(copied, Does.Contain("tools/**").And.Contain("NuGet.config"));
                Assert.That(copied, Is.SubsetOf(watched));
            });
        }

        [TestCase(".github/workflows/desktop-bundle.yml")]
        [TestCase(".github/workflows/release.yml")]
        public void A_release_workflow_publishes_its_release_with_every_asset_and_an_attested_sbom(string path)
        {
            var workflow = Read(path);

            // Releases are immutable: the release is published with its assets in one step, and every
            // asset gets an attestation of its build provenance and of its SBOM.
            Assert.Multiple(() =>
            {
                Assert.That(workflow, Does.Contain("gh release create"));
                Assert.That(workflow, Does.Contain("--verify-tag"), "the tag is made before the release");
                Assert.That(workflow, Does.Not.Contain("draft: true"));
                Assert.That(workflow, Does.Not.Contain("--draft"));
                Assert.That(workflow, Does.Not.Contain("gh release upload"), "nothing can be attached to a published release");
                Assert.That(workflow, Does.Contain("dotnet-CycloneDX"));
                Assert.That(workflow, Does.Contain("sbom-path:"), "the SBOM is attested");
                Assert.That(workflow, Does.Contain(".cdx.json"), "and attached");
            });
        }

        [Test]
        public void The_extension_is_published_with_the_executable_of_a_tools_release_for_every_target()
        {
            var workflow = Read(".github/workflows/publish-vscode.yml");
            var script = Read("extensions/vscode/scripts/build-cli.mjs");
            var released = Regex.Match(Read(".github/workflows/release.yml"), @"for RID in ([^;]+); do").Groups[1].Value.Split(' ');
            var published = Regex.Match(workflow, @"^\s+((?:[a-z0-9]+-[a-z0-9]+\|?)+)\) ;;", RegexOptions.Multiline).Groups[1].Value.Split('|');
            var rids = published.Select(target => Regex.Match(script, $@"""{target}"": ""([^""]+)""").Groups[1].Value).ToList();

            Assert.Multiple(() =>
            {
                Assert.That(rids, Has.Count.GreaterThan(2).And.SubsetOf(released), "a target without a released archive cannot be published");
                Assert.That(workflow, Does.Not.Contain("dotnet"), "nothing of hypha is built for a published extension");
                Assert.That(
                    script.IndexOf("\"attestation\", \"verify\"", StringComparison.Ordinal),
                    Is.Positive.And.LessThan(script.IndexOf("could not be unpacked", StringComparison.Ordinal)),
                    "the provenance is verified before anything is unpacked");
            });
        }

        [Test]
        public void The_publish_workflow_hands_the_tools_release_to_the_packaging()
        {
            // Without the version the packaging builds a development hypha of the checkout, and says nothing.
            var workflow = Read(".github/workflows/publish-vscode.yml").ReplaceLineEndings("\n");
            var packaging = workflow.Split("\n      - ").Single(step => step.Contains("npm run package", StringComparison.Ordinal));
            var version = workflow.IndexOf("echo \"HYPHA_CLI_VERSION=$CLI_VERSION_INPUT\" >> \"$GITHUB_ENV\"", StringComparison.Ordinal);

            Assert.Multiple(() =>
            {
                Assert.That(version, Is.Positive.And.LessThan(workflow.IndexOf("npm run package", StringComparison.Ordinal)));
                Assert.That(packaging, Does.Contain("GH_TOKEN: ${{ github.token }}"), "the release is downloaded and verified with gh");
                Assert.That(packaging, Does.Not.Contain("HYPHA_CLI_VERSION"), "the step does not replace the version");
            });
        }

        [Test]
        public void The_extension_is_published_by_default_for_every_supported_platform()
        {
            // Users of a target that is left out stay on the previous version.
            var targets = Regex.Match(Read(".github/workflows/publish-vscode.yml"), @"default: '((?:\w+-\w+ ?)+)'").Groups[1].Value.Split(' ');

            Assert.That(targets, Is.EquivalentTo(new[] { "win32-x64", "win32-arm64", "linux-x64", "linux-arm64" }));
        }

        [Test]
        public void The_publish_workflow_tags_the_extension_version_once_it_is_published()
        {
            var workflow = Read(".github/workflows/publish-vscode.yml");
            var jobs = workflow.Split("\n  tag:\n");

            Assert.That(jobs, Has.Length.EqualTo(2), "the tag is made in a job of its own");

            int At(string text) => jobs[0].IndexOf(text, StringComparison.Ordinal);

            Assert.Multiple(() =>
            {
                // A version tagged on another commit is refused before anything is published.
                Assert.That(At("tag=\"code-v$(jq -er .version extensions/vscode/package.json)\""), Is.Positive.And.LessThan(At("vsce publish")));
                Assert.That(At("vsce publish"), Is.LessThan(At("ovsx publish")));

                // The tag follows both publish steps, and only its own job may write to the repository.
                Assert.That(jobs[1], Does.Contain("needs: publish"));
                Assert.That(jobs[1], Does.Contain("needs.publish.outputs.marketplace == 'success' || needs.publish.outputs.open-vsx == 'success'"));
                Assert.That(jobs[1], Does.Contain("git push origin \"refs/tags/${TAG}\""));
                Assert.That(jobs[1], Does.Contain("contents: write"));
                Assert.That(jobs[0], Does.Not.Contain("contents: write"));
            });
        }

        [Test]
        public void Every_workflow_pins_its_actions_to_a_commit()
        {
            // A tag can be moved to other code; the version behind the commit is for the reader and Dependabot.
            var references = Directory.GetFiles(Absolute(".github/workflows"), "*.yml")
                .SelectMany(File.ReadAllLines)
                .Select(line => Regex.Match(line, @"^\s*(?:- )?uses:\s*(.+?)\s*$"))
                .Where(match => match.Success)
                .Select(match => match.Groups[1].Value)
                .ToList();

            Assert.Multiple(() =>
            {
                Assert.That(references, Is.Not.Empty);
                Assert.That(references.Where(reference => !reference.StartsWith("./", StringComparison.Ordinal)), Has.All.Match(@"^[\w.-]+/[\w./-]+@[0-9a-f]{40}\s+# v\d+\.\d+\.\d+$"));

                // One of the repository's own workflows comes from the commit that calls it.
                Assert.That(references.Where(reference => reference.StartsWith("./", StringComparison.Ordinal)), Has.All.Match(@"^\./\.github/workflows/[\w-]+\.yml$"));
            });
        }

        [Test]
        public void The_container_image_pins_its_base_images_to_a_digest_of_the_target_framework_s_dotnet()
        {
            var bases = Regex.Matches(Read("packaging/container/Containerfile"), @"^FROM (\S+)", RegexOptions.Multiline)
                .Select(match => match.Groups[1].Value)
                .ToList();
            var framework = Regex.Match(Read("tools/hypha-cli/Hypha.Tools/Hypha.Tools.csproj"), @"<TargetFramework>net(\d+\.\d+)</TargetFramework>").Groups[1].Value;

            Assert.Multiple(() =>
            {
                Assert.That(bases, Has.Count.EqualTo(2), "the SDK that builds hypha and the runtime that runs it");
                Assert.That(bases, Has.All.Match($@"^mcr\.microsoft\.com/dotnet/(sdk|runtime):{Regex.Escape(framework)}\.\d+-alpine[\d.]+@sha256:[0-9a-f]{{64}}$"));
            });
        }

        [Test]
        public void The_tools_release_publishes_the_container_image_once_the_release_is_out()
        {
            var jobs = Read(".github/workflows/release.yml").ReplaceLineEndings("\n").Split("\n  container:\n");
            Assert.That(jobs, Has.Length.EqualTo(2), "the image is published in a job of its own");

            var image = Read(".github/workflows/container-image.yml").ReplaceLineEndings("\n").Split("\n  publish:\n");
            Assert.That(image, Has.Length.EqualTo(2), "what is published has been built and tested by another job");

            Assert.Multiple(() =>
            {
                Assert.That(jobs[1], Does.Contain("needs: release"), "it is built from the release's tag");
                Assert.That(jobs[1], Does.Contain("uses: ./.github/workflows/container-image.yml"));

                Assert.That(image[0], Does.Contain("uses: ./.github/workflows/container-image-test.yml"));
                Assert.That(image[0], Does.Not.Contain("pull_request"), "a pull request never publishes");
                Assert.That(image[1], Does.Contain("needs: build"));
                Assert.That(image[1], Does.Contain("uses: actions/attest@"), "its build provenance is attested");

                // A published version never changes: it is pushed once, after the check that it is not there.
                Assert.That(Regex.Matches(image[1], "docker://"), Has.Count.EqualTo(1), "one tag, and no latest");
                Assert.That(image[1], Does.Contain("docker://$IMAGE:$VERSION"));
                Assert.That(image[1].IndexOf("is published already", StringComparison.Ordinal), Is.Positive.And.LessThan(image[1].IndexOf("docker://", StringComparison.Ordinal)));
            });
        }

        [Test]
        public void New_base_images_are_proposed_by_a_workflow_that_tests_them_and_cannot_publish()
        {
            var test = Read(".github/workflows/container-image-test.yml");
            var update = Read(".github/workflows/container-base-images.yml");

            Assert.Multiple(() =>
            {
                Assert.That(test, Does.Not.Contain(": write"), "testing an image needs no right to change anything");
                Assert.That(update, Does.Contain("uses: ./.github/workflows/container-image-test.yml"));
                Assert.That(update, Does.Not.Contain("packages: write"));

                // One of the two updates the images, or each would undo the other's pull request.
                Assert.That(Read(".github/dependabot.yml"), Does.Not.Contain("package-ecosystem: docker"));
            });
        }

        [Test]
        public void The_citation_names_the_plugin_version()
        {
            // CITATION.cff cites the repository as released: the plugin's version, at the top and in the
            // preferred citation.
            var version = JsonNode.Parse(Read(PackageManifests.Source))!["version"]!.GetValue<string>();
            var cited = Regex.Matches(Read("CITATION.cff"), @"^\s*version: ""([^""]+)""", RegexOptions.Multiline)
                .Select(match => match.Groups[1].Value)
                .ToList();

            Assert.That(cited, Is.EqualTo(new[] { version, version }));
        }

        [Test]
        public void Only_the_plugin_release_is_marked_latest()
        {
            // The README sends Claude Desktop users to the plugin's release for the bundle.
            Assert.Multiple(() =>
            {
                Assert.That(Read(".github/workflows/release.yml"), Does.Contain("--latest=false"));
                Assert.That(Read(".github/workflows/desktop-bundle.yml"), Does.Contain("flags+=(--latest)"));
            });
        }

        [Test]
        public void The_tools_release_pushes_to_nuget_through_trusted_publishing()
        {
            var workflow = Read(".github/workflows/release.yml");

            Assert.Multiple(() =>
            {
                Assert.That(workflow, Does.Contain("uses: NuGet/login@"));
                Assert.That(workflow, Does.Contain("steps.nuget-login.outputs.NUGET_API_KEY"));
                Assert.That(workflow, Does.Not.Contain("secrets.NUGET_API_KEY"), "no long-lived key");
                Assert.That(
                    workflow.IndexOf("dotnet nuget push", StringComparison.Ordinal),
                    Is.GreaterThan(workflow.IndexOf("Smoke-test the self-contained build", StringComparison.Ordinal)),
                    "nuget.org keeps a version for good, so it is pushed only after the checks");
            });
        }

        [Test]
        public void The_bundle_workflow_packs_the_manifest_the_launchers_and_the_icon_it_names()
        {
            var workflow = Read(".github/workflows/desktop-bundle.yml");
            var manifest = JsonNode.Parse(Read(PackageManifests.DesktopBundle))!;

            Assert.Multiple(() =>
            {
                Assert.That(workflow, Does.Contain(PackageManifests.DesktopBundle), "the committed, rendered manifest goes in");
                Assert.That(workflow, Does.Contain("cp -R bin/. bundle/server/"), "bin/ whole, as server/");
                Assert.That(workflow, Does.Contain("bundle/" + manifest["icon"]!.GetValue<string>()), "the icon the manifest names");
                Assert.That(File.Exists(Absolute("extensions/vscode/icon.png")), Is.True, "the icon the workflow copies");
            });
        }

        [Test]
        public void The_launcher_pins_a_hash_for_every_platform_the_release_publishes()
        {
            var pinned = this.source["hyphaSha256"]!.AsObject().ToDictionary(entry => entry.Key, entry => entry.Value!.GetValue<string>());
            var released = Regex.Match(Read(".github/workflows/release.yml"), @"for RID in ([a-z0-9 -]+); do").Groups[1].Value.Split(' ').ToList();

            // The first tools release after 3.0.0 is the first with an archive for Windows on Arm.
            if (this.source["hyphaVersion"]!.GetValue<string>() == "3.0.0")
            {
                released.Remove("win-arm64");
            }

            Assert.Multiple(() =>
            {
                Assert.That(pinned.Keys, Is.EquivalentTo(released), "a platform without a pinned hash starts no hypha");
                Assert.That(pinned.Values, Has.All.Match("^[0-9a-f]{64}$"));
                Assert.That(pinned.Values, Is.Unique, "each archive has its own hash");
            });
        }

        [Test]
        public void The_two_versions_are_semantic_versions_on_their_own_lines()
        {
            var version = this.source["version"]!.GetValue<string>();
            var hypha = this.source["hyphaVersion"]!.GetValue<string>();

            Assert.Multiple(() =>
            {
                Assert.That(version, Does.Match(@"^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$"), "the package version: the plugin's and every client manifest's");
                Assert.That(hypha, Does.Match(@"^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$"), "the hypha version: the tools release the launcher downloads");
            });
        }

        [Test]
        public void The_agent_plugin_manifest_keeps_to_the_closed_schema()
        {
            var manifest = JsonNode.Parse(PackageManifests.Render(this.source)[PackageManifests.AgentPlugin])!.AsObject();
            string[] allowed = ["$schema", "name", "version", "description", "author", "homepage", "repository", "license", "keywords", "extensions"];

            Assert.Multiple(() =>
            {
                Assert.That(manifest.Select(property => property.Key), Is.SubsetOf(allowed), "any other top-level field does not conform");
                Assert.That(manifest["$schema"]!.GetValue<string>(), Is.EqualTo(PackageManifests.AgentPluginSchema));
                Assert.That(manifest["name"]!.GetValue<string>(), Does.Match("^[a-z0-9.-]{1,64}$"));
                Assert.That(manifest["author"]!.AsObject().Select(property => property.Key), Is.SubsetOf(new[] { "name", "email", "url" }));
                Assert.That(manifest["repository"]!.GetValueKind(), Is.EqualTo(System.Text.Json.JsonValueKind.String));
            });
        }

        [Test]
        public void The_agent_plugin_starts_the_launcher_by_a_path_from_the_plugin_root()
        {
            var servers = JsonNode.Parse(PackageManifests.Render(this.source)[PackageManifests.AgentPluginServers])!.AsObject();
            var server = servers["mcpServers"]!.AsObject().Single().Value!.AsObject();

            Assert.Multiple(() =>
            {
                Assert.That(servers.Select(property => property.Key), Is.EqualTo(new[] { "$schema", "mcpServers" }), "no other top-level field is allowed");
                Assert.That(server["type"]!.GetValue<string>(), Is.EqualTo("stdio"));
                Assert.That(server["command"]!.GetValue<string>(), Is.EqualTo("./bin/hypha-launch"), "a bundled executable begins with ./ and takes no variable");
            });
        }

        [Test]
        public void Every_client_starts_the_same_launcher_under_the_same_server_name()
        {
            var rendered = PackageManifests.Render(this.source);
            var claude = Server(rendered[PackageManifests.ClaudePlugin]);
            var agent = Server(rendered[PackageManifests.AgentPluginServers]);
            var gemini = Server(rendered[PackageManifests.GeminiExtension]);

            Assert.Multiple(() =>
            {
                Assert.That(new[] { claude.Name, agent.Name, gemini.Name }, Is.All.EqualTo("hypha"));
                Assert.That(claude.Command, Is.EqualTo("${CLAUDE_PLUGIN_ROOT}/bin/hypha-launch"));
                Assert.That(gemini.Command, Is.EqualTo("${extensionPath}${/}bin${/}hypha-launch"));
                Assert.That(File.Exists(Absolute("bin/hypha-launch")), Is.True, "the POSIX dispatch script every manifest names");
                Assert.That(File.Exists(Absolute("bin/hypha-launch.exe")), Is.True, "what Windows finds from the same path");
            });

            static (string Name, string Command) Server(string manifest)
            {
                var server = JsonNode.Parse(manifest)!["mcpServers"]!.AsObject().Single();

                return (server.Key, server.Value!["command"]!.GetValue<string>());
            }
        }

        [Test]
        public void Every_platform_the_dispatch_script_starts_is_built_and_released()
        {
            // Three places name the platforms and nothing else ties them together: the script every POSIX
            // client runs, the workflow that builds the launcher it execs, and the release that publishes
            // the hypha that launcher downloads. A platform in one and not the others starts nothing.
            var script = Regex.Matches(Read("bin/hypha-launch"), @"\brid=([a-z0-9-]+)").Select(match => match.Groups[1].Value).ToList();
            var workflow = Read(".github/workflows/launcher-binaries.yml");
            var built = Regex.Matches(workflow, @"^\s+rid: ([a-z0-9-]+)\s*$", RegexOptions.Multiline).Select(match => match.Groups[1].Value).ToList();
            var placed = Regex.Match(workflow, @"for rid in ([a-z0-9 -]+); do").Groups[1].Value.Split(' ');
            var released = Regex.Matches(Read(".github/workflows/release.yml"), @"for RID in ([a-z0-9 -]+); do")
                .Select(match => match.Groups[1].Value.Split(' '))
                .ToList();

            Assert.Multiple(() =>
            {
                Assert.That(script, Is.EquivalentTo(new[] { "linux-x64", "linux-arm64", "osx-arm64", "osx-x64" }));
                Assert.That(built, Is.EquivalentTo(script.Append("win-x64")), "the launcher workflow builds each platform");
                Assert.That(placed, Is.EquivalentTo(script), "and places each POSIX one under bin/<rid>/");
                Assert.That(released, Has.Count.EqualTo(2), "the publish loop and the archive loop");
                
                // The launcher for Windows is x64, also on Arm; the archive for Windows on Arm is for the VS Code extension.
                Assert.That(released, Has.All.EquivalentTo(script.Append("win-x64").Append("win-arm64")), "the release publishes a hypha for each");
                Assert.That(
                    script.Where(rid => !File.Exists(Absolute($"bin/{rid}/hypha-launch"))),
                    Is.Empty,
                    "a launcher is committed for each: run the Launcher binaries workflow after adding a platform");
            });
        }

        [Test]
        public void Every_manifest_with_a_version_carries_the_package_version()
        {
            var version = this.source["version"]!.GetValue<string>();
            var rendered = PackageManifests.Render(this.source);

            Assert.Multiple(() =>
            {
                foreach (var path in new[] { PackageManifests.ClaudePlugin, PackageManifests.AgentPlugin, PackageManifests.GeminiExtension })
                {
                    Assert.That(JsonNode.Parse(rendered[path])!["version"]!.GetValue<string>(), Is.EqualTo(version), path);
                }

                Assert.That(
                    JsonNode.Parse(rendered[PackageManifests.Launcher])!["hyphaVersion"]!.GetValue<string>(),
                    Is.EqualTo(this.source["hyphaVersion"]!.GetValue<string>()));
                Assert.That(
                    JsonNode.Parse(rendered[PackageManifests.Launcher])!["sha256"]!.ToJsonString(),
                    Is.EqualTo(this.source["hyphaSha256"]!.ToJsonString()));
            });
        }

        [Test]
        public void A_rendered_manifest_ends_with_one_line_feed_and_has_no_carriage_return()
        {
            Assert.Multiple(() =>
            {
                foreach (var (path, content) in PackageManifests.Render(this.source))
                {
                    Assert.That(content, Does.Not.Contain("\r"), path);
                    Assert.That(Regex.IsMatch(content, @"[^\n]\n\z"), Is.True, path);
                }
            });
        }

        // The committed file with LF endings: a checkout on Windows may hold it with CRLF.
        private static string Read(string path) =>
            File.ReadAllText(Absolute(path)).Replace("\r\n", "\n", StringComparison.Ordinal);

        private static string Absolute(string path) =>
            Path.Combine(Root.FullName, path.Replace('/', Path.DirectorySeparatorChar));

        private static DirectoryInfo FindRoot()
        {
            var folder = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);

            while (folder is not null && !File.Exists(Path.Combine(folder.FullName, KnowledgeLayout.CheckoutMarker)))
            {
                folder = folder.Parent;
            }

            return folder ?? throw new InvalidOperationException($"{KnowledgeLayout.CheckoutMarker} was not found above the test folder.");
        }
    }
}
