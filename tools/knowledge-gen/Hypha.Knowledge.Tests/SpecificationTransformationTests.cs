// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System;
    using System.IO;
    using System.Linq;

    using Hypha.Knowledge.CrossReferences;
    using Hypha.Knowledge.Layout;
    using Hypha.Knowledge.Query;

    // Part 2 of the SysML v2 specification, the SysML v1 to v2 Transformation: optional, read when it is
    // named, and left out of a search that names no specification. The fixture's release does not hold it.
    [TestFixture]
    public class SpecificationTransformationTests
    {
        private const string Transformation = "sysml2-transformation";

        private QueryFixture fixture = null!;

        [SetUp]
        public void SetUp() => this.fixture = new QueryFixture();

        [TearDown]
        public void TearDown() => this.fixture.Dispose();

        [Test]
        public void A_clause_of_the_transformation_is_read_as_normative_text()
        {
            this.Generate();

            var result = this.fixture.Query.Clause(Transformation, "7.8.2");

            Assert.Multiple(() =>
            {
                Assert.That(result.Value!.Document, Is.EqualTo(Transformation));
                Assert.That(result.Value.Title, Is.EqualTo("PartUsage"));
                Assert.That(result.Value.Text, Does.Contain("mapped needle"));
                Assert.That(result.Grounding.Tier, Is.EqualTo(Provenance.Normative));
                Assert.That(result.Grounding.Source, Does.Contain($"spec/{Transformation}/"));
            });
        }

        [Test]
        public void An_address_of_the_transformation_resolves_to_its_page()
        {
            this.Generate();

            var address = HyphaAddress.Parse($"hypha://{QueryFixture.Tag}/{Transformation}/7.8.2");

            Assert.That(this.fixture.Query.Resolve(address).Value!.Title, Is.EqualTo("PartUsage"));
        }

        [Test]
        public void A_release_without_it_says_which_text_is_missing_while_the_language_is_still_answered()
        {
            var clause = this.fixture.Query.Clause(Transformation, "7.8.2");
            var search = this.fixture.Query.SearchSpecification("needle", Transformation);
            var resolved = this.fixture.Query.Resolve(new HyphaAddress(QueryFixture.Tag, Transformation, "7.8.2"));

            Assert.Multiple(() =>
            {
                foreach (var unavailable in new[] { clause.Unavailable, search.Unavailable, resolved.Unavailable })
                {
                    Assert.That(
                        unavailable,
                        Does.Contain("SysML v1 to v2 Transformation")
                            .And.Contain($"hypha fetch --tag {QueryFixture.Tag} --no-default")
                            .And.Contain("hypha generate spec"));
                }

                Assert.That(this.fixture.Query.Clause("sysml2", "1").Found, Is.True);
                var named = this.fixture.Query.Search("PartUsage", kind: Transformation);
                Assert.That(named.Value, Is.Empty);
                Assert.That(named.Unavailable, Does.Contain("SysML v1 to v2 Transformation"));
                Assert.That(this.fixture.Query.Search("PartUsage").Unavailable, Is.Null);
            });
        }

        [Test]
        public void The_language_s_missing_text_is_not_called_the_transformation()
        {
            Directory.Delete(this.fixture.Layout.SpecificationCatalog(QueryFixture.Tag, "sysml2").DirectoryName!, recursive: true);

            Assert.That(this.fixture.Query.Clause("sysml2", "1").Unavailable, Does.Not.Contain("Transformation"));
        }

        [Test]
        public void A_text_search_reads_it_only_when_it_is_named()
        {
            this.Generate();
            this.Page("sysml2", "01-scope.md", "one needle");

            Assert.Multiple(() =>
            {
                Assert.That(this.Found(null), Is.EqualTo(new[] { "sysml2 1" }));
                Assert.That(this.Found("sysml2"), Is.EqualTo(new[] { "sysml2 1" }));
                Assert.That(this.Found(Transformation), Is.EqualTo(new[] { $"{Transformation} 7.8.2" }));
            });
        }

        [Test]
        public void A_text_search_that_names_none_does_not_fall_back_to_it()
        {
            this.Generate();

            foreach (var document in new[] { "kerml", "sysml2" })
            {
                var catalog = this.fixture.Layout.SpecificationCatalog(QueryFixture.Tag, document).Directory!;

                if (catalog.Exists)
                {
                    catalog.Delete(recursive: true);
                }
            }

            var result = this.fixture.Query.SearchSpecification("needle");

            Assert.Multiple(() =>
            {
                Assert.That(result.Value, Is.Null);
                Assert.That(result.Unavailable, Does.Contain("hypha generate spec").And.Not.Contain("Transformation"));
                Assert.That(this.Found(Transformation), Is.Not.Empty);
            });
        }

        [Test]
        public void A_search_by_name_that_names_no_specification_searches_what_there_is()
        {
            Directory.Delete(this.fixture.Layout.SpecificationCatalog(QueryFixture.Tag, "sysml2").DirectoryName!, recursive: true);

            var result = this.fixture.Query.Search("PartUsage");

            Assert.Multiple(() =>
            {
                Assert.That(result.Unavailable, Is.Null);
                Assert.That(result.Value, Is.Not.Empty);
                Assert.That(this.fixture.Query.Search("PartUsage", kind: "sysml2").Unavailable, Does.Contain("hypha generate spec"));
            });
        }

        [Test]
        public void A_search_by_name_reads_it_only_when_it_is_named()
        {
            this.Generate();

            Assert.Multiple(() =>
            {
                Assert.That(
                    this.fixture.Query.Search("PartUsage", limit: KnowledgeQuery.MaxSearchHits).Value!.Select(hit => hit.Address.Kind),
                    Does.Contain("sysml2").And.Not.Contain(Transformation));
                Assert.That(
                    this.fixture.Query.Search("PartUsage", kind: Transformation).Value!.Select(hit => hit.Address),
                    Is.EqualTo(new[] { new HyphaAddress(QueryFixture.Tag, Transformation, "7.8.2") }));
            });
        }

        [Test]
        public void A_search_of_another_kind_reads_no_specification()
        {
            this.Generate();

            Assert.That(
                this.fixture.Query.Search("PartUsage", kind: HyphaAddress.Metamodel).Value!.Select(hit => hit.Address.Kind).Distinct(),
                Is.EqualTo(new[] { HyphaAddress.Metamodel }));
        }

        [Test]
        public void A_document_that_is_none_of_them_is_refused_naming_all_three()
        {
            Assert.That(
                () => this.fixture.Query.Clause("uml", "1"),
                Throws.ArgumentException.With.Message.Contains("kerml, sysml2, sysml2-transformation"));
        }

        [Test]
        public void A_release_counts_as_having_its_specification_text_without_it()
        {
            var artifacts = ReleaseStatus.Read(this.fixture.Layout, QueryFixture.Tag).Artifacts;

            Assert.That(artifacts.Specification, Is.True);
        }

        private void Generate()
        {
            QueryFixture.WriteSpecification(
                this.fixture.Layout.SpecificationCatalog(QueryFixture.Tag, Transformation),
                "SysMLTransformation",
                ("7.8.2", "PartUsage", "120", true, "07.08.02-partusage.md"));
            this.Page(Transformation, "07.08.02-partusage.md", "a mapped needle and another needle");
        }

        private string[] Found(string? document) =>
            [.. this.fixture.Query.SearchSpecification("needle", document).Value!.Hits.Select(match => $"{match.Address.Kind} {match.Address.Name}")];

        private void Page(string document, string file, string text) =>
            File.WriteAllText(
                Path.Combine(this.fixture.Layout.SpecificationCatalog(QueryFixture.Tag, document).DirectoryName!, file),
                $"---\nclause: \"x\"\n---\n\n{text}\n");
    }
}
