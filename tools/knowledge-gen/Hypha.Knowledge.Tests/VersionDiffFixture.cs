// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json.Nodes;

    using Hypha.Knowledge.Api;
    using Hypha.Knowledge.Comparison;
    using Hypha.Knowledge.Grammar;
    using Hypha.Knowledge.Layout;
    using Hypha.Knowledge.Query;
    using Hypha.Knowledge.Releases;

    // Two releases and two API versions that start out the same: the newer one is a copy of QueryFixture's,
    // with its own tag written wherever a generated file holds one. A test edits the newer copy and expects
    // exactly the changes those edits make.
    internal sealed class VersionDiffFixture : IDisposable
    {
        public const string Newer = "2026-08";

        public const string NewerApi = "2026-06";

        private const string LibraryPage = "packages/ISQBase.md";

        private readonly QueryFixture inner = new();

        public VersionDiffFixture()
        {
            File.WriteAllText(
                this.Layout.GrammarIndex(QueryFixture.Tag).FullName,
                GrammarFile.Render(new GrammarDocument(
                    GrammarDocument.CurrentSchemaVersion,
                    QueryFixture.Tag,
                    new SortedDictionary<string, IReadOnlyList<GrammarProduction>>(StringComparer.Ordinal)
                    {
                        ["graphical"] = [new("node", "8.2.3", null, "node =\n    a"), new("node", "8.2.3", null, "node =|\n    b")],
                        ["kerml"] = [new("Feature", "8.2.4", null, "Feature =\n    'feature'")],
                        ["sysml"] = [new("PartUsage", "8.2.2", null, "PartUsage =\n    'part' Usage"), new("Usage", "8.2.2", null, "Usage =\n    Name")],
                    })));
            this.WriteLibrary(QueryFixture.Tag, "package ISQBase {\n    attribute mass;\n}");
            QueryFixture.WriteSpecification(
                this.Layout.SpecificationCatalog(QueryFixture.Tag, ReleaseStatus.TransformationDocument),
                "SysMLTransformation",
                ("7.1", "Overview", "10", true, "07.01-overview.md"));

            KnowledgeLookupTests.Install(this.Layout, QueryFixture.Tag, Newer);
            Copy(this.Layout.Knowledge(QueryFixture.Tag), this.Layout.Knowledge(Newer), QueryFixture.Tag, Newer);

            ApiVersionManifestFile.Write(
                ApiVersionManifest.Build(QueryFixture.ApiVersion, [Version(QueryFixture.ApiVersion), Version(NewerApi)]),
                this.ApiLayout.VersionManifest.FullName);
            Copy(this.ApiLayout.Knowledge(QueryFixture.ApiVersion), this.ApiLayout.Knowledge(NewerApi), QueryFixture.ApiVersion, NewerApi);
        }

        public DirectoryInfo Root => this.inner.Root;

        public KnowledgeLayout Layout => this.inner.Layout;

        public ApiLayout ApiLayout => this.inner.ApiLayout;

        public KnowledgeQuery Query => this.inner.Query;

        public ApiQuery Api => this.inner.Api;

        public void Dispose() => this.inner.Dispose();

        public VersionDiff Language(string? area = null, string? element = null) =>
            this.Query.Diff(QueryFixture.Tag, Newer, area: area, element: element).Value!;

        public DiffArea Area(string area, string? element = null) => this.Language(area, element).Areas.Single();

        public bool Finds(string area, string element) =>
            this.Query.Diff(QueryFixture.Tag, Newer, area: area, element: element).Found;

        public DiffArea Transformation(string? element = null) =>
            this.Query.Diff(QueryFixture.Tag, Newer, DiffSubjects.Transformation, DiffAreas.Specification, element).Value!.Areas.Single();

        public DiffArea ApiArea(string area, string? element = null) =>
            this.Api.Diff(QueryFixture.ApiVersion, NewerApi, area, element).Value!.Areas.Single();

        public static void Edit(FileInfo file, Action<JsonNode> edit)
        {
            var document = JsonNode.Parse(File.ReadAllText(file.FullName))!;
            edit(document);
            File.WriteAllText(file.FullName, document.ToJsonString());
        }

        // The one file of the library whose text the tests edit.
        public void WriteLibrary(string tag, string model) =>
            File.WriteAllText(
                Path.Combine(this.Layout.ModelLibrary(tag).FullName, LibraryPage),
                $"---\nname: ISQBase\n---\n\n# ISQBase\n\n```sysml\n{model}\n```\n\n## Declarations\n");

        public DiffArea CompareLibrary(string from, string to)
        {
            this.WriteLibrary(QueryFixture.Tag, from);
            this.WriteLibrary(Newer, to);

            return this.Area(DiffAreas.Library);
        }

        public void WriteExample(string tag, string model) =>
            File.WriteAllText(
                Path.Combine(this.Layout.Examples(tag).FullName, "sysml-src-examples-vehicle-example-vehicle.md"),
                $"---\ntag: {tag}\n---\n\n```sysml\n{model}\n```\n");

        private static InstalledApiVersion Version(string version) =>
            new(
                version,
                new UpstreamReference(ApiUpstream.ServicesRepository, "abc"),
                new UpstreamReference(Upstream.ReleaseRepository, "def"),
                new UpstreamReference(Upstream.PilotRepository, "ghi"),
                ApiUpstream.PimDocument);

        private static void Copy(DirectoryInfo from, DirectoryInfo to, string tag, string newer)
        {
            foreach (var file in from.EnumerateFiles("*", SearchOption.AllDirectories))
            {
                // No area reads the metaclass pages; the graph holds what they say.
                if (file.Directory!.Name == "elements")
                {
                    continue;
                }

                var target = Path.Combine(to.FullName, Path.GetRelativePath(from.FullName, file.FullName));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.WriteAllText(target, File.ReadAllText(file.FullName).Replace(tag, newer, StringComparison.Ordinal));
            }
        }
    }
}
