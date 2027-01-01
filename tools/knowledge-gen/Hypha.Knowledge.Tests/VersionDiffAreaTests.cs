// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json.Nodes;

    using Hypha.Knowledge.Comparison;

    // Every kind of change in each area besides the metamodel and the cross-references of a release, which
    // DiffQueryTests and CrossReferenceDiffQueryTests cover.
    [TestFixture]
    public class VersionDiffAreaTests
    {
        private const string Newer = VersionDiffFixture.Newer;

        private const string LibraryFile = "ISQBase.sysml";

        private VersionDiffFixture fixture = null!;

        [SetUp]
        public void SetUp() => this.fixture = new VersionDiffFixture();

        [TearDown]
        public void TearDown() => this.fixture.Dispose();

        [Test]
        public void Productions_are_added_removed_and_changed_with_their_text()
        {
            VersionDiffFixture.Edit(this.fixture.Layout.GrammarIndex(Newer), document =>
            {
                var sysml = document["grammars"]!["sysml"]!.AsArray();
                sysml[0]!["text"] = "PartUsage =\n    'part' Name";
                sysml.RemoveAt(1);
                sysml.Add(Production("New", "New =\n    'new'"));
                document["grammars"]!["kerml"]![0]!["clause"] = "8.2.5";
            });

            Assert.Multiple(() =>
            {
                Assert.That(
                    this.fixture.Area(DiffAreas.Grammar).Changes,
                    Is.EqualTo(new[]
                    {
                        new VersionChange("Feature", "production", null, null, "changed", "clause", "8.2.4", "8.2.5", "kerml"),
                        new VersionChange("New", "production", null, null, "added", "text", null, "New =\n    'new'", "sysml"),
                        new VersionChange("PartUsage", "production", null, null, "changed", "text", "PartUsage =\n    'part' Usage", "PartUsage =\n    'part' Name", "sysml"),
                        new VersionChange("Usage", "production", null, null, "removed", "text", "Usage =\n    Name", null, "sysml"),
                    }));
                Assert.That(this.fixture.Area(DiffAreas.Grammar, "New").Changes, Has.Count.EqualTo(1));
                Assert.That(this.fixture.Area(DiffAreas.Grammar, "node").Changes, Is.Empty);
            });
        }

        [Test]
        public void A_graphical_production_declared_more_than_once_is_matched_on_its_text_first()
        {
            VersionDiffFixture.Edit(
                this.fixture.Layout.GrammarIndex(Newer),
                document => document["grammars"]!["graphical"]!.AsArray().Insert(0, Production("node", "node =|\n    c")));

            Assert.That(
                this.fixture.Area(DiffAreas.Grammar).Changes,
                Is.EqualTo(new[] { new VersionChange("node", "production", null, null, "added", "text", null, "node =|\n    c", "graphical") }));
        }

        [Test]
        public void A_graphical_production_declared_more_than_once_is_changed_once()
        {
            VersionDiffFixture.Edit(
                this.fixture.Layout.GrammarIndex(Newer), document => document["grammars"]!["graphical"]![1]!["text"] = "node =|\n    c");

            Assert.That(
                this.fixture.Area(DiffAreas.Grammar).Changes,
                Is.EqualTo(new[] { new VersionChange("node", "production", null, null, "changed", "text", "node =|\n    b", "node =|\n    c", "graphical") }));
        }

        [TestCase("A : B =\n    'x' C", "A: B = 'x'\n\n    C", "unchanged")]
        [TestCase("A =\n    ( B )?\n// See  note 1", "A = (B)?\n// See note 1", "unchanged")]
        [TestCase("A =\n    B C", "A =\n    BC", "changed")]
        [TestCase("A =\n    'x y'", "A =\n    'xy'", "changed")]
        [TestCase("A =\n    '\\' b'", "A =\n    '\\'  b'", "changed")]
        [TestCase("A =\n    \"x y\"", "A =\n    \"xy\"", "changed")]
        [TestCase("A =\n    b ?= 'x'", "A =\n    b ? = 'x'", "changed")]
        [TestCase("a =| b", "a = | b", "changed")]
        [TestCase("A =\n    B\n// See note 1", "A =\n    B\n// See note 2", "changed")]
        [TestCase("A =\n    B // note\n    C", "A =\n    B // note C", "changed")]
        public void Whitespace_in_a_production_does_not_count_and_a_note_does(string from, string to, string status)
        {
            VersionDiffFixture.Edit(this.fixture.Layout.GrammarIndex(QueryFixture.Tag), document => document["grammars"]!["sysml"]![0]!["text"] = from);
            VersionDiffFixture.Edit(this.fixture.Layout.GrammarIndex(Newer), document => document["grammars"]!["sysml"]![0]!["text"] = to);

            Assert.That(this.fixture.Area(DiffAreas.Grammar).Status, Is.EqualTo(status));
        }

        [Test]
        public void A_production_whose_clause_and_whitespace_differ_reports_the_clause_only()
        {
            VersionDiffFixture.Edit(this.fixture.Layout.GrammarIndex(Newer), document =>
            {
                var production = document["grammars"]!["kerml"]![0]!;
                production["clause"] = "8.2.5";
                production["text"] = (string)production["text"]! + "\n";
            });

            Assert.That(this.fixture.Area(DiffAreas.Grammar).Changes!.Select(change => change.Field), Is.EqualTo(new[] { "clause" }));
        }

        [Test]
        public void A_grammar_only_one_release_ships_is_added_production_by_production()
        {
            VersionDiffFixture.Edit(this.fixture.Layout.GrammarIndex(QueryFixture.Tag), document => document["grammars"]!.AsObject().Remove("sysml"));

            Assert.That(
                this.fixture.Area(DiffAreas.Grammar).Changes!.Select(change => $"{change.Scope} {change.Element} {change.Kind}"),
                Is.EqualTo(new[] { "sysml PartUsage added", "sysml Usage added" }));
        }

        [Test]
        public void A_keyword_that_becomes_reserved_is_changed()
        {
            VersionDiffFixture.Edit(this.fixture.Layout.Keywords(QueryFixture.Tag), document => document["grammars"]!["sysml"]!["entries"]!["new"]!["kind"] = "contextual");
            VersionDiffFixture.Edit(this.fixture.Layout.Keywords(Newer), document => document["grammars"]!["sysml"]!["entries"]!["new"]!["kind"] = "reserved");

            Assert.That(
                this.fixture.Area(DiffAreas.Keywords).Changes,
                Is.EqualTo(new[] { new VersionChange("new", "reserved", null, null, "changed", "kind", "contextual", "reserved", "sysml") }));
        }

        [Test]
        public void Library_declarations_are_added_removed_and_changed_from_the_index()
        {
            VersionDiffFixture.Edit(this.fixture.Layout.ModelLibraryIndex(Newer), document =>
            {
                var declarations = document["declarations"]!.AsObject();
                declarations["ISQBase::mass"]!["kind"] = "item";
                declarations["ISQBase::mass::unit"] = declarations["ISQBase::mass"]!.DeepClone();
                declarations.Remove("ScalarValues::Real");
            });

            Assert.Multiple(() =>
            {
                Assert.That(
                    this.fixture.Area(DiffAreas.Library).Changes,
                    Is.EqualTo(new[]
                    {
                        new VersionChange("ISQBase::mass", "item", null, null, "changed", "kind", "attribute", "item", LibraryFile),
                        new VersionChange("ISQBase::mass::unit", "item", null, null, "added", null, null, null, LibraryFile),
                        new VersionChange("ScalarValues.kerml", "file", null, null, "removed", null, null, null, "ScalarValues.kerml"),
                        new VersionChange("ScalarValues::Real", "datatype", null, null, "removed", null, null, null, "ScalarValues.kerml"),
                    }));
                Assert.That(this.fixture.Area(DiffAreas.Library, "ISQBase::mass").Changes, Has.Count.EqualTo(2));
                Assert.That(this.fixture.Area(DiffAreas.Library, "ScalarValues::Real").Changes, Has.Count.EqualTo(2));
            });
        }

        [Test]
        public void A_library_file_reports_the_lines_of_its_declarations_and_only_the_fact_for_its_documentation()
        {
            var both = this.fixture.CompareLibrary(
                "package ISQBase {\n    doc /* Base. */\n    attribute mass;\n    attribute old;\n}",
                "package ISQBase {\n    doc /* Basis. */\n    attribute mass :> scalar;\n    attribute extra;\n}");

            Assert.Multiple(() =>
            {
                Assert.That(
                    both.Changes,
                    Is.EqualTo(new[]
                    {
                        new VersionChange(
                            LibraryFile, "file", null, null, "changed", "text", "attribute mass;\nattribute old;", "attribute mass :> scalar;\nattribute extra;", LibraryFile),
                        new VersionChange(LibraryFile, "file", null, null, "documentation", null, null, null, LibraryFile),
                    }));
                Assert.That(both.Counts, Is.EqualTo(new Dictionary<string, int> { ["changed"] = 1, ["documentation"] = 1 }));
                Assert.That(this.fixture.Area(DiffAreas.Library, "ISQBase::mass").Changes, Is.EqualTo(both.Changes));
                Assert.That(this.fixture.Area(DiffAreas.Library, LibraryFile).Changes, Is.EqualTo(both.Changes));
                Assert.That(this.fixture.Area(DiffAreas.Library, "ScalarValues::Real").Status, Is.EqualTo(DiffArea.Unchanged));
                Assert.That(this.fixture.Finds(DiffAreas.Library, "NoSuchThing"), Is.False);
            });
        }

        // Documentation in each form it takes.
        [TestCase("part a; // old", "part a; // new")]
        [TestCase("part a;\n/* old */", "part a;\n/* new */")]
        [TestCase("part a;\n//* old\n text */", "part a;\n//* new\n text */")]
        [TestCase("part a { doc /* old */ }", "part a { doc /* new */ }")]
        [TestCase("part a { doc Info locale \"en\" /* old */ }", "part a { doc Note locale \"en\" /* old */ }")]
        [TestCase("comment C about a, 'b c'::d /* same */ part a;", "comment C about a /* same */ part a;")]
        [TestCase("part a;", "part a;\n// added")]
        [TestCase("part 'a;\n// old", "part 'a;\n// new")]
        [TestCase("part a { doc Info // n\n /* t */ }", "part a { doc Note // n\n /* t */ }")]
        [TestCase("/* one */ part a; part b;", "part a; /* one */ part b;")]
        public void A_change_to_documentation_alone_is_documentation(string from, string to) =>
            Assert.That(this.fixture.CompareLibrary(from, to).Changes!.Select(change => change.Kind), Is.EqualTo(new[] { "documentation" }));

        // What looks like documentation and is not: the changes are to the declarations.
        [TestCase("part 'a // old';", "part 'a // new';")]
        [TestCase("part 'a /* old */';", "part 'a /* new */';")]
        [TestCase("attribute s = \"http://old\";", "attribute s = \"http://new\";")]
        [TestCase("part 'it\\'s // old';", "part 'it\\'s // new';")]
        [TestCase("ref doc : Old; /* text */", "ref doc : New; /* text */")]
        [TestCase("part documentation;", "part commentary;")]
        [TestCase("part 'a b';", "part 'a  b';")]
        [TestCase("part ab;", "part a b;")]
        public void A_change_to_declarations_alone_is_changed(string from, string to) =>
            Assert.That(this.fixture.CompareLibrary(from, to).Changes!.Select(change => change.Kind), Is.EqualTo(new[] { "changed" }));

        [TestCase("part a {\n    part b;\n}", "part a {\n\tpart b;\n}")]
        [TestCase("part a { part b; }", "part a\n{\n    part b;\n\n}")]
        [TestCase("part a:>b;", "part a :> b ;")]
        [TestCase("part a { doc /* one two */ }", "part a {\n    doc\n    /* one\n       two */\n}")]
        [TestCase("part a;\npart b;", "part a;\r\npart b;\r\n")]
        public void A_difference_in_whitespace_alone_is_unchanged(string from, string to) =>
            Assert.That(this.fixture.CompareLibrary(from, to).Status, Is.EqualTo(DiffArea.Unchanged));

        [Test]
        public void Only_the_lines_that_differ_are_given_and_a_repeated_line_is_matched_in_order()
        {
            var change = this.fixture.CompareLibrary(
                "a;\nx;\nb;\nx;\nc;\nlast;",
                "a;\nx;\nc;\nx;\nlast;").Changes!.Single();

            Assert.Multiple(() =>
            {
                Assert.That(change.From, Is.EqualTo("b;\nx;"));
                Assert.That(change.To, Is.EqualTo("x;"));
            });
        }

        [Test]
        public void A_longer_declaration_before_unchanged_documentation_is_changed_only()
        {
            var change = this.fixture.CompareLibrary("part a; // n\npart c;", "part abc; // n\npart c;").Changes!.Single();

            Assert.That((change.Kind, change.From, change.To), Is.EqualTo(("changed", "part a;", "part abc;")));
        }

        [Test]
        public void An_unchanged_line_between_two_changes_is_left_out()
        {
            var change = this.fixture.CompareLibrary("a;\nb;\nc;\nd;", "a1;\nb;\nc;\nd1;").Changes!.Single();

            Assert.That((change.From, change.To), Is.EqualTo(("a;\nd;", "a1;\nd1;")));
        }

        [Test]
        public void A_declaration_that_moves_to_another_file_is_found_by_its_name_and_by_both_files()
        {
            VersionDiffFixture.Edit(
                this.fixture.Layout.ModelLibraryIndex(Newer), document => document["declarations"]!["ISQBase::mass"]!["source"] = "Moved.sysml");

            var moved = new VersionChange("ISQBase::mass", "attribute", null, null, "changed", "source", LibraryFile, "Moved.sysml", "Moved.sysml");
            var removed = new VersionChange(LibraryFile, "file", null, null, "removed", null, null, null, LibraryFile);
            var added = new VersionChange("Moved.sysml", "file", null, null, "added", null, null, null, "Moved.sysml");

            Assert.Multiple(() =>
            {
                Assert.That(this.fixture.Area(DiffAreas.Library).Changes, Is.EqualTo(new[] { removed, moved, added }));
                Assert.That(this.fixture.Area(DiffAreas.Library, "ISQBase::mass").Changes, Is.EqualTo(new[] { removed, moved, added }));
                Assert.That(this.fixture.Area(DiffAreas.Library, LibraryFile).Changes, Is.EqualTo(new[] { removed, moved }));
                Assert.That(this.fixture.Area(DiffAreas.Library, "Moved.sysml").Changes, Is.EqualTo(new[] { moved, added }));
            });
        }

        [Test]
        public void Lines_that_were_only_added_have_no_older_lines()
        {
            var change = this.fixture.CompareLibrary("a;\nb;", "a;\nnew;\nb;").Changes!.Single();

            Assert.That((change.From, change.To), Is.EqualTo(((string?)null, "new;")));
        }

        [Test]
        public void A_library_page_without_a_model_is_not_compared()
        {
            File.WriteAllText(Path.Combine(this.fixture.Layout.ModelLibraryPackages(Newer).FullName, "ISQBase.md"), "no model");

            Assert.Multiple(() =>
            {
                Assert.That(this.fixture.Area(DiffAreas.Library).Status, Is.EqualTo(DiffArea.NotCompared));
                Assert.That(this.fixture.Area(DiffAreas.Library).Reason, Does.Contain("ISQBase.md"));
            });
        }

        [Test]
        public void Examples_are_matched_on_their_upstream_path()
        {
            const string vehicle = "sysml/src/examples/Vehicle Example/Vehicle.sysml";

            this.fixture.WriteExample(Newer, "part   vehicle ;");
            var respaced = this.fixture.Area(DiffAreas.Examples);

            this.fixture.WriteExample(QueryFixture.Tag, "part vehicle;\nx;");
            this.fixture.WriteExample(Newer, "part vehicle; // x;");
            VersionDiffFixture.Edit(this.fixture.Layout.ExamplesIndex(QueryFixture.Tag), document => Example(document, "old", "old.sysml"));
            VersionDiffFixture.Edit(this.fixture.Layout.ExamplesIndex(Newer), document => Example(document, "new", "new.sysml"));

            Assert.Multiple(() =>
            {
                Assert.That(respaced.Status, Is.EqualTo(DiffArea.Unchanged));
                Assert.That(
                    this.fixture.Area(DiffAreas.Examples).Changes,
                    Is.EqualTo(new[]
                    {
                        new VersionChange("new.sysml", "example", null, null, "added", null, null, null),
                        new VersionChange("old.sysml", "example", null, null, "removed", null, null, null),
                        new VersionChange(vehicle, "example", null, null, "changed", "text", null, null),
                    }));
                Assert.That(this.fixture.Area(DiffAreas.Examples, "Vehicle").Changes!.Select(change => change.Element), Does.Contain(vehicle));
                Assert.That(this.fixture.Area(DiffAreas.Examples, "new").Changes, Has.Count.EqualTo(1));
                Assert.That(this.fixture.Area(DiffAreas.Examples, vehicle).Changes, Has.Count.EqualTo(1));
            });
        }

        [Test]
        public void An_example_that_differs_in_a_comment_only_is_changed()
        {
            this.fixture.WriteExample(QueryFixture.Tag, "part v; // a");
            this.fixture.WriteExample(Newer, "part v; // b");

            Assert.That(this.fixture.Area(DiffAreas.Examples).Changes!.Single().Kind, Is.EqualTo("changed"));
        }

        [Test]
        public void Clauses_are_matched_on_their_number_and_their_text_is_never_given()
        {
            this.WriteKerml(
                Newer,
                ("2", "Conformity", "02-another-name.md", "The text of clause 2 of KerML."),
                ("7.4.2", "Feature", "07.04.02-feature.md", "Rewritten."),
                ("7.4.3", "Multiplicity", "07.04.03-multiplicity.md", "New."));

            var area = this.fixture.Area(DiffAreas.Specification);

            Assert.Multiple(() =>
            {
                Assert.That(
                    area.Changes,
                    Is.EqualTo(new[]
                    {
                        new VersionChange("2", "clause", null, null, "changed", "title", "Conformance", "Conformity", "kerml"),
                        new VersionChange("7.4.2", "clause", null, null, "changed", "text", null, null, "kerml"),
                        new VersionChange("7.4.3", "clause", null, null, "added", "title", null, "Multiplicity", "kerml"),
                        new VersionChange("8.3.3.1.8", "clause", null, null, "removed", "title", "Feature", null, "kerml"),
                    }));
                Assert.That(area.Note, Does.Contain("extraction"));
                Assert.That(this.fixture.Area(DiffAreas.Specification, "7.4.2").Changes, Has.Count.EqualTo(1));
                Assert.That(this.fixture.Area(DiffAreas.Specification, "1").Status, Is.EqualTo(DiffArea.Unchanged));
            });
        }

        [Test]
        public void A_clause_under_another_number_is_renumbered_unless_it_cannot_be_told_from_another()
        {
            this.WriteKerml(QueryFixture.Tag, ("7.3.1", "A", "1.md", "Alpha."), ("7.3.2", "B", "2.md", "Beta."), ("7.3.3", "C", "3.md", "Same."), ("7.3.4", "C", "4.md", "Same."), ("9", "Z", "9.md", "Last."));
            this.WriteKerml(Newer, ("7.2.1", "A", "1.md", "Alpha."), ("7.2.2", "B", "2.md", "Changed."), ("7.2.3", "C", "3.md", "Same."), ("9", "Z", "9.md", "Last."));

            Assert.Multiple(() =>
            {
                Assert.That(
                    this.fixture.Area(DiffAreas.Specification).Changes!.Select(change => $"{change.Element} {change.Kind} {change.From}"),
                    Is.EqualTo(new[] { "7.2.1 renumbered 7.3.1", "7.2.2 changed ", "7.2.2 renumbered 7.3.2", "7.2.3 added ", "7.3.3 removed C", "7.3.4 removed C" }));
                Assert.That(this.fixture.Area(DiffAreas.Specification, "7.3.1").Changes!.Single().To, Is.EqualTo("7.2.1"));
                Assert.That(this.fixture.Area(DiffAreas.Specification, "7.2.1").Changes, Has.Count.EqualTo(1));
            });
        }

        [Test]
        public void Clauses_that_shift_onto_numbers_both_versions_use_are_renumbered()
        {
            this.WriteKerml(QueryFixture.Tag, ("7.1", "A", "1.md", "Alpha."), ("7.2", "B", "2.md", "Beta."), ("7.3", "C", "3.md", "Gamma."), ("7.4", "D", "4.md", "Delta."));
            this.WriteKerml(Newer, ("7.1", "B", "1.md", "Beta."), ("7.2", "C", "2.md", "Gamma, edited."), ("7.3", "D", "3.md", "Delta."));

            string[] Changes(string? element = null) =>
                [.. this.fixture.Area(DiffAreas.Specification, element).Changes!.Select(change => $"{change.Element} {change.Kind} {change.Field} {change.From}>{change.To}")];

            Assert.Multiple(() =>
            {
                Assert.That(
                    Changes(),
                    Is.EqualTo(new[]
                    {
                        "7.1 removed title A>",
                        "7.1 renumbered number 7.2>7.1",
                        "7.2 changed text >",
                        "7.2 renumbered number 7.3>7.2",
                        "7.3 renumbered number 7.4>7.3",
                    }));

                // By the older number: the clause that had it, where it went, and the one that has it now.
                Assert.That(Changes("7.2"), Is.EqualTo(new[] { "7.1 renumbered number 7.2>7.1", "7.2 changed text >", "7.2 renumbered number 7.3>7.2" }));
                Assert.That(Changes("7.4"), Is.EqualTo(new[] { "7.3 renumbered number 7.4>7.3" }));
            });
        }

        [Test]
        public void A_clause_added_between_others_renumbers_the_ones_after_it()
        {
            this.WriteKerml(QueryFixture.Tag, ("7.1", "A", "1.md", "Alpha."), ("7.2", "B", "2.md", "Beta."));
            this.WriteKerml(Newer, ("7.1", "New", "1.md", "New."), ("7.2", "A", "2.md", "Alpha."), ("7.3", "B", "3.md", "Beta."));

            Assert.That(
                this.fixture.Area(DiffAreas.Specification).Changes!.Select(change => $"{change.Element} {change.Kind} {change.From}"),
                Is.EqualTo(new[] { "7.1 added ", "7.2 renumbered 7.1", "7.3 renumbered 7.2" }));
        }

        [Test]
        public void A_title_that_occurs_more_than_once_does_not_match_clauses_with_another_text()
        {
            this.WriteKerml(QueryFixture.Tag, ("7.1", "Overview", "1.md", "Alpha."), ("8.1", "Overview", "2.md", "Beta."));
            this.WriteKerml(Newer, ("7.1", "Overview", "1.md", "Alpha."), ("9.1", "Overview", "2.md", "Gamma."));

            Assert.That(
                this.fixture.Area(DiffAreas.Specification).Changes!.Select(change => $"{change.Element} {change.Kind}"),
                Is.EqualTo(new[] { "8.1 removed", "9.1 added" }));
        }

        [Test]
        public void A_title_that_occurs_more_than_once_is_matched_where_its_subclauses_went()
        {
            this.WriteKerml(
                QueryFixture.Tag,
                ("7.1", "Mapping", "1.md", "Alpha."),
                ("7.2", "Not mapped", "2.md", "None."),
                ("7.3", "Mapping", "3.md", "Beta."),
                ("7.3.1", "Overview", "4.md", "Old."),
                ("7.3.1.1", "B", "5.md", "B."),
                ("7.3.2", "C", "6.md", "C."),
                ("8.1", "Overview", "7.md", "Other."));
            this.WriteKerml(
                Newer,
                ("7.1", "Mapping", "1.md", "Alpha."),
                ("7.2", "Mapping", "3.md", "Beta, edited."),
                ("7.2.1", "Overview", "4.md", "New."),
                ("7.2.1.1", "B", "5.md", "B."),
                ("7.2.2", "C", "6.md", "C."),
                ("8.1", "Overview", "7.md", "Other."));

            Assert.That(
                this.fixture.Area(DiffAreas.Specification).Changes!.Select(change => $"{change.Element} {change.Kind} {change.From}"),
                Is.EqualTo(new[]
                {
                    "7.2 changed ", "7.2 removed Not mapped", "7.2 renumbered 7.3", "7.2.1 changed ", "7.2.1 renumbered 7.3.1",
                    "7.2.1.1 renumbered 7.3.1.1", "7.2.2 renumbered 7.3.2",
                }));
        }

        [Test]
        public void A_clause_whose_subclauses_went_to_different_clauses_is_not_matched_on_them()
        {
            this.WriteKerml(
                QueryFixture.Tag, ("7.1", "Mapping", "1.md", "Alpha."), ("7.3", "Mapping", "3.md", "Beta."), ("7.3.1", "B", "4.md", "B."), ("7.3.2", "C", "5.md", "C."));
            this.WriteKerml(
                Newer, ("7.1", "Mapping", "1.md", "Alpha."), ("7.4", "Mapping", "3.md", "Gamma."), ("7.4.1", "B", "4.md", "B."), ("7.5", "Other", "6.md", "D."), ("7.5.1", "C", "5.md", "C."));

            Assert.That(
                this.fixture.Area(DiffAreas.Specification).Changes!.Select(change => $"{change.Element} {change.Kind}"),
                Is.EqualTo(new[] { "7.3 removed", "7.4 added", "7.4.1 renumbered", "7.5 added", "7.5.1 renumbered" }));
        }

        [Test]
        public void A_clause_is_found_whatever_the_case_of_its_number_and_a_new_title_alone_needs_no_note()
        {
            this.WriteKerml(QueryFixture.Tag, ("A.3", "A", "1.md", "Alpha."));
            this.WriteKerml(Newer, ("A.3", "B", "1.md", "Alpha."));

            Assert.Multiple(() =>
            {
                Assert.That(this.fixture.Area(DiffAreas.Specification, "a.3").Changes!.Single().Field, Is.EqualTo("title"));
                Assert.That(this.fixture.Area(DiffAreas.Specification).Note, Is.Null);
            });
        }

        [Test]
        public void The_line_breaks_of_a_clause_do_not_count()
        {
            this.WriteKerml(QueryFixture.Tag, ("7", "A", "7.md", "One two\nthree."));
            this.WriteKerml(Newer, ("7", "A", "7.md", "One\ntwo   three."));

            Assert.That(this.fixture.Area(DiffAreas.Specification).Status, Is.EqualTo(DiffArea.Unchanged));
        }

        [Test]
        public void The_transformation_is_compared_apart_from_the_language()
        {
            QueryFixture.WriteSpecification(
                this.fixture.Layout.SpecificationCatalog(Newer, "sysml2-transformation"), "SysMLTransformation", ("7.1", "Introduction", "10", true, "07.01-overview.md"));

            Assert.Multiple(() =>
            {
                Assert.That(
                    this.fixture.Transformation().Changes,
                    Is.EqualTo(new[] { new VersionChange("7.1", "clause", null, null, "changed", "title", "Overview", "Introduction", "sysml2-transformation") }));
                Assert.That(this.fixture.Area(DiffAreas.Specification).Status, Is.EqualTo(DiffArea.Unchanged));
            });
        }

        [Test]
        public void The_interfaces_and_data_types_of_the_pim_are_compared()
        {
            static JsonObject Interface(string visibility, params string[] realizedBy) => new()
            {
                ["name"] = "Data", ["xmiId"] = "i1", ["package"] = "API", ["qualifiedName"] = "API::Data", ["visibility"] = visibility, ["documentation"] = string.Empty,
                ["summary"] = string.Empty, ["realizedBy"] = new JsonArray([.. realizedBy.Select(name => (JsonNode)name)]), ["ownedOperations"] = new JsonArray(),
            };
            static JsonObject DataType(string name) => new()
            {
                ["name"] = name, ["xmiId"] = name, ["package"] = "API", ["qualifiedName"] = $"API::{name}", ["visibility"] = "public",
                ["documentation"] = string.Empty, ["summary"] = string.Empty,
            };

            VersionDiffFixture.Edit(this.fixture.ApiLayout.PimGraph(QueryFixture.ApiVersion), document =>
            {
                document["interfaces"] = new JsonArray(Interface("public", "Project"));
                document["dataTypes"] = new JsonArray(DataType("UUID"));
            });
            VersionDiffFixture.Edit(this.fixture.ApiLayout.PimGraph(VersionDiffFixture.NewerApi), document =>
            {
                document["interfaces"] = new JsonArray(Interface("private", "Project", "Element"));
                document["dataTypes"] = new JsonArray(DataType("IRI"));
            });

            Assert.Multiple(() =>
            {
                Assert.That(
                    this.fixture.ApiArea(DiffAreas.Pim).Changes,
                    Is.EqualTo(new[]
                    {
                        new VersionChange("Data", "interface", null, null, "changed", "realizedBy", "Project", "Element, Project"),
                        new VersionChange("Data", "interface", null, null, "changed", "visibility", "public", "private"),
                        new VersionChange("IRI", "dataType", null, null, "added", null, null, null),
                        new VersionChange("UUID", "dataType", null, null, "removed", null, null, null),
                    }));
                Assert.That(this.fixture.ApiArea(DiffAreas.Pim).Note, Does.Contain("KerML"));
                Assert.That(this.fixture.ApiArea(DiffAreas.Pim, "UUID").Changes, Has.Count.EqualTo(1));
            });
        }

        [Test]
        public void The_operations_of_a_pim_interface_and_a_changed_data_type_are_compared()
        {
            var operation = JsonNode.Parse(File.ReadAllText(this.fixture.Layout.MetamodelGraph(QueryFixture.Tag).FullName))!["classes"]!.AsArray()
                .First(node => node!["ownedOperations"]!.AsArray().Count > 0)!["ownedOperations"]![0]!;

            void Write(string version, string package, string documentation, params JsonNode[] operations) =>
                VersionDiffFixture.Edit(this.fixture.ApiLayout.PimGraph(version), document =>
                {
                    document["interfaces"] = new JsonArray(new JsonObject
                    {
                        ["name"] = "Data", ["xmiId"] = "i1", ["package"] = package, ["qualifiedName"] = $"{package}::Data", ["visibility"] = "public",
                        ["documentation"] = documentation, ["summary"] = string.Empty, ["realizedBy"] = new JsonArray(), ["ownedOperations"] = new JsonArray(operations),
                    });
                    document["dataTypes"] = new JsonArray(new JsonObject
                    {
                        ["name"] = "UUID", ["xmiId"] = "d1", ["package"] = "API", ["qualifiedName"] = "API::UUID", ["visibility"] = "public",
                        ["documentation"] = documentation, ["summary"] = string.Empty,
                    });
                });

            Write(QueryFixture.ApiVersion, "API", "Old.");
            Write(VersionDiffFixture.NewerApi, "Services", "New.", operation.DeepClone());

            Assert.That(
                this.fixture.ApiArea(DiffAreas.Pim).Changes,
                Is.EquivalentTo(new[]
                {
                    new VersionChange("Data", "interface", null, null, "changed", "package", "API", "Services"),
                    new VersionChange("Data", "interface", null, null, "documentation", null, null, null),
                    new VersionChange("Data", "interface", (string)operation["name"]!, "operation", "added", null, null, null),
                    new VersionChange("UUID", "dataType", null, null, "documentation", null, null, null),
                }));
        }

        [Test]
        public void An_operation_of_the_pim_is_found_by_its_type_and_name()
        {
            var service = JsonNode.Parse(File.ReadAllText(this.fixture.Layout.MetamodelGraph(QueryFixture.Tag).FullName))!["classes"]!.AsArray()
                .First(node => node!["ownedOperations"]!.AsArray().Count > 0)!;
            var parameter = new JsonObject
            {
                ["name"] = "commit", ["xmiId"] = "p1", ["type"] = "Commit", ["direction"] = "in", ["lower"] = 1, ["upper"] = 1,
            };

            JsonObject Operation(string id, string name, string? returnType)
            {
                var operation = service["ownedOperations"]![0]!.DeepClone().AsObject();
                operation["xmiId"] = id;
                operation["name"] = name;
                operation["returnType"] = returnType;
                operation["parameters"] = new JsonArray(parameter.DeepClone());
                return operation;
            }

            JsonObject Service(string name, params JsonNode[] operations)
            {
                var copy = service.DeepClone().AsObject();
                copy["name"] = name;
                copy["xmiId"] = name;
                copy["ownedOperations"] = new JsonArray(operations);
                return copy;
            }

            VersionDiffFixture.Edit(this.fixture.ApiLayout.PimGraph(QueryFixture.ApiVersion), document =>
            {
                document["classes"]!.AsArray().Add(Service("NavigationService", Operation("o1", "get", null), Operation("o2", "getAll", "A"), Operation("o3", "same", "A")));
                document["classes"]!.AsArray().Add(Service("OldService", Operation("o4", "run", "A")));
            });
            VersionDiffFixture.Edit(this.fixture.ApiLayout.PimGraph(VersionDiffFixture.NewerApi), document =>
            {
                var changed = Operation("o1", "get", "Element");
                changed["parameters"]![0]!["type"] = "UUID";
                document["classes"]!.AsArray().Add(Service("NavigationService", changed, Operation("o2", "list", "A"), Operation("o3", "same", "A")));
            });

            string[] Changes(string element) =>
                [.. this.fixture.ApiArea(DiffAreas.Pim, element).Changes!.Select(change => $"{change.Element} {change.Member} {change.Kind} {change.Field}")];

            Assert.Multiple(() =>
            {
                Assert.That(
                    Changes("NavigationService.get"),
                    Is.EqualTo(new[] { "NavigationService get changed returnType", "NavigationService get(commit) changed type" }));
                Assert.That(Changes("NavigationService.getAll"), Is.EqualTo(new[] { "NavigationService list renamed name" }));
                Assert.That(Changes("NavigationService.list"), Is.EqualTo(new[] { "NavigationService list renamed name" }));
                Assert.That(Changes("OldService.run"), Is.EqualTo(new[] { "OldService  removed " }));
                Assert.That(this.fixture.ApiArea(DiffAreas.Pim, "NavigationService.same").Status, Is.EqualTo(DiffArea.Unchanged));
                Assert.That(this.fixture.Api.Diff(QueryFixture.ApiVersion, VersionDiffFixture.NewerApi, DiffAreas.Pim, "NavigationService.none").Found, Is.False);
            });
        }

        [Test]
        public void Schemas_and_their_properties_and_variants_are_compared()
        {
            VersionDiffFixture.Edit(this.fixture.ApiLayout.OpenApiIndex(VersionDiffFixture.NewerApi), document =>
            {
                var schemas = document["schemas"]!.AsObject();
                var properties = schemas["Commit"]!["properties"]!.AsArray();
                properties[0]!["type"] = "string";
                properties[1]!["nullable"] = false;
                properties[1]!["required"] = false;
                properties[2]!["refersTo"] = null;
                properties.Add(new JsonObject { ["name"] = "created", ["type"] = "string", ["required"] = true, ["nullable"] = false, ["refersTo"] = null });
                schemas["DataVersion.payload"]!["variants"] = new JsonArray("Element");
                schemas["Tag"] = schemas["PartUsage"]!.DeepClone();
                schemas.Remove("PartUsage");
            });

            var area = this.fixture.ApiArea(DiffAreas.OpenApi);

            Assert.Multiple(() =>
            {
                Assert.That(
                    area.Changes!.Select(change => $"{change.Element} {change.ElementKind} {change.Member} {change.MemberKind} {change.Kind} {change.Field} {change.From}>{change.To}"),
                    Is.EqualTo(new[]
                    {
                        "Commit schema @id property changed type string (uuid)>string",
                        "Commit schema created property added  >",
                        "Commit schema description property changed nullable true>false",
                        "Commit schema description property changed required true>false",
                        "Commit schema previousCommit property changed refersTo Commit>",
                        "DataVersion.payload schema Relationship variant removed  >",
                        "PartUsage schema   removed  >",
                        "Tag schema   added  >",
                    }));
                Assert.That(area.Note, Does.Contain("2 schemas"));
                Assert.That(this.fixture.ApiArea(DiffAreas.OpenApi, "Tag").Changes, Has.Count.EqualTo(1));
            });
        }

        [Test]
        public void Endpoints_are_matched_on_method_and_path()
        {
            static JsonObject Endpoint(string method, string path, string operation) => new()
            {
                ["method"] = method, ["path"] = path, ["operationId"] = operation, ["summary"] = "Summary", ["tags"] = new JsonArray(),
                ["parameters"] = new JsonArray(Parameter("id", "path", "string"), Parameter("size", "query", "integer")), ["request"] = null,
                ["responses"] = new JsonArray(Response("200", "Commit"), Response("404", "Error")),
            };
            static JsonObject Parameter(string name, string place, string type) =>
                new() { ["name"] = name, ["in"] = place, ["required"] = true, ["type"] = type, ["description"] = "Text" };
            static JsonObject Response(string status, string body) => new() { ["status"] = status, ["description"] = "Text", ["body"] = body };

            VersionDiffFixture.Edit(this.fixture.ApiLayout.OpenApiIndex(QueryFixture.ApiVersion), document =>
                document["endpoints"] = new JsonArray(Endpoint("GET", "/commits", "getCommits"), Endpoint("DELETE", "/commits", "deleteCommit")));
            VersionDiffFixture.Edit(this.fixture.ApiLayout.OpenApiIndex(VersionDiffFixture.NewerApi), document =>
            {
                var changed = Endpoint("GET", "/commits", "getCommits");
                changed["request"] = "CommitRequest";
                changed["summary"] = "Rewritten";
                changed["parameters"] = new JsonArray(Parameter("id", "path", "integer"), Parameter("after", "query", "string"));
                changed["responses"] = new JsonArray(Response("200", "Commit[]"));
                document["endpoints"] = new JsonArray(changed, Endpoint("POST", "/commits", "postCommit"));
            });

            Assert.Multiple(() =>
            {
                Assert.That(
                    this.fixture.ApiArea(DiffAreas.OpenApi).Changes!.Select(change => $"{change.Element} {change.Member} {change.Kind} {change.Field} {change.From}>{change.To}"),
                    Is.EqualTo(new[]
                    {
                        "DELETE /commits  removed  >",
                        "GET /commits  changed request >CommitRequest",
                        "GET /commits  documentation  >",
                        "GET /commits after (query) added  >",
                        "GET /commits id (path) changed type string>integer",
                        "GET /commits size (query) removed  >",
                        "GET /commits 200 changed body Commit>Commit[]",
                        "GET /commits 404 removed  >",
                        "POST /commits  added  >",
                    }));
                Assert.That(this.fixture.ApiArea(DiffAreas.OpenApi, "/commits").Changes, Has.Count.EqualTo(9));
                Assert.That(this.fixture.ApiArea(DiffAreas.OpenApi, "postCommit").Changes, Has.Count.EqualTo(1));
                Assert.That(this.fixture.ApiArea(DiffAreas.OpenApi, "DELETE /commits").Changes, Has.Count.EqualTo(1));
            });
        }

        [Test]
        public void The_remaining_fields_of_endpoints_and_schemas_are_compared()
        {
            static JsonObject Endpoint(string operation, bool required, string text) => new()
            {
                ["method"] = "GET", ["path"] = "/commits", ["operationId"] = operation, ["summary"] = "Summary", ["tags"] = new JsonArray(),
                ["parameters"] = new JsonArray(new JsonObject { ["name"] = "id", ["in"] = "path", ["required"] = required, ["type"] = "string", ["description"] = text }),
                ["request"] = null,
                ["responses"] = new JsonArray(new JsonObject { ["status"] = "200", ["description"] = text, ["body"] = "Commit" }),
            };

            void Write(string version, JsonObject endpoint, string id, string kind, string role, params string[] variants) =>
                VersionDiffFixture.Edit(this.fixture.ApiLayout.OpenApiIndex(version), document =>
                {
                    document["endpoints"] = new JsonArray(endpoint);
                    document["schemas"]!["Commit"]!["id"] = id;
                    document["schemas"]!["Commit"]!["kind"] = kind;
                    document["schemas"]!["Commit"]!["role"] = role;
                    document["schemas"]!["DataVersion.payload"]!["variants"] = new JsonArray([.. variants.Select(name => (JsonNode)name)]);
                });

            Write(QueryFixture.ApiVersion, Endpoint("getCommits", true, "Old."), "id1", "kind1", "role1", "Element");
            Write(VersionDiffFixture.NewerApi, Endpoint("listCommits", false, "New."), "id2", "kind2", "role2", "Element", "Project");

            Assert.That(
                this.fixture.ApiArea(DiffAreas.OpenApi).Changes!.Select(change => $"{change.Element} {change.Member} {change.Kind} {change.Field} {change.From}>{change.To}"),
                Is.EqualTo(new[]
                {
                    "Commit  changed id id1>id2",
                    "Commit  changed kind kind1>kind2",
                    "Commit  changed role role1>role2",
                    "DataVersion.payload Project added  >",
                    "GET /commits  changed operationId getCommits>listCommits",
                    "GET /commits id (path) changed required true>false",
                    "GET /commits id (path) documentation  >",
                    "GET /commits 200 documentation  >",
                }));
        }

        [Test]
        public void The_remaining_links_of_api_types_and_operations_are_compared()
        {
            VersionDiffFixture.Edit(this.fixture.ApiLayout.CrossReferences(QueryFixture.ApiVersion), document => document["modelMapping"] = new JsonArray());
            VersionDiffFixture.Edit(this.fixture.ApiLayout.CrossReferences(VersionDiffFixture.NewerApi), document =>
            {
                var commit = document["types"]!["Commit"]!;
                commit["kind"] = "interface";
                commit["clauses"]![0]!["method"] = "mapping-table";
                commit["schema"]!["response"] = "CommitResponse";
                commit["schema"]!["responseMethod"] = "type-constant";
                commit["members"]![0]!["derived"] = true;
                commit["members"]![0]!["inheritedFrom"] = "Record";
                commit["members"]![0]!["response"] = false;
                commit["members"]![0]!["request"] = true;
                var operation = document["operations"]!["ProjectService.createProject"]!;
                operation["service"] = "Projects";
                operation["endpoints"]![0]!["method"] = "PUT";
                document["modelMapping"] = new JsonArray(new JsonObject { ["pim"] = "Commit", ["psm"] = "Commit", ["clause"] = "8.1.3" });
            });

            Assert.That(
                this.fixture.ApiArea(DiffAreas.CrossReferences).Changes!.Select(change =>
                    $"{change.Element} {change.ElementKind} {change.MemberKind} {change.Member} {change.Kind} {change.Field} {change.From}>{change.To}"),
                Is.EqualTo(new[]
                {
                    "Commit interface   changed kind class>interface",
                    "Commit interface clause 7.1.4 changed method clause-title>mapping-table",
                    "Commit interface member created changed derived false>true",
                    "Commit interface member created changed inheritedFrom >Record",
                    "Commit interface member created changed request false>true",
                    "Commit interface member created changed response true>false",
                    "Commit interface schema response changed method same-name>type-constant",
                    "Commit interface schema response changed name Commit>CommitResponse",
                    "Commit modelMapping schema Commit added  >",
                    "ProjectService.createProject operation   changed service ProjectService>Projects",
                    "ProjectService.createProject operation endpoint POST /projects removed  >",
                    "ProjectService.createProject operation endpoint PUT /projects added  >",
                }));
        }

        [Test]
        public void The_links_of_api_types_and_operations_are_compared()
        {
            VersionDiffFixture.Edit(this.fixture.ApiLayout.CrossReferences(QueryFixture.ApiVersion), document =>
                document["modelMapping"] = new JsonArray(new JsonObject { ["pim"] = "Commit", ["psm"] = "Commit", ["clause"] = "8.1.2" }));
            VersionDiffFixture.Edit(this.fixture.ApiLayout.CrossReferences(VersionDiffFixture.NewerApi), document =>
            {
                var commit = document["types"]!["Commit"]!;
                commit["clauses"]![0]!["clause"] = "7.1.5";
                commit["schema"]!["request"] = "CommitRequest";
                commit["members"]![0]!["multiplicity"] = "0..1";
                commit["psmOnly"] = new JsonArray("extra");
                document["types"]!["Tag"] = commit.DeepClone();
                var operation = document["operations"]!["ProjectService.createProject"]!;
                operation["mappingClause"] = "8.2";
                operation["endpoints"]![0]!["operationId"] = "createProject";
                document["modelMapping"] = new JsonArray(new JsonObject { ["pim"] = "Commit", ["psm"] = "Commit", ["clause"] = "8.1.3" });
            });

            Assert.Multiple(() =>
            {
                Assert.That(
                    this.fixture.ApiArea(DiffAreas.CrossReferences).Changes!.Select(change =>
                        $"{change.Element} {change.ElementKind} {change.MemberKind} {change.Member} {change.Kind} {change.Field} {change.From}>{change.To}"),
                    Is.EqualTo(new[]
                    {
                        "Commit class clause 7.1.4 removed  >",
                        "Commit class clause 7.1.5 added  >",
                        "Commit class member created changed multiplicity 1>0..1",
                        "Commit class psmOnly extra added  >",
                        "Commit class schema request changed name >CommitRequest",
                        "Commit modelMapping schema Commit changed clause 8.1.2>8.1.3",
                        "ProjectService.createProject operation   changed mappingClause 8.1>8.2",
                        "ProjectService.createProject operation endpoint POST /projects changed operationId postProject>createProject",
                        "Tag class   added  >",
                    }));
                Assert.That(this.fixture.ApiArea(DiffAreas.CrossReferences, "Tag").Changes, Has.Count.EqualTo(1));
            });
        }

        [Test]
        public void Api_cross_references_made_from_other_inputs_are_not_compared()
        {
            VersionDiffFixture.Edit(
                this.fixture.ApiLayout.CrossReferences(VersionDiffFixture.NewerApi), document => document["sources"]!["specification"] = false);

            Assert.Multiple(() =>
            {
                Assert.That(this.fixture.ApiArea(DiffAreas.CrossReferences).Status, Is.EqualTo(DiffArea.NotCompared));
                Assert.That(this.fixture.ApiArea(DiffAreas.CrossReferences).Reason, Does.Contain("different inputs").And.Contain("hypha api generate"));
                Assert.That(this.fixture.ApiArea(DiffAreas.Pim).Status, Is.EqualTo(DiffArea.Unchanged));
            });
        }

        [Test]
        public void The_api_specification_is_compared_and_a_missing_one_says_how_to_generate_it()
        {
            QueryFixture.WriteSpecification(
                this.fixture.ApiLayout.SpecificationCatalog(VersionDiffFixture.NewerApi), "API", ("7.1.4", "Commits", "30", true, "07.01.04-commit.md"));
            var changed = this.fixture.ApiArea(DiffAreas.Specification).Changes!;
            File.Delete(this.fixture.ApiLayout.SpecificationCatalog(VersionDiffFixture.NewerApi).FullName);

            Assert.Multiple(() =>
            {
                Assert.That(changed.Select(change => $"{change.Scope} {change.Element} {change.Field}"), Does.Contain("api 7.1.4 title"));
                Assert.That(this.fixture.ApiArea(DiffAreas.Specification).Reason, Does.Contain($"hypha api generate spec --tag {VersionDiffFixture.NewerApi}"));
            });
        }

        private static JsonObject Production(string name, string text) =>
            new() { ["name"] = name, ["clause"] = "8.2.2", ["produces"] = null, ["text"] = text };

        // An entry whose page is the one the fixture has: the index is what the test is about.
        private static void Example(JsonNode document, string page, string source)
        {
            var examples = document["examples"]!.AsObject();
            var entry = examples.First().Value!.DeepClone();
            entry["source"] = source;
            examples[page] = entry;
        }

        private void WriteKerml(string tag, params (string Clause, string Title, string File, string Text)[] clauses)
        {
            var index = this.fixture.Layout.SpecificationCatalog(tag, "kerml");

            QueryFixture.WriteSpecification(index, "KerML", [.. clauses.Select(clause => (clause.Clause, clause.Title, "1", true, clause.File))]);

            foreach (var clause in clauses)
            {
                File.WriteAllText(Path.Combine(index.DirectoryName!, clause.File), $"---\nclause: \"{clause.Clause}\"\n---\n\n# {clause.Clause} {clause.Title}\n\n{clause.Text}\n");
            }
        }
    }
}
