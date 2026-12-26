// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using Hypha.Knowledge.Query;
    using Hypha.Knowledge.TextSearch;

    [TestFixture]
    public class TextRankerTests
    {
        private readonly TextTokenizer tokenizer = new();

        private readonly TextRanker ranker = new(new PhraseFinder());

        [Test]
        public void A_clause_that_says_a_word_more_often_ranks_higher()
        {
            Assert.That(this.Rank("needle", this.Index("kerml", ("1", "needle straw straw"), ("2", "needle needle straw"))), Is.EqualTo(new[] { "kerml 2", "kerml 1" }));
        }

        [Test]
        public void Of_two_clauses_that_say_it_as_often_the_shorter_ranks_higher()
        {
            Assert.That(this.Rank("needle", this.Index("kerml", ("1", "needle straw straw straw"), ("2", "needle straw"))), Is.EqualTo(new[] { "kerml 2", "kerml 1" }));
        }

        [Test]
        public void A_rare_word_counts_for_more_than_a_common_one()
        {
            var index = this.Index("kerml", ("1", "feature one"), ("2", "feature two"), ("3", "feature three"), ("4", "chain four"));

            Assert.That(this.Rank("feature chain", index)[0], Is.EqualTo("kerml 4"));
        }

        [Test]
        public void How_rare_a_word_is_counts_over_all_the_specifications_searched()
        {
            // In kerml alone 'chain' is in every clause; over both, 'feature' is the common one.
            var kerml = this.Index("kerml", ("1", "chain one"));
            var sysml = this.Index("sysml2", ("1", "feature one"), ("2", "feature two"), ("3", "feature three"));

            Assert.That(this.Rank("feature chain", sysml, kerml)[0], Is.EqualTo("kerml 1"));
        }

        [Test]
        public void A_tie_is_in_the_order_of_the_indexes_then_of_their_entries()
        {
            var kerml = this.Index("kerml", ("9.2", "needle"), ("9.10", "needle"), ("10.1", "needle"));
            var sysml = this.Index("sysml2", ("1", "needle"));

            Assert.Multiple(() =>
            {
                Assert.That(this.Rank("needle", kerml, sysml), Is.EqualTo(new[] { "kerml 9.2", "kerml 9.10", "kerml 10.1", "sysml2 1" }));
                Assert.That(this.Rank("needle", sysml, kerml)[0], Is.EqualTo("sysml2 1"));
            });
        }

        [Test]
        public void Every_phrase_must_be_in_a_clause_and_words_only_add_to_its_rank()
        {
            var index = this.Index(
                "kerml",
                ("1", "is typed by a type"),
                ("2", "is typed by a connector"),
                ("3", "connector connector"),
                ("4", "IS TYPED BY a connector and is owned by it"));

            Assert.Multiple(() =>
            {
                Assert.That(this.Rank("\"is typed by\" connector", index), Is.EquivalentTo(new[] { "kerml 1", "kerml 2", "kerml 4" }));
                Assert.That(this.Rank("\"is typed by\" connector", index)[^1], Is.EqualTo("kerml 1"));
                Assert.That(this.Rank("\"is typed by\" \"is owned by\"", index), Is.EqualTo(new[] { "kerml 4" }));
            });
        }

        [Test]
        public void A_phrase_is_looked_for_as_whole_words_when_asked_to()
        {
            var index = this.Index("models", ("1", "force a :>> b"), ("2", "for a :> b"));
            var parser = new TextQueryParser(this.tokenizer);

            string[] Rank(string text, PhraseMatch phrases) =>
                [.. this.ranker.Rank([index], parser.Parse(text), phrases, inTitles: false).Entries.Select(found => found.Entry.Key).Order(StringComparer.Ordinal)];

            Assert.Multiple(() =>
            {
                Assert.That(Rank("\"for\"", PhraseMatch.Anywhere), Is.EqualTo(new[] { "1", "2" }));
                Assert.That(Rank("\"for\"", PhraseMatch.WholeWords), Is.EqualTo(new[] { "2" }));
                Assert.That(Rank("\":>\"", PhraseMatch.WholeWords), Is.EqualTo(new[] { "2" }));
            });
        }

        [Test]
        public void A_phrase_in_a_title_counts_only_when_titles_are_searched_and_then_as_three()
        {
            TextEntry Entry(string key, string title, string text) => new(key, title, text, 10);
            var index = new TextIndex(
                "2026-05",
                "models",
                [Entry("text", "x", "one two one two"), Entry("title", "one two", "x"), Entry("neither", "x", "x")],
                new Dictionary<string, IReadOnlyList<TextPosting>>());
            var query = new TextQueryParser(this.tokenizer).Parse("\"one two\"");

            string[] Rank(bool inTitles) =>
                [.. this.ranker.Rank([index], query, PhraseMatch.WholeWords, inTitles).Entries.Select(found => found.Entry.Key)];

            Assert.Multiple(() =>
            {
                Assert.That(Rank(inTitles: false), Is.EqualTo(new[] { "text" }));
                Assert.That(Rank(inTitles: true), Is.EqualTo(new[] { "title", "text" }));
            });
        }

        [Test]
        public void What_a_clause_holds_and_what_none_holds_are_named_as_asked_for()
        {
            var ranking = this.Ranking("Features wibble \"no such phrase\" \"a feature\"", this.Index("kerml", ("1", "a feature")));

            Assert.Multiple(() =>
            {
                Assert.That(ranking.Entries, Is.Empty, "one of the phrases is in no clause");
                Assert.That(ranking.Unmatched, Is.EqualTo(new[] { "no such phrase", "wibble" }));
                Assert.That(
                    this.Ranking("Features wibble", this.Index("kerml", ("1", "a feature"))).Entries.Single().Matched,
                    Is.EqualTo(new[] { "Features" }));
            });
        }

        [Test]
        public void A_camel_case_name_is_held_whole_or_in_all_its_parts()
        {
            var ranking = this.Ranking(
                "FeatureChain",
                this.Index("kerml", ("1", "FeatureChain"), ("2", "a chain of a feature"), ("3", "a feature")));

            Assert.That(
                ranking.Entries.Select(found => (found.Entry.Key, found.Matched.Count)),
                Is.EqualTo(new[] { ("1", 1), ("2", 1) }));
        }

        [Test]
        public void A_camel_case_name_held_only_in_part_finds_nothing_and_is_named_as_unmatched()
        {
            var index = this.Index("kerml", ("1", "a feature"), ("2", "a chain"));

            Assert.Multiple(() =>
            {
                Assert.That(this.Ranking("FeatureWibble", index).Entries, Is.Empty);
                Assert.That(this.Ranking("FeatureWibble", index).Unmatched, Is.EqualTo(new[] { "FeatureWibble" }));
                Assert.That(this.Rank("FeatureWibble chain", index), Is.EqualTo(new[] { "kerml 2" }));
            });
        }

        [Test]
        public void Without_any_clause_nothing_is_found()
        {
            Assert.Multiple(() =>
            {
                Assert.That(this.Rank("needle"), Is.Empty);
                Assert.That(this.Rank("needle", this.Index("kerml")), Is.Empty);
            });
        }

        [Test]
        public void Indexes_and_a_query_are_needed()
        {
            Assert.Multiple(() =>
            {
                Assert.That(() => new TextRanker(null!), Throws.ArgumentNullException);
                Assert.That(() => this.ranker.Rank(null!, new TextQuery([], [], []), PhraseMatch.Anywhere, inTitles: false), Throws.ArgumentNullException);
                Assert.That(() => this.ranker.Rank([], null!, PhraseMatch.Anywhere, inTitles: false), Throws.ArgumentNullException);
            });
        }

        private string[] Rank(string text, params TextIndex[] indexes) =>
            [.. this.Ranking(text, indexes).Entries.Select(found => $"{found.Index.Name} {found.Entry.Key}")];

        private TextRanking Ranking(string text, params TextIndex[] indexes) =>
            this.ranker.Rank(indexes, new TextQueryParser(this.tokenizer).Parse(text), PhraseMatch.Anywhere, inTitles: false);

        private TextIndex Index(string document, params (string Number, string Text)[] clauses)
        {
            var counted = clauses
                .Select(clause => this.tokenizer.Words(clause.Text).SelectMany(word => word.Terms).CountBy(term => term).ToList())
                .ToList();

            return new TextIndex(
                "2026-05",
                document,
                [.. clauses.Select((clause, at) => new TextEntry(clause.Number, "Title", clause.Text, counted[at].Sum(term => term.Value)))],
                counted
                    .SelectMany((terms, at) => terms.Select(term => (term.Key, Posting: new TextPosting(at, term.Value))))
                    .GroupBy(entry => entry.Key, entry => entry.Posting, StringComparer.Ordinal)
                    .ToDictionary(group => group.Key, IReadOnlyList<TextPosting> (group) => [.. group], StringComparer.Ordinal));
        }
    }
}
