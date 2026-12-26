// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System.Linq;

    using Hypha.Knowledge.Query;
    using Hypha.Knowledge.TextSearch;

    [TestFixture]
    public class TextQueryParserTests
    {
        private readonly TextQueryParser parser = new(new TextTokenizer());

        [TestCase("feature chain", "feature|chain", "")]
        [TestCase("Features and feature", "Features", "", Description = "a word asked for twice is one")]
        [TestCase("\"is typed by\"", "", "is typed by")]
        [TestCase("connector \"is  typed\nby\" type", "connector|type", "is typed by")]
        [TestCase("\"one\" \"two\" \"ONE\"", "", "one|two")]
        [TestCase("\u201Cis typed by\u201D", "", "is typed by", Description = "curly quotes")]
        [TestCase("feature \"chain", "feature|chain", "", Description = "a quote never closed")]
        [TestCase("feature \"\"", "feature", "", Description = "nothing between the quotes")]
        [TestCase("is  a", "", "is a", Description = "only common words")]
        [TestCase("\"is a", "", "is a", Description = "a quote never closed before common words")]
        [TestCase("\"\" is a", "", "is a")]
        [TestCase("{ }", "", "{ }", Description = "no word at all")]
        [TestCase(":>>", ":>>", "", Description = "an operator is a word")]
        public void A_text_is_read_into_words_and_phrases(string text, string words, string phrases)
        {
            var query = this.parser.Parse(text);

            Assert.Multiple(() =>
            {
                Assert.That(string.Join('|', query.Words.Select(word => word.Text)), Is.EqualTo(words));
                Assert.That(string.Join('|', query.Phrases), Is.EqualTo(phrases));
            });
        }

        [TestCase("meaning of # and OF :>> #", "of|#|and")]
        [TestCase("\"is a\" feature", "", Description = "what a phrase holds is searched")]
        [TestCase("feature? chain, redefined.", "", Description = "punctuation of a word")]
        [TestCase("is a", "", Description = "a text of common words is one phrase")]
        public void What_is_left_out_is_named_once(string text, string ignored)
        {
            Assert.That(string.Join('|', this.parser.Parse(text).Ignored), Is.EqualTo(ignored));
        }

        [TestCase(null)]
        [TestCase("\"\"")]
        [TestCase(" \u201C \u201D \"")]
        [TestCase("")]
        [TestCase(" \t")]
        public void A_text_with_nothing_to_look_for_is_refused(string? text)
        {
            Assert.That(() => this.parser.Parse(text!), Throws.InstanceOf<System.ArgumentException>());
        }

        [Test]
        public void A_parser_needs_a_tokenizer()
        {
            Assert.That(() => new TextQueryParser(null!), Throws.ArgumentNullException);
        }
    }
}
