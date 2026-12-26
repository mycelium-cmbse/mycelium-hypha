// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System.Linq;

    using Hypha.Knowledge.Query;
    using Hypha.Knowledge.TextSearch;

    [TestFixture]
    public class TextTokenizerTests
    {
        private readonly TextTokenizer tokenizer = new();

        [TestCase("The Feature, and a TYPE!", "feature type", Description = "case, punctuation and common words")]
        [TestCase("usages properties classes boxes analyses matches", "usage property class box analysis match")]
        [TestCase("class status analysis bus", "class status analysis bus", Description = "a singular that ends in s")]
        [TestCase("alias aliases indices matrices vertices", "alias alias index matrix vertex", Description = "irregular plurals")]
        [TestCase("axis axes status statuses parenthesis parentheses", "axis axis status status parenthesis parenthesis")]
        [TestCase("IRI IRIs ID IDs", "iri iri id id", Description = "an abbreviation in the plural")]
        [TestCase("part-whole part_whole", "part whole part whole")]
        [TestCase("clause 8.3.6.3, or 7.4.", "clause 8.3.6.3 7.4")]
        [TestCase("caf\u00E9", "caf\u00E9", Description = "letters outside ASCII")]
        [TestCase("{ } ; , . : # * + - / = < > ( ) [ ]", "", Description = "punctuation")]
        [TestCase(":>> :> ::> => := -> .. .? == === != !== <= >= ?? @@ ~ @ ::", ":>> :> ::> => := -> .. .? == === != !== <= >= ?? @@ ~ @ ::")]
        [TestCase("engine:>>power; ~Port @Safety [0..*]", "engine :>> power ~ port @ safety 0 ..", Description = "operators against what they apply to")]
        [TestCase("the ':>>', (:>). '::'", ":>> :> ::", Description = "operators in quotes and before punctuation")]
        [TestCase("ISQ::mass Parts::*", "isq mass part", Description = "a qualified name")]
        [TestCase("more... ===== --> **bold**", "more bold", Description = "an ellipsis, rules and Markdown")]
        public void A_text_gives_its_terms(string text, string expected)
        {
            Assert.That(this.Terms(text), Is.EqualTo(expected));
        }

        [TestCase("FeatureChainExpression", "featurechainexpression feature chain expression")]
        [TestCase("ownedSubsettings", "ownedsubsetting owned subsetting")]
        [TestCase("ISQBase", "isqbase isq base", Description = "an abbreviation is one part")]
        [TestCase("isComposite", "iscomposite composite", Description = "a common word is no part")]
        [TestCase("Feature", "feature")]
        [TestCase("KerML SysML", "kerml sysml", Description = "the languages share no part")]
        [TestCase("PDF", "pdf")]
        public void A_camel_case_name_gives_its_parts_after_the_whole(string text, string expected)
        {
            Assert.That(this.Terms(text), Is.EqualTo(expected));
        }

        [Test]
        public void A_word_says_where_and_how_it_is_written()
        {
            var word = this.tokenizer.Words("The PartUsages").Single();

            Assert.Multiple(() =>
            {
                Assert.That(word.Text, Is.EqualTo("PartUsages"));
                Assert.That(word.Index, Is.EqualTo(4));
                Assert.That(word.Terms, Is.EqualTo(new[] { "partusage", "part", "usage" }));
            });
        }

        [Test]
        public void White_space_collapses_to_single_spaces()
        {
            Assert.That(this.tokenizer.Collapse("  is \t typed\r\n by "), Is.EqualTo("is typed by"));
        }

        [Test]
        public void A_text_is_needed()
        {
            Assert.Multiple(() =>
            {
                Assert.That(() => this.tokenizer.Words(null!), Throws.ArgumentNullException);
                Assert.That(() => this.tokenizer.Collapse(null!), Throws.ArgumentNullException);
            });
        }

        private string Terms(string text) => string.Join(' ', this.tokenizer.Words(text).SelectMany(word => word.Terms));
    }
}
