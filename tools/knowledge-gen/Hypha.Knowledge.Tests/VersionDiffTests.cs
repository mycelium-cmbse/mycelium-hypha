// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;

    using Hypha.Knowledge.Comparison;
    using Hypha.Knowledge.Lookup;
    using Hypha.Knowledge.Query;

    using Microsoft.Extensions.DependencyInjection;

    using Moq;

    // What holds for every area of the diff: the subjects, the summary, and areas that cannot be compared.
    [TestFixture]
    public class VersionDiffTests
    {
        private static readonly string[] LanguageAreas =
            ["metamodel", "cross-references", "grammar", "keywords", "library", "examples", "specification"];

        private static readonly string[] ApiAreas = ["pim", "openapi", "cross-references", "specification"];

        private VersionDiffFixture fixture = null!;

        [SetUp]
        public void SetUp() => this.fixture = new VersionDiffFixture();

        [TearDown]
        public void TearDown() => this.fixture.Dispose();

        [TestCase(null, "transformation,api")]
        [TestCase("language", "transformation,api")]
        [TestCase("transformation", "language,api")]
        public void A_subject_names_the_ones_it_leaves_out_and_lists_its_areas_as_unchanged(string? subject, string others)
        {
            var diff = this.fixture.Query.Diff(QueryFixture.Tag, VersionDiffFixture.Newer, subject).Value!;

            Assert.Multiple(() =>
            {
                Assert.That(diff.Subject, Is.EqualTo(subject ?? "language"));
                Assert.That(string.Join(',', diff.SubjectsNotCompared), Is.EqualTo(others));
                Assert.That(diff.Areas.Select(area => area.Area), Is.EqualTo(subject == "transformation" ? ["specification"] : LanguageAreas));

                // The two differ in their tag everywhere a file holds one, which is not a change.
                Assert.That(diff.Areas.Select(area => $"{area.Status} {area.Reason}"), Is.All.EqualTo("unchanged "));
            });
        }

        [Test]
        public void The_api_subject_compares_api_versions_through_either_query()
        {
            var through = this.fixture.Query.Diff(QueryFixture.ApiVersion, VersionDiffFixture.NewerApi, DiffSubjects.Api);
            var api = this.fixture.Api.Diff(QueryFixture.ApiVersion, VersionDiffFixture.NewerApi);

            Assert.Multiple(() =>
            {
                Assert.That(api.Value!.Areas.Select(area => area.Area), Is.EqualTo(ApiAreas));
                Assert.That(api.Value.Areas.Select(area => $"{area.Status} {area.Reason}"), Is.All.EqualTo("unchanged "));
                Assert.That(api.Value.SubjectsNotCompared, Is.EqualTo(new[] { "language", "transformation" }));
                Assert.That(api.Value.To, Is.EqualTo(new DiffSide(VersionDiffFixture.NewerApi, $"knowledge/api/{VersionDiffFixture.NewerApi}")));
                Assert.That(Json(through), Is.EqualTo(Json(api)));
            });
        }

        [Test]
        public void A_version_compared_with_itself_is_unchanged_everywhere()
        {
            Assert.Multiple(() =>
            {
                Assert.That(this.fixture.Query.Diff(QueryFixture.Tag, QueryFixture.Tag).Value!.Areas.Select(area => area.Status), Is.All.EqualTo("unchanged"));
                Assert.That(
                    this.fixture.Api.Diff(QueryFixture.ApiVersion, QueryFixture.ApiVersion).Value!.Areas.Select(area => area.Status),
                    Is.All.EqualTo("unchanged"));
            });
        }

        [Test]
        public void A_summary_counts_the_changes_of_each_kind_and_an_area_lists_them()
        {
            this.ChangeKeywords();

            var summary = this.fixture.Language().Areas.Single(area => area.Area == DiffAreas.Keywords);
            var listed = this.fixture.Area(DiffAreas.Keywords);

            Assert.Multiple(() =>
            {
                Assert.That(summary.Status, Is.EqualTo(DiffArea.Changed));
                Assert.That(summary.Counts, Is.EqualTo(new Dictionary<string, int> { ["added"] = 1, ["changed"] = 1, ["removed"] = 1 }));
                Assert.That(summary.Changes, Is.Null);
                Assert.That(listed.Counts, Is.EqualTo(summary.Counts));
                Assert.That(listed.Changes, Has.Count.EqualTo(3));
                Assert.That(listed.NextOffset, Is.Null);
            });
        }

        [Test]
        public void A_long_list_is_read_in_parts()
        {
            this.ChangeKeywords();

            DiffArea Part(int offset, int? limit) =>
                this.fixture.Query.Diff(QueryFixture.Tag, VersionDiffFixture.Newer, area: DiffAreas.Keywords, offset: offset, limit: limit).Value!.Areas.Single();

            var all = this.fixture.Area(DiffAreas.Keywords).Changes!;
            var first = Part(0, 2);
            var second = Part(first.NextOffset!.Value, 2);

            Assert.Multiple(() =>
            {
                Assert.That(first.Changes!.Concat(second.Changes!), Is.EqualTo(all));
                Assert.That(first.NextOffset, Is.EqualTo(2));
                Assert.That(second.NextOffset, Is.Null);
                Assert.That(second.Counts!.Values.Sum(), Is.EqualTo(3));
                Assert.That(Part(0, 3).NextOffset, Is.Null);
                Assert.That(Part(1, null).Changes, Is.EqualTo(all.Skip(1)));
                Assert.That(Part(9, 2).Changes, Is.Empty);
                Assert.That(Part(9, 2).NextOffset, Is.Null);
                Assert.That(() => Part(-1, null), Throws.TypeOf<ArgumentOutOfRangeException>());
                Assert.That(() => Part(0, 0), Throws.TypeOf<ArgumentOutOfRangeException>());
            });
        }

        [Test]
        public void An_area_without_data_is_not_compared_and_the_others_still_are()
        {
            File.Delete(this.fixture.Layout.GrammarIndex(QueryFixture.Tag).FullName);
            File.Delete(this.fixture.Layout.SpecificationCatalog(VersionDiffFixture.Newer, "sysml2").FullName);
            File.Delete(this.fixture.Layout.MetamodelGraph(VersionDiffFixture.Newer).FullName);
            File.WriteAllText(this.fixture.Layout.ExamplesIndex(VersionDiffFixture.Newer).FullName, "not json");

            var areas = this.fixture.Language().Areas.ToDictionary(area => area.Area);

            Assert.Multiple(() =>
            {
                Assert.That(
                    areas.Values.Where(area => area.Status == DiffArea.NotCompared).Select(area => area.Area),
                    Is.EqualTo(new[] { "metamodel", "grammar", "examples", "specification" }));
                Assert.That(areas["grammar"].Reason, Does.Contain($"hypha generate --tag {QueryFixture.Tag}").And.Contain("hypha_install_release (makeDefault false"));
                Assert.That(areas["specification"].Reason, Does.Contain($"hypha fetch --tag {VersionDiffFixture.Newer} --no-default"));
                Assert.That(areas["grammar"].Counts, Is.Null);
                Assert.That(areas["keywords"].Status, Is.EqualTo(DiffArea.Unchanged));
                Assert.That(areas["cross-references"].Status, Is.EqualTo(DiffArea.Unchanged));
            });
        }

        [TestCase("grammar")]
        [TestCase("keywords")]
        [TestCase("library")]
        [TestCase("examples")]
        [TestCase("specification")]
        public void Documents_of_different_schema_versions_are_not_compared(string area)
        {
            var layout = this.fixture.Layout;
            var file = area switch
            {
                "grammar" => layout.GrammarIndex(VersionDiffFixture.Newer),
                "keywords" => layout.Keywords(VersionDiffFixture.Newer),
                "library" => layout.ModelLibraryIndex(VersionDiffFixture.Newer),
                "examples" => layout.ExamplesIndex(VersionDiffFixture.Newer),
                _ => layout.SpecificationCatalog(VersionDiffFixture.Newer, "kerml"),
            };
            VersionDiffFixture.Edit(file, document => document["schemaVersion"] = "9.9.9");

            Assert.Multiple(() =>
            {
                Assert.That(this.fixture.Area(area).Status, Is.EqualTo(DiffArea.NotCompared));
                Assert.That(this.fixture.Area(area).Reason, Does.Contain("9.9.9").And.Contain("hypha generate --tag"));
            });
        }

        [Test]
        public void The_transformation_says_how_to_add_its_text()
        {
            Directory.Delete(this.fixture.Layout.SpecificationCatalog(VersionDiffFixture.Newer, "sysml2-transformation").DirectoryName!, recursive: true);

            Assert.Multiple(() =>
            {
                Assert.That(this.fixture.Transformation().Status, Is.EqualTo(DiffArea.NotCompared));
                Assert.That(this.fixture.Transformation().Reason, Does.Contain("Transformation").And.Contain($"hypha fetch --tag {VersionDiffFixture.Newer}"));
                Assert.That(this.fixture.Area(DiffAreas.Specification).Status, Is.EqualTo(DiffArea.Unchanged));
            });
        }

        [Test]
        public void An_element_is_looked_up_in_every_area()
        {
            this.ChangeKeywords();

            var partUsage = this.fixture.Language(element: "PartUsage").Areas.ToDictionary(area => area.Area, area => area.Status);
            var reference = this.fixture.Language(element: "ref").Areas.Single(area => area.Status != DiffArea.NotFound);

            Assert.Multiple(() =>
            {
                Assert.That(partUsage["metamodel"], Is.EqualTo("unchanged"));
                Assert.That(partUsage["cross-references"], Is.EqualTo("unchanged"));
                Assert.That(partUsage["grammar"], Is.EqualTo("unchanged"));
                Assert.That(partUsage["keywords"], Is.EqualTo("not-found"));
                Assert.That(reference.Area, Is.EqualTo("keywords"));
                Assert.That(reference.Changes!.Single().Kind, Is.EqualTo("removed"));
            });
        }

        [Test]
        public void A_name_in_neither_version_is_not_found_unless_an_area_could_not_be_compared()
        {
            var everywhere = this.fixture.Query.Diff(QueryFixture.Tag, VersionDiffFixture.Newer, element: "NoSuchName");
            File.Delete(this.fixture.Layout.GrammarIndex(VersionDiffFixture.Newer).FullName);
            var partly = this.fixture.Query.Diff(QueryFixture.Tag, VersionDiffFixture.Newer, element: "NoSuchName");

            Assert.Multiple(() =>
            {
                Assert.That(everywhere.Found, Is.False);
                Assert.That(partly.Value!.Areas.Select(area => area.Status).Distinct(), Is.EquivalentTo(new[] { "not-found", "not-compared" }));
            });
        }

        [Test]
        public void An_unknown_subject_or_area_names_the_ones_there_are()
        {
            var query = this.fixture.Query;

            Assert.Multiple(() =>
            {
                Assert.That(
                    () => query.Diff(QueryFixture.Tag, VersionDiffFixture.Newer, "uml"),
                    Throws.ArgumentException.With.Message.Contains("language, transformation, api"));
                Assert.That(
                    () => query.Diff(QueryFixture.Tag, VersionDiffFixture.Newer, area: "pim"),
                    Throws.ArgumentException.With.Message.Contains(string.Join(", ", LanguageAreas)));
                Assert.That(
                    () => this.fixture.Api.Diff(QueryFixture.ApiVersion, VersionDiffFixture.NewerApi, "grammar"),
                    Throws.ArgumentException.With.Message.Contains(string.Join(", ", ApiAreas)));
            });
        }

        [Test]
        public void A_version_that_is_not_installed_says_how_to_install_it_and_whether_it_is_on_the_other_axis()
        {
            Assert.Multiple(() =>
            {
                Assert.That(
                    () => this.fixture.Query.Diff("2020-01", VersionDiffFixture.Newer),
                    Throws.TypeOf<KnowledgeLookupException>().With.Message.Contains("2020-01").And.Message.Contains("hypha_install_release").And.Message.Not.Contains("API version"));
                Assert.That(
                    () => this.fixture.Query.Diff(QueryFixture.Tag, VersionDiffFixture.NewerApi),
                    Throws.TypeOf<KnowledgeLookupException>().With.Message.Contains("installed as an API version").And.Message.Contains("'api'"));
                Assert.That(
                    () => this.fixture.Api.Diff(QueryFixture.ApiVersion, VersionDiffFixture.Newer),
                    Throws.TypeOf<KnowledgeLookupException>().With.Message.Contains("installed as a release").And.Message.Contains("hypha api fetch"));
            });
        }

        [Test]
        public void The_answer_leaves_out_what_does_not_apply_and_is_the_same_each_time()
        {
            this.ChangeKeywords();

            var summary = JsonNode.Parse(Json(this.fixture.Query.Diff(QueryFixture.Tag, VersionDiffFixture.Newer)))!["value"]!;
            var unchanged = summary["areas"]![0]!.AsObject();

            string Listed() => Json(this.fixture.Query.Diff(QueryFixture.Tag, VersionDiffFixture.Newer, area: DiffAreas.Keywords));

            var first = Listed();
            var again = Listed();

            Assert.Multiple(() =>
            {
                Assert.That(unchanged.Select(property => property.Key), Is.EqualTo(new[] { "area", "status", "source" }));
                Assert.That(again, Is.EqualTo(first));
                Assert.That(
                    JsonNode.Parse(first)!["value"]!["areas"]![0]!["changes"]!.AsArray()
                        .Single(change => (string?)change!["element"] == "new")!.AsObject().Select(property => property.Key),
                    Is.EqualTo(new[] { "element", "elementKind", "kind", "field", "from", "to", "scope" }));
            });
        }

        [Test]
        public void Every_area_of_every_subject_is_registered()
        {
            using var provider = new ServiceCollection()
                .AddHyphaKnowledge(options => options.RepositoryRoot = this.fixture.Root)
                .BuildServiceProvider();
            var query = provider.GetRequiredService<IKnowledgeQuery>();
            var digests = provider.GetRequiredService<IPageDigests>();

            IEnumerable<string> Areas(string from, string to, string subject) =>
                query.Diff(from, to, subject).Value!.Areas.Select(area => $"{area.Area} {area.Status}");

            Assert.Multiple(() =>
            {
                Assert.That(
                    Areas(QueryFixture.Tag, VersionDiffFixture.Newer, DiffSubjects.Language), Is.EqualTo(LanguageAreas.Select(area => $"{area} unchanged")));
                Assert.That(Areas(QueryFixture.Tag, VersionDiffFixture.Newer, DiffSubjects.Transformation), Is.EqualTo(new[] { "specification unchanged" }));
                Assert.That(
                    Areas(QueryFixture.ApiVersion, VersionDiffFixture.NewerApi, DiffSubjects.Api), Is.EqualTo(ApiAreas.Select(area => $"{area} unchanged")));
                Assert.That(provider.GetRequiredService<IPageDigests>(), Is.SameAs(digests));
            });
        }

        [TestCase("pim")]
        [TestCase("openapi")]
        [TestCase("cross-references")]
        [TestCase("specification")]
        public void Api_documents_of_different_schema_versions_are_not_compared(string area)
        {
            var layout = this.fixture.ApiLayout;
            var file = area switch
            {
                "pim" => layout.PimGraph(VersionDiffFixture.NewerApi),
                "openapi" => layout.OpenApiIndex(VersionDiffFixture.NewerApi),
                "cross-references" => layout.CrossReferences(VersionDiffFixture.NewerApi),
                _ => layout.SpecificationCatalog(VersionDiffFixture.NewerApi),
            };
            VersionDiffFixture.Edit(file, document => document["schemaVersion"] = "9.9.9");

            Assert.Multiple(() =>
            {
                Assert.That(this.fixture.ApiArea(area).Status, Is.EqualTo(DiffArea.NotCompared));
                Assert.That(this.fixture.ApiArea(area).Reason, Does.Contain("9.9.9").And.Contain("hypha api generate"));
            });
        }

        [Test]
        public void The_comparers_run_in_their_own_order_and_every_collaborator_is_needed()
        {
            static IAreaComparer Comparer(string area, int order) =>
                Mock.Of<IAreaComparer>(comparer =>
                    comparer.Subject == DiffSubjects.Language
                    && comparer.Area == area
                    && comparer.Order == order
                    && comparer.Compare(It.IsAny<string>(), It.IsAny<string>()) == new AreaComparison(Array.Empty<VersionChange>(), _ => null, null));

            var differ = new VersionDiffer(this.fixture.Layout, this.fixture.ApiLayout, [Comparer("second", 2), Comparer("first", 1)]);

            Assert.Multiple(() =>
            {
                Assert.That(
                    differ.Diff(QueryFixture.Tag, VersionDiffFixture.Newer).Value!.Areas.Select(area => area.Area), Is.EqualTo(new[] { "first", "second" }));
                Assert.That(() => new VersionDiffer(null!, this.fixture.ApiLayout, []), Throws.ArgumentNullException);
                Assert.That(() => new VersionDiffer(this.fixture.Layout, null!, []), Throws.ArgumentNullException);
                Assert.That(() => new VersionDiffer(this.fixture.Layout, this.fixture.ApiLayout, null!), Throws.ArgumentNullException);
            });
        }

        [Test]
        public void The_digests_of_an_index_are_computed_once_and_a_failure_is_not_kept()
        {
            var digests = new PageDigests();
            var index = new object();
            var reads = 0;

            string Read(string key)
            {
                System.Threading.Interlocked.Increment(ref reads);

                return key == "bad" ? throw new KnowledgeLookupException("unreadable") : key;
            }

            Assert.Multiple(() =>
            {
                Assert.That(() => digests.Of(index, ["good", "bad"], Read), Throws.TypeOf<KnowledgeLookupException>().With.Message.EqualTo("unreadable"));

                var found = digests.Of(index, ["a", "b"], Read);
                var before = reads;

                Assert.That(found["a"], Is.Not.EqualTo(found["b"]));
                Assert.That(digests.Of(index, ["a", "b"], Read), Is.SameAs(found));
                Assert.That(reads, Is.EqualTo(before));
            });
        }

        private static string Json(QueryResult<VersionDiff> result) =>
            JsonSerializer.Serialize(result, QueryJsonContext.Readable.QueryResultVersionDiff);

        // 'new' becomes reserved, 'ref' is removed and 'fresh' is added, all in SysML.
        private void ChangeKeywords() =>
            VersionDiffFixture.Edit(this.fixture.Layout.Keywords(VersionDiffFixture.Newer), document =>
            {
                var entries = document["grammars"]!["sysml"]!["entries"]!.AsObject();
                var kind = (string)entries["new"]!["kind"]!;
                entries["new"]!["kind"] = kind == "reserved" ? "contextual" : "reserved";
                entries.Remove("ref");
                entries["fresh"] = entries["new"]!.DeepClone();
            });
    }
}
