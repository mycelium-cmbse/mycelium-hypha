// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System.Linq;

    using Hypha.Knowledge.Query;
    using Hypha.Knowledge.TextSearch;

    [TestFixture]
    public class ExampleExcerpterTests
    {
        private readonly TextTokenizer tokenizer = new();

        [Test]
        public void An_excerpt_is_the_eight_lines_that_hold_the_most_different_things()
        {
            var lines = Filled(40);
            lines[3] = "\tfork;";
            lines[4] = "\tfork;";
            lines[20] = "\tfork a;  ";
            lines[25] = "\tjoin b;";

            var excerpt = this.Of("fork join", lines, firstLine: 15);

            Assert.Multiple(() =>
            {
                Assert.That(excerpt.Line, Is.EqualTo(35));
                Assert.That(excerpt.Text, Is.EqualTo(string.Join('\n', lines[20..28])), "copied as they are");
            });
        }

        [Test]
        public void Of_two_stretches_that_hold_as_much_the_one_with_more_lines_about_it_is_taken()
        {
            var lines = Filled(40);
            lines[0] = "package 'Fork Join Example' {";
            lines[20] = "fork;";
            lines[22] = "join;";

            Assert.That(this.Of("fork join", lines).Line, Is.EqualTo(21));
        }

        [Test]
        public void Of_two_equal_stretches_the_first_is_taken()
        {
            var lines = Filled(40);
            lines[5] = lines[30] = "fork;";

            Assert.That(this.Of("fork", lines).Line, Is.EqualTo(6));
        }

        [Test]
        public void What_stands_on_the_ninth_line_does_not_count()
        {
            var lines = Filled(40);
            lines[2] = lines[20] = "fork;";
            lines[10] = lines[27] = "join;";

            Assert.That(this.Of("fork join", lines).Line, Is.EqualTo(21));
        }

        [Test]
        public void Blank_lines_before_the_model_are_not_where_a_hit_starts()
        {
            Assert.That(this.Of("fork", ["", "", "fork;", "}"], firstLine: 15), Is.EqualTo(new ExampleExcerpt(17, "fork;\n}")));
        }

        [Test]
        public void An_excerpt_ends_with_the_model_and_not_with_blank_lines()
        {
            Assert.Multiple(() =>
            {
                Assert.That(this.Of("fork", ["a;", "fork;", "}"]).Text, Is.EqualTo("fork;\n}"));
                Assert.That(this.Of("fork", ["fork;", "", "  ", ""]).Text, Is.EqualTo("fork;"));
            });
        }

        [Test]
        public void A_model_that_holds_none_of_it_is_shown_from_its_start()
        {
            Assert.That(this.Of("control", ["package X {", "}"], firstLine: 15), Is.EqualTo(new ExampleExcerpt(15, "package X {\n}")));
        }

        [Test]
        public void A_phrase_is_found_across_a_line_break_as_whole_words()
        {
            Assert.Multiple(() =>
            {
                Assert.That(this.Of("\"part def\"", ["part definition;", "", "part", "", "\tdef V;"]).Line, Is.EqualTo(3));
                Assert.That(this.Of("\"if\"", ["specific;", "x;", "if a;"]).Line, Is.EqualTo(3));
            });
        }

        [Test]
        public void An_empty_model_gives_an_empty_excerpt()
        {
            Assert.That(this.Of("fork", [], firstLine: 5), Is.EqualTo(new ExampleExcerpt(5, string.Empty)));
        }

        [Test]
        public void Collaborators_a_page_and_a_query_are_needed()
        {
            var finder = new PhraseFinder();
            var excerpter = new ExampleExcerpter(this.tokenizer, finder);

            Assert.Multiple(() =>
            {
                Assert.That(() => new ExampleExcerpter(null!, finder), Throws.ArgumentNullException);
                Assert.That(() => new ExampleExcerpter(this.tokenizer, null!), Throws.ArgumentNullException);
                Assert.That(() => excerpter.Of(null!, new TextQuery([], [], [])), Throws.ArgumentNullException);
                Assert.That(() => excerpter.Of(new ExamplePage(1, []), null!), Throws.ArgumentNullException);
            });
        }

        private static string[] Filled(int count) => [.. Enumerable.Range(0, count).Select(at => $"line{at};")];

        private ExampleExcerpt Of(string text, string[] lines, int firstLine = 1) =>
            new ExampleExcerpter(this.tokenizer, new PhraseFinder()).Of(
                new ExamplePage(firstLine, lines), new TextQueryParser(this.tokenizer).Parse(text));
    }
}
