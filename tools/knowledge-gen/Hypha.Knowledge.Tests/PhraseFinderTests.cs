// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using Hypha.Knowledge.TextSearch;

    [TestFixture]
    public class PhraseFinderTests
    {
        private readonly PhraseFinder finder = new();

        [TestCase("Typed by", "untyped by, typed BY", new[] { 2, 12 }, Description = "inside a word, ignoring case")]
        [TestCase(":>", "a :>> b :> c", new[] { 2, 8 }, Description = "inside an operator")]
        [TestCase("aa", "aaaa", new[] { 0, 2 }, Description = "none overlaps another")]
        [TestCase("x", "abc", new int[0])]
        public void Anywhere_a_phrase_may_be_part_of_a_longer_word(string phrase, string text, int[] expected)
        {
            Assert.That(this.finder.Find(text, phrase, PhraseMatch.Anywhere), Is.EqualTo(expected));
        }

        [TestCase("for", "force before for", new[] { 13 }, Description = "not inside a word")]
        [TestCase("for", "for x; For", new[] { 0, 7 }, Description = "at the start and at the end")]
        [TestCase("for", "for_each for1 for", new[] { 14 }, Description = "an underscore and a digit are part of a word")]
        [TestCase(":>", "a :>> b :> c", new[] { 8 }, Description = "not inside an operator")]
        [TestCase(":>>", "engine:>>power", new[] { 6 }, Description = "an operator against the names around it")]
        [TestCase("part def", "part definition; part def V", new[] { 17 })]
        [TestCase("a a", "ba a a", new[] { 3 }, Description = "one that starts inside a word does not hide the next")]
        [TestCase("~P", "port p:~P;", new[] { 7 }, Description = "two operators without a space between them")]
        [TestCase(":", "p:~P a::b", new[] { 1 })]
        [TestCase("::*", "import A::**; import B::*;", new[] { 22 }, Description = "not inside the operator **")]
        [TestCase("*", "Part[1..*]", new[] { 8 })]
        [TestCase("=", "a == b != c = d", new[] { 12 })]
        [TestCase("x;", "x;y", new[] { 0 }, Description = "punctuation ends by itself")]
        public void As_whole_words_a_phrase_ends_where_words_and_operators_do(string phrase, string text, int[] expected)
        {
            Assert.That(this.finder.Find(text, phrase, PhraseMatch.WholeWords), Is.EqualTo(expected));
        }

        [Test]
        public void A_text_and_a_phrase_are_needed()
        {
            Assert.Multiple(() =>
            {
                Assert.That(() => this.finder.Find(null!, "x", PhraseMatch.Anywhere), Throws.ArgumentNullException);
                Assert.That(() => this.finder.Find("x", string.Empty, PhraseMatch.Anywhere), Throws.ArgumentException);
            });
        }
    }
}
