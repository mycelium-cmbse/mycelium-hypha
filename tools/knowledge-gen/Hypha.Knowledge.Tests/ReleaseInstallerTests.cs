// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;

    using Hypha.Knowledge.Layout;
    using Hypha.Knowledge.Progress;
    using Hypha.Knowledge.Releases;

    using Microsoft.Extensions.Logging.Abstractions;

    using Moq;

    [TestFixture]
    public class ReleaseInstallerTests
    {
        private DirectoryInfo workspace = null!;
        private KnowledgeLayout layout = null!;
        private Mock<IReleaseFetcher> fetcher = null!;
        private Mock<ICommitResolver> resolver = null!;
        private ReleaseInstaller installer = null!;

        [SetUp]
        public void SetUp()
        {
            this.workspace = Directory.CreateDirectory(
                Path.Combine(Path.GetTempPath(), $"hypha-install-{Guid.NewGuid():N}"));

            this.layout = new KnowledgeLayout(this.workspace);

            this.fetcher = new Mock<IReleaseFetcher>();

            this.fetcher
                .Setup(mock => mock.FetchMetamodelAsync(
                    It.IsAny<string>(), It.IsAny<DirectoryInfo>(), It.IsAny<bool>(), null, It.IsAny<CancellationToken>()))
                .ReturnsAsync(Files("KerML.uml", "SysML.uml"));

            this.fetcher
                .Setup(mock => mock.FetchTextualAsync(
                    It.IsAny<string>(), It.IsAny<DirectoryInfo>(), It.IsAny<bool>(), null, It.IsAny<CancellationToken>()))
                .ReturnsAsync(Files("model.sysml"));

            this.fetcher
                .Setup(mock => mock.FetchSpecificationsAsync(
                    It.IsAny<string>(), It.IsAny<DirectoryInfo>(), It.IsAny<bool>(), null, It.IsAny<CancellationToken>()))
                .ReturnsAsync(Files("KerML.pdf"));

            this.resolver = new Mock<ICommitResolver>();
            this.resolver
                .Setup(mock => mock.ResolveVersionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((string tag, CancellationToken _) => Version(tag));

            this.installer = new ReleaseInstaller(
                this.fetcher.Object,
                this.resolver.Object,
                this.layout,
                NullLogger<ReleaseInstaller>.Instance);
        }

        [TearDown]
        public void TearDown()
        {
            this.workspace.Refresh();
            if (this.workspace.Exists)
            {
                this.workspace.Delete(recursive: true);
            }
        }

        [Test]
        public async Task The_cancellation_token_reaches_every_fetch_and_the_resolution()
        {
            using var source = new CancellationTokenSource();

            await this.installer.InstallAsync(
                new ReleaseInstallRequest { Tag = "2026-05", IncludeSpecifications = true }, cancellationToken: source.Token);

            this.fetcher.Verify(
                mock => mock.FetchMetamodelAsync(It.IsAny<string>(), It.IsAny<DirectoryInfo>(), It.IsAny<bool>(), null, source.Token),
                Times.Once);
            this.fetcher.Verify(
                mock => mock.FetchTextualAsync(It.IsAny<string>(), It.IsAny<DirectoryInfo>(), It.IsAny<bool>(), null, source.Token),
                Times.Once);
            this.fetcher.Verify(
                mock => mock.FetchSpecificationsAsync(It.IsAny<string>(), It.IsAny<DirectoryInfo>(), It.IsAny<bool>(), null, source.Token),
                Times.Once);
            this.resolver.Verify(mock => mock.ResolveVersionAsync("2026-05", source.Token), Times.Once);
        }

        [Test]
        public async Task A_release_is_fetched_and_recorded()
        {
            var installation = await this.installer.InstallAsync(new ReleaseInstallRequest { Tag = "2026-05" });

            Assert.Multiple(() =>
            {
                Assert.That(installation.Metamodel, Has.Count.EqualTo(2));
                Assert.That(installation.Textual, Has.Count.EqualTo(1));
                Assert.That(installation.FileCount, Is.EqualTo(3));
                Assert.That(installation.Manifest.Exists, Is.True);
            });

            var manifest = VersionManifestFile.Read(this.layout.VersionManifest.FullName);

            Assert.Multiple(() =>
            {
                Assert.That(manifest.GetTags(), Is.EqualTo(new[] { "2026-05" }));
                Assert.That(manifest.Default, Is.EqualTo("2026-05"));
            });
        }

        [Test]
        public async Task A_folder_without_the_UML_primitives_gets_the_ones_hypha_carries()
        {
            await this.installer.InstallAsync(new ReleaseInstallRequest { Tag = "2026-05" });

            var committed = Path.Combine(KnowledgeLayout.Discover()!.Root.FullName, "sources", ReleaseInputs.SharedXmi);

            Assert.That(File.ReadAllBytes(this.layout.SharedPrimitiveTypes.FullName), Is.EqualTo(File.ReadAllBytes(committed)));
        }

        [Test]
        public async Task UML_primitives_already_there_are_kept_as_they_are()
        {
            Directory.CreateDirectory(this.layout.Sources.FullName);
            File.WriteAllText(this.layout.SharedPrimitiveTypes.FullName, "<xmi:XMI/>");

            await this.installer.InstallAsync(new ReleaseInstallRequest { Tag = "2026-05" });

            Assert.That(File.ReadAllText(this.layout.SharedPrimitiveTypes.FullName), Is.EqualTo("<xmi:XMI/>"));
        }

        [Test]
        public async Task The_copyrighted_specifications_are_left_alone_unless_asked_for()
        {
            var without = await this.installer.InstallAsync(new ReleaseInstallRequest { Tag = "2026-05" });

            Assert.That(without.Specifications, Is.Empty);

            this.fetcher.Verify(
                mock => mock.FetchSpecificationsAsync(
                    It.IsAny<string>(), It.IsAny<DirectoryInfo>(), It.IsAny<bool>(), null, It.IsAny<CancellationToken>()),
                Times.Never);

            var with = await this.installer.InstallAsync(
                new ReleaseInstallRequest { Tag = "2026-05", IncludeSpecifications = true });

            Assert.That(with.Specifications, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task An_interrupted_fetch_is_resumed_rather_than_repeated()
        {
            await this.installer.InstallAsync(new ReleaseInstallRequest { Tag = "2026-05" });

            this.fetcher.Verify(
                mock => mock.FetchTextualAsync(
                    "2026-05", It.IsAny<DirectoryInfo>(), true, null, It.IsAny<CancellationToken>()),
                Times.Once,
                "skipExisting defaults on, which is what makes an interrupted fetch resumable");
        }

        [Test]
        public async Task Installing_a_release_again_replaces_its_record_rather_than_doubling_it()
        {
            await this.installer.InstallAsync(new ReleaseInstallRequest { Tag = "2026-05" });
            await this.installer.InstallAsync(new ReleaseInstallRequest { Tag = "2026-05" });

            var manifest = VersionManifestFile.Read(this.layout.VersionManifest.FullName);

            Assert.That(manifest.Versions, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task A_second_release_joins_the_first_and_the_newest_leads()
        {
            await this.installer.InstallAsync(new ReleaseInstallRequest { Tag = "2026-04" });
            await this.installer.InstallAsync(new ReleaseInstallRequest { Tag = "2026-05" });

            var manifest = VersionManifestFile.Read(this.layout.VersionManifest.FullName);

            Assert.Multiple(() =>
            {
                Assert.That(manifest.GetTags(), Is.EqualTo(new[] { "2026-05", "2026-04" }));
                Assert.That(manifest.Default, Is.EqualTo("2026-05"));
            });
        }

        [Test]
        public async Task Installing_without_making_it_default_leaves_the_answering_release_alone()
        {
            await this.installer.InstallAsync(new ReleaseInstallRequest { Tag = "2026-05" });
            await this.installer.InstallAsync(
                new ReleaseInstallRequest { Tag = "2026-04", MakeDefault = false });

            var manifest = VersionManifestFile.Read(this.layout.VersionManifest.FullName);

            Assert.Multiple(() =>
            {
                Assert.That(manifest.Default, Is.EqualTo("2026-05"));
                Assert.That(manifest.GetTags(), Has.Count.EqualTo(2));
            });
        }

        [Test]
        public async Task The_first_release_installed_is_the_default_even_when_not_asked_for()
        {
            // A manifest whose default is not installed is one VersionManifest.Build refuses to build,
            // so there is no such thing as "installed but nothing answers".
            await this.installer.InstallAsync(
                new ReleaseInstallRequest { Tag = "2026-05", MakeDefault = false });

            var manifest = VersionManifestFile.Read(this.layout.VersionManifest.FullName);

            Assert.That(manifest.Default, Is.EqualTo("2026-05"));
        }

        [TestCase("2026-05-pre")]
        [TestCase("2021-08-internal")]
        [TestCase("2021-05a")]
        [TestCase("main")]
        public void A_tag_that_is_not_an_offerable_release_is_refused_before_anything_is_written(string tag)
        {
            Assert.That(
                () => this.installer.InstallAsync(new ReleaseInstallRequest { Tag = tag }),
                Throws.ArgumentException);

            Assert.That(
                this.layout.VersionManifest.Exists, Is.False,
                "a refused tag must not leave a manifest behind");
        }

        [Test]
        public void The_manifest_is_only_written_once_the_downloads_have_finished()
        {
            // A release recorded but half-fetched would generate a knowledge base that looks complete.
            this.fetcher
                .Setup(mock => mock.FetchTextualAsync(
                    It.IsAny<string>(), It.IsAny<DirectoryInfo>(), It.IsAny<bool>(), null, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new IOException("the host reset the connection"));

            Assert.That(
                () => this.installer.InstallAsync(new ReleaseInstallRequest { Tag = "2026-05" }),
                Throws.InstanceOf<IOException>());

            this.layout.VersionManifest.Refresh();

            Assert.That(this.layout.VersionManifest.Exists, Is.False);
        }

        [Test]
        public async Task Progress_reaches_every_fetch_the_specifications_included()
        {
            IProgress<KnowledgeProgress>? seenByMetamodel = null;
            IProgress<KnowledgeProgress>? seenByTextual = null;
            IProgress<KnowledgeProgress>? seenBySpecifications = null;

            this.fetcher
                .Setup(mock => mock.FetchMetamodelAsync(
                    It.IsAny<string>(), It.IsAny<DirectoryInfo>(), It.IsAny<bool>(),
                    It.IsAny<IProgress<KnowledgeProgress>>(), It.IsAny<CancellationToken>()))
                .Callback<string, DirectoryInfo, bool, IProgress<KnowledgeProgress>?, CancellationToken>(
                    (_, _, _, progress, _) => seenByMetamodel = progress)
                .ReturnsAsync(Files("KerML.uml", "SysML.uml"));

            this.fetcher
                .Setup(mock => mock.FetchTextualAsync(
                    It.IsAny<string>(), It.IsAny<DirectoryInfo>(), It.IsAny<bool>(),
                    It.IsAny<IProgress<KnowledgeProgress>>(), It.IsAny<CancellationToken>()))
                .Callback<string, DirectoryInfo, bool, IProgress<KnowledgeProgress>?, CancellationToken>(
                    (_, _, _, progress, _) => seenByTextual = progress)
                .ReturnsAsync(Files("model.sysml"));

            this.fetcher
                .Setup(mock => mock.FetchSpecificationsAsync(
                    It.IsAny<string>(), It.IsAny<DirectoryInfo>(), It.IsAny<bool>(),
                    It.IsAny<IProgress<KnowledgeProgress>>(), It.IsAny<CancellationToken>()))
                .Callback<string, DirectoryInfo, bool, IProgress<KnowledgeProgress>?, CancellationToken>(
                    (_, _, _, progress, _) => seenBySpecifications = progress)
                .ReturnsAsync(Files("KerML.pdf"));

            var reporter = new Progress<KnowledgeProgress>();

            await this.installer.InstallAsync(
                new ReleaseInstallRequest { Tag = "2026-05", IncludeSpecifications = true },
                reporter,
                CancellationToken.None);

            Assert.Multiple(() =>
            {
                Assert.That(seenByMetamodel, Is.SameAs(reporter));
                Assert.That(seenByTextual, Is.SameAs(reporter));
                Assert.That(seenBySpecifications, Is.SameAs(reporter));
            });
        }

        private static IReadOnlyList<FileInfo> Files(params string[] names) =>
            Array.ConvertAll(names, name => new FileInfo(name));

        private static InstalledVersion Version(string tag) =>
            new(
                tag,
                new UpstreamReference(Upstream.ReleaseRepository, "abc123"),
                new UpstreamReference(Upstream.PilotRepository, "def456"));
    }
}
