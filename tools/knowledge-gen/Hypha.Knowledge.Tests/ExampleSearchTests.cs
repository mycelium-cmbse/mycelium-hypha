// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;

    using Hypha.Knowledge.Api;
    using Hypha.Knowledge.Layout;
    using Hypha.Knowledge.Lookup;
    using Hypha.Knowledge.Query;
    using Hypha.Knowledge.TextSearch;
    using Hypha.Knowledge.TextualNotation;

    using Moq;

    [TestFixture]
    public class ExampleSearchTests
    {
        private QueryFixture fixture = null!;

        [SetUp]
        public void SetUp()
        {
            this.fixture = new QueryFixture();
            this.Install(
                ("sysml/src/training/17. Control/Fork Join Example.sysml", "package 'Brake' {\n\tthen fork;\n\t\tthen monitor;\n\tjoin done;\n\tif x > 1 { }\n}"),
                ("sysml/src/examples/Port Tests/Ports.sysml", "// How a port is conjugated.\nport def P;\nport p:~P;\nforce;"),
                ("kerml/src/examples/Camera.kerml", "class Camera :> Object;\nfeature lens :>> parts;"));
        }

        [TearDown]
        public void TearDown() => this.fixture.Dispose();

        [Test]
        public void A_hit_says_what_the_model_is_and_shows_the_lines()
        {
            var result = this.fixture.Query.SearchExamples("fork join wibble with #");
            var hit = result.Value!.Hits.Single();

            Assert.Multiple(() =>
            {
                Assert.That(hit.Address, Is.EqualTo(new HyphaAddress(QueryFixture.Tag, "examples", "sysml-src-training-17-control-fork-join-example")));
                Assert.That((hit.Name, hit.Language), Is.EqualTo(("Fork Join Example", "SysML")));
                Assert.That(hit.Source, Is.EqualTo("sysml/src/training/17. Control/Fork Join Example.sysml"));
                Assert.That(hit.Matched, Is.EqualTo(new[] { "fork", "join" }));
                Assert.That(hit.Excerpt, Does.StartWith("\tthen fork;\n\t\tthen monitor;"));
                Assert.That(result.Value.Total, Is.EqualTo(1));
                Assert.That(result.Value.Unmatched, Is.EqualTo(new[] { "wibble" }));
                Assert.That(result.Value.Ignored, Is.EqualTo(new[] { "with", "#" }));
                Assert.That(result.Grounding.Tier, Is.EqualTo("DERIVED"));
                Assert.That(result.Grounding.Source, Is.EqualTo($"knowledge/{QueryFixture.Tag}/textual-notation/examples"));
            });
        }

        [Test]
        public void The_line_of_a_hit_is_where_a_lookup_starts_to_read()
        {
            var hit = this.fixture.Query.SearchExamples("fork").Value!.Hits.Single();
            var page = new KnowledgeLookup(this.fixture.Layout, this.fixture.Documents)
                .Lookup(new LookupRequest(KnowledgeKind.Examples, hit.Address.Name, null, hit.Line));

            Assert.That(page.Content, Does.StartWith(hit.Excerpt));
        }

        [TestCase("control", "Fork Join Example", Description = "a folder of the path")]
        [TestCase("conjugated", "Ports", Description = "a comment")]
        [TestCase("~", "Ports", Description = "an operator")]
        [TestCase(":>>", "Camera")]
        [TestCase("\":>\"", "Camera", Description = "an operator as a phrase")]
        [TestCase("\"port def\"", "Ports")]
        [TestCase("\"~P\"", "Ports", Description = "an operator against another one")]
        [TestCase("\"17. Control\"", "Fork Join Example", Description = "a phrase of the path")]
        [TestCase("\"port tests\" conjugated", "Ports")]
        [TestCase("\"sysml/src\"", "", Description = "nor do they as a phrase")]
        [TestCase("if", "Fork Join Example", Description = "a keyword alone, though a common word")]
        [TestCase("port \"if\"", "Fork Join Example", Description = "a keyword between double quotes is needed")]
        [TestCase("src sysml", "", Description = "the folders all paths share say nothing")]
        [TestCase("\"for\"", "", Description = "no part of a word")]
        public void Text_comments_operators_and_paths_are_searched(string text, string expected)
        {
            var answer = this.fixture.Query.SearchExamples(text).Value!;

            Assert.That(string.Join('|', answer.Hits.Select(hit => hit.Name)), Is.EqualTo(expected));
        }

        [Test]
        public void A_keyword_that_is_a_common_word_is_left_out_beside_other_words()
        {
            var answer = this.fixture.Query.SearchExamples("if port").Value!;

            Assert.Multiple(() =>
            {
                Assert.That(answer.Hits.Select(hit => hit.Name), Is.EqualTo(new[] { "Ports" }));
                Assert.That(answer.Ignored, Is.EqualTo(new[] { "if" }));
            });
        }

        [Test]
        public void One_language_is_searched_when_asked_and_the_total_counts_beyond_the_limit()
        {
            this.Install(
                ("sysml/src/beta.sysml", "needle;"), ("sysml/src/alpha.sysml", "needle;"), ("kerml/src/gamma.kerml", "needle;"));

            string[] Names(string? language, int limit = 10) =>
                [.. this.fixture.Query.SearchExamples("needle", language, limit).Value!.Hits.Select(hit => hit.Name)];

            Assert.Multiple(() =>
            {
                Assert.That(Names(null), Is.EqualTo(new[] { "gamma", "alpha", "beta" }), "a tie is KerML first, then by page name");
                Assert.That(Names("sysml"), Is.EqualTo(new[] { "alpha", "beta" }));
                Assert.That(Names("SysML"), Is.EqualTo(Names("sysml")), "as a hit names it");
                Assert.That(Names("kerml"), Is.EqualTo(new[] { "gamma" }));
                Assert.That(Names(null, limit: 1), Is.EqualTo(new[] { "gamma" }));
                Assert.That(this.fixture.Query.SearchExamples("needle", limit: 1).Value!.Total, Is.EqualTo(3));
            });
        }

        [Test]
        public void A_phrase_only_the_path_holds_is_matched_and_shows_the_start_of_the_model()
        {
            var hit = this.fixture.Query.SearchExamples("\"17. Control\"").Value!.Hits.Single();

            Assert.Multiple(() =>
            {
                Assert.That(hit.Matched, Is.EqualTo(new[] { "17. Control" }));
                Assert.That(hit.Excerpt, Does.StartWith("package 'Brake' {"));
            });
        }

        [Test]
        public void A_model_whose_path_names_the_subject_comes_before_one_that_mentions_it_more_often()
        {
            this.Install(("sysml/src/Needle/z.sysml", "straw;"), ("sysml/src/other/b.sysml", "needle; needle;"));

            Assert.That(this.fixture.Query.SearchExamples("needle").Value!.Hits.Select(hit => hit.Name), Is.EqualTo(new[] { "z", "b" }));
        }

        [Test]
        public void Each_of_many_models_is_shown_with_its_own_lines()
        {
            this.Install([.. Enumerable.Range(0, 150).Select(at => ($"sysml/src/model{at}.sysml", $"needle{at}; needle;"))]);

            var answer = this.fixture.Query.SearchExamples("needle", limit: 200).Value!;

            Assert.Multiple(() =>
            {
                Assert.That(answer.Total, Is.EqualTo(150));
                Assert.That(answer.Hits.Select(hit => hit.Excerpt), Is.EqualTo(answer.Hits.Select(hit => $"needle{hit.Name["model".Length..]}; needle;")));
            });
        }

        [Test]
        public void Each_release_is_searched_in_its_own_models()
        {
            const string Older = "2026-02";
            KnowledgeLookupTests.Install(this.fixture.Layout, QueryFixture.Tag, Older);
            this.Install(Older, ("sysml/src/old.sysml", "wibble;"));
            this.Install(QueryFixture.Tag, ("sysml/src/new.sysml", "wobble;"));

            string[] Found(string text, string? tag)
            {
                var result = this.fixture.Query.SearchExamples(text, tag: tag);

                Assert.That(result.Grounding.Release, Is.EqualTo(tag ?? QueryFixture.Tag));

                return [.. result.Value!.Hits.Select(hit => $"{hit.Address.Tag} {hit.Name}")];
            }

            Assert.Multiple(() =>
            {
                Assert.That(Found("wibble", Older), Is.EqualTo(new[] { $"{Older} old" }));
                Assert.That(Found("wobble", Older), Is.Empty);
                Assert.That(Found("wobble", QueryFixture.Tag), Is.EqualTo(new[] { $"{QueryFixture.Tag} new" }));
                Assert.That(Found("wibble", null), Is.Empty);
                Assert.That(() => this.fixture.Query.SearchExamples("wibble", tag: "2099-01"), Throws.TypeOf<KnowledgeLookupException>());
            });
        }

        [Test]
        public void A_language_without_models_finds_nothing()
        {
            this.Install(("sysml/src/a.sysml", "needle;"));

            var answer = this.fixture.Query.SearchExamples("needle", "kerml").Value!;

            Assert.Multiple(() =>
            {
                Assert.That(answer.Hits, Is.Empty);
                Assert.That(answer.Unmatched, Is.EqualTo(new[] { "needle" }));
            });
        }

        [Test]
        public void A_release_without_an_examples_index_says_how_to_generate_it()
        {
            this.fixture.Layout.ExamplesIndex(QueryFixture.Tag).Delete();

            var result = this.fixture.Query.SearchExamples("fork");

            Assert.Multiple(() =>
            {
                Assert.That(result.Value, Is.Null);
                Assert.That(result.Available, Is.False);
                Assert.That(result.Unavailable, Does.Contain($"hypha generate --tag {QueryFixture.Tag}"));
            });
        }

        [TestCase(null, null, 10)]
        [TestCase(" ", null, 10)]
        [TestCase("\"\"", null, 10)]
        [TestCase("fork", "sysml2", 10)]
        [TestCase("fork", null, 0)]
        [TestCase("fork", null, KnowledgeQuery.MaxSearchHits + 1)]
        public void An_argument_the_search_cannot_use_is_refused(string? text, string? language, int limit)
        {
            Assert.That(() => this.fixture.Query.SearchExamples(text!, language, limit), Throws.InstanceOf<ArgumentException>());
        }

        [Test]
        public void The_models_are_read_once_until_the_index_is_written_again()
        {
            var documents = new Mock<IDocumentCache>();
            var cache = this.fixture.Documents;
            documents.Setup(mock => mock.ReadText(It.IsAny<FileInfo>())).Returns((FileInfo file) => cache.ReadText(file));
            var specifications = new SpecificationReader(cache);
            var query = new KnowledgeQuery(
                this.fixture.Layout,
                this.fixture.ApiLayout,
                cache,
                specifications,
                QueryFixture.SearchThrough(specifications),
                QueryFixture.ExamplesThrough(documents.Object),
                new MetamodelDiffer(),
                new CrossReferenceDiffer());

            query.SearchExamples("fork");
            query.SearchExamples("port", "sysml");
            documents.Verify(mock => mock.ReadText(It.IsAny<FileInfo>()), Times.Exactly(3));

            this.Install(("sysml/src/new.sysml", "freshword;"));

            Assert.That(query.SearchExamples("freshword").Value!.Hits.Single().Name, Is.EqualTo("new"));
        }

        [Test]
        public void A_page_that_is_missing_or_outside_the_folder_or_holds_no_model_fails_the_search()
        {
            var page = Path.Combine(this.fixture.Layout.Examples(QueryFixture.Tag).FullName, "kerml-src-examples-camera.md");

            File.WriteAllText(page, "# Camera\n\n```kerml\nnever closed\n");
            Assert.That(() => this.fixture.Query.SearchExamples("x"), Throws.TypeOf<KnowledgeLookupException>().With.Message.Contains("holds no model"));

            File.Delete(page);
            Assert.That(() => this.fixture.Query.SearchExamples("x"), Throws.TypeOf<KnowledgeLookupException>().With.Message.Contains("is missing"));

            this.WriteIndex(new Dictionary<string, ExampleIndexEntry> { ["out"] = new("out", "KerML", "kerml/src/out.kerml", "../index.md", []) });
            Assert.That(() => this.fixture.Query.SearchExamples("x"), Throws.TypeOf<KnowledgeLookupException>().With.Message.Contains("outside its folder"));
        }

        [Test]
        public void A_fence_inside_a_model_does_not_end_it()
        {
            this.Install(("sysml/src/a.sysml", "/*\n```\n*/\nneedle;"));

            Assert.That(this.fixture.Query.SearchExamples("needle").Value!.Hits.Single().Excerpt, Is.EqualTo("needle;"));
        }

        [Test]
        public void On_the_real_examples_the_model_about_a_subject_comes_first()
        {
            // The newest release generated in this checkout or installed on this machine; only read.
            var real = new[] { Repository.Layout?.Root, HyphaHome.Resolve() }
                .Where(home => home is not null)
                .Select(home => new DirectoryInfo(Path.Combine(home!.FullName, "knowledge")))
                .Where(knowledge => knowledge.Exists)
                .SelectMany(knowledge => knowledge.EnumerateDirectories())
                .Where(release => File.Exists(Path.Combine(release.FullName, "textual-notation", "examples", ExampleDocument.FileName)))
                .OrderByDescending(release => release.Name, StringComparer.Ordinal)
                .FirstOrDefault();

            if (real is null)
            {
                Assert.Ignore("no release in this checkout or on this machine has indexed its examples");
            }

            var layout = new KnowledgeLayout(real.Parent!.Parent!);
            var query = QueryFixture.NewQuery(layout, new ApiLayout(layout));

            ExampleSearchAnswer Search(string text, string? language = null) => query.SearchExamples(text, language, 1, real.Name).Value!;

            Assert.Multiple(() =>
            {
                Assert.That(Search("fork join").Hits[0].Name, Is.EqualTo("Fork Join Example"));
                Assert.That(Search("satisfy requirement", "sysml").Hits[0].Matched, Is.EqualTo(new[] { "satisfy", "requirement" }));
                Assert.That(Search("fork join").Total, Is.LessThan(50), "not every model");
            });
        }

        [Test]
        public void Every_collaborator_and_a_source_are_needed()
        {
            var parser = Mock.Of<ITextQueryParser>();
            var builder = Mock.Of<IExampleIndexBuilder>();
            var indexes = Mock.Of<ITextIndexCache>();
            var ranker = Mock.Of<ITextRanker>();
            var excerpter = Mock.Of<IExampleExcerpter>();
            var reader = Mock.Of<IExampleReader>();
            var texts = Mock.Of<ITextIndexBuilder>();

            Assert.Multiple(() =>
            {
                Assert.That(() => new ExampleSearch(null!, builder, indexes, ranker, excerpter), Throws.ArgumentNullException);
                Assert.That(() => new ExampleSearch(parser, null!, indexes, ranker, excerpter), Throws.ArgumentNullException);
                Assert.That(() => new ExampleSearch(parser, builder, null!, ranker, excerpter), Throws.ArgumentNullException);
                Assert.That(() => new ExampleSearch(parser, builder, indexes, null!, excerpter), Throws.ArgumentNullException);
                Assert.That(() => new ExampleSearch(parser, builder, indexes, ranker, null!), Throws.ArgumentNullException);
                Assert.That(() => new ExampleSearch(parser, builder, indexes, ranker, excerpter).Search("x", null!, null, 1), Throws.ArgumentNullException);
                Assert.That(() => new ExampleIndexBuilder(null!, texts), Throws.ArgumentNullException);
                Assert.That(() => new ExampleIndexBuilder(reader, null!), Throws.ArgumentNullException);
                Assert.That(() => new ExampleIndexBuilder(reader, texts).Build(null!), Throws.ArgumentNullException);
                Assert.That(() => new ExampleReader(null!), Throws.ArgumentNullException);
                Assert.That(() => new ExampleReader(this.fixture.Documents).Read(null!, "x"), Throws.ArgumentNullException);
            });
        }

        // Writes the pages and then the index with the renderer the generator uses, in its order.
        private void Install(params (string Source, string Text)[] models) => this.Install(QueryFixture.Tag, models);

        private void Install(string tag, params (string Source, string Text)[] models)
        {
            var folder = this.fixture.Layout.Examples(tag);
            folder.Create();
            var renderer = new NotationRenderer();
            var entries = new Dictionary<string, ExampleIndexEntry>(StringComparer.Ordinal);

            foreach (var (source, text) in models)
            {
                var file = renderer.ExampleFileName(source);
                var language = source.EndsWith(".kerml", StringComparison.Ordinal) ? "KerML" : "SysML";

                File.WriteAllText(
                    Path.Combine(folder.FullName, file),
                    renderer.RenderExample(source, text, [], language));
                entries[Path.GetFileNameWithoutExtension(file)] = new(Path.GetFileNameWithoutExtension(source), language, source, file, []);
            }

            this.WriteIndex(entries, tag);
        }

        private void WriteIndex(Dictionary<string, ExampleIndexEntry> entries, string tag = QueryFixture.Tag) =>
            File.WriteAllText(
                this.fixture.Layout.ExamplesIndex(tag).FullName,
                ExampleFile.Render(new ExampleDocument(ExampleDocument.CurrentSchemaVersion, tag, entries)));
    }
}
