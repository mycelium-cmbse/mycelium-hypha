// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.TextSearch
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Ranks texts by BM25: a text ranks higher the more of the words it holds, the rarer they are, the
    /// more often it holds them and the shorter it is. A phrase counts as one more word.
    /// </summary>
    public sealed class TextRanker : ITextRanker
    {
        /// <summary>How soon saying a word again stops counting; the usual value.</summary>
        private const double Saturation = 1.2;

        /// <summary>How much the length of a text matters, from 0 to 1; the usual value.</summary>
        private const double LengthWeight = 0.75;

        /// <summary>Finds the phrases.</summary>
        private readonly IPhraseFinder finder;

        /// <summary>Initializes a new instance of the <see cref="TextRanker"/> class.</summary>
        /// <param name="finder">Finds the phrases.</param>
        /// <exception cref="ArgumentNullException"><paramref name="finder"/> is <c>null</c>.</exception>
        public TextRanker(IPhraseFinder finder)
        {
            ArgumentNullException.ThrowIfNull(finder);

            this.finder = finder;
        }

        /// <summary>Ranks the texts of one or more indexes together.</summary>
        /// <param name="indexes">The indexes searched, in the order that settles a tie.</param>
        /// <param name="query">What to look for.</param>
        /// <param name="phrases">Whether a phrase may be part of a longer word.</param>
        /// <param name="inTitles">
        /// Whether a phrase is looked for in the titles too, where it counts as much more as a word does; not
        /// for texts that repeat their title.
        /// </param>
        /// <returns>
        /// Every text that holds all the phrases and, when there are none, at least one of the words, a
        /// camelCase name whole or in all its parts; texts that rank the same are in the order of the
        /// indexes, then of their entries.
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="indexes"/> or <paramref name="query"/> is <c>null</c>.
        /// </exception>
        public TextRanking Rank(IReadOnlyList<TextIndex> indexes, TextQuery query, PhraseMatch phrases, bool inTitles)
        {
            ArgumentNullException.ThrowIfNull(indexes);
            ArgumentNullException.ThrowIfNull(query);

            // The texts of every index in one row, so a word is as rare as it is in all of them.
            var entries = indexes.SelectMany(index => index.Entries.Select(entry => (Index: index, Entry: entry))).ToArray();
            var average = entries.Length == 0 ? 1 : Math.Max(1, entries.Average(entry => entry.Entry.Length));
            var scores = new double[entries.Length];

            void Score(IReadOnlyList<TextPosting> holding)
            {
                var rarity = Math.Log(1 + ((entries.Length - holding.Count + 0.5) / (holding.Count + 0.5)));

                foreach (var (entry, count) in holding)
                {
                    var length = 1 - LengthWeight + (LengthWeight * entries[entry].Entry.Length / average);

                    scores[entry] += rarity * count * (Saturation + 1) / (count + (Saturation * length));
                }
            }

            var exact = query.Phrases
                .Select(phrase => (Text: phrase, Holding: this.Containing(phrase, [.. entries.Select(entry => entry.Entry)], phrases, inTitles)))
                .ToList();
            var terms = query.Words
                .SelectMany(word => word.Terms)
                .Distinct(StringComparer.Ordinal)
                .ToDictionary(term => term, term => Holding(term, indexes), StringComparer.Ordinal);

            exact.ForEach(phrase => Score(phrase.Holding));

            // In the order asked, not the dictionary's: a sum of doubles depends on its order.
            foreach (var term in query.Words.SelectMany(word => word.Terms).Distinct(StringComparer.Ordinal))
            {
                Score(terms[term]);
            }

            var exactIn = exact
                .Select(phrase => (phrase.Text, Entries: phrase.Holding.Select(posting => posting.Entry).ToHashSet()))
                .ToList();
            var asked = exactIn.Concat(query.Words.Select(word => (word.Text, Entries: HoldingWord(word, terms)))).ToList();

            return new TextRanking(
                [.. Enumerable.Range(0, entries.Length)
                    .Where(entry => exactIn.TrueForAll(phrase => phrase.Entries.Contains(entry))
                        && asked.Exists(part => part.Entries.Contains(entry)))
                    .OrderByDescending(entry => scores[entry])
                    .ThenBy(entry => entry)
                    .Select(entry => new RankedEntry(
                        entries[entry].Index,
                        entries[entry].Entry,
                        [.. asked.Where(part => part.Entries.Contains(entry)).Select(part => part.Text)]))],
                [.. asked.Where(part => part.Entries.Count == 0).Select(part => part.Text)]);
        }

        /// <summary>The texts that hold a term, across the indexes.</summary>
        /// <param name="term">The term.</param>
        /// <param name="indexes">The indexes.</param>
        /// <returns>The texts, by their place in the indexes one after the other.</returns>
        private static List<TextPosting> Holding(string term, IReadOnlyList<TextIndex> indexes)
        {
            var holding = new List<TextPosting>();
            var before = 0;

            foreach (var index in indexes)
            {
                if (index.Postings.TryGetValue(term, out var postings))
                {
                    holding.AddRange(postings.Select(posting => posting with { Entry = posting.Entry + before }));
                }

                before += index.Entries.Count;
            }

            return holding;
        }

        /// <summary>The texts that hold a word: the whole of it, or every part of a camelCase name.</summary>
        /// <param name="word">The word.</param>
        /// <param name="terms">The texts that hold each term.</param>
        /// <returns>The texts.</returns>
        private static HashSet<int> HoldingWord(TextWord word, Dictionary<string, List<TextPosting>> terms)
        {
            HashSet<int> Entries(string term) => [.. terms[term].Select(posting => posting.Entry)];

            var holding = Entries(word.Terms[0]);

            if (word.Terms.Count > 1)
            {
                holding.UnionWith(word.Terms.Skip(1).Select(Entries).Aggregate((all, part) =>
                {
                    all.IntersectWith(part);

                    return all;
                }));
            }

            return holding;
        }

        /// <summary>The texts that contain a phrase.</summary>
        /// <param name="phrase">The phrase.</param>
        /// <param name="texts">The texts.</param>
        /// <param name="match">Whether the phrase may be part of a longer word.</param>
        /// <param name="inTitles">Whether it is looked for in the titles too.</param>
        /// <returns>The texts, and how often each contains it, its title counted by its weight.</returns>
        private List<TextPosting> Containing(string phrase, IReadOnlyList<TextEntry> texts, PhraseMatch match, bool inTitles)
        {
            var holding = new List<TextPosting>();

            for (var entry = 0; entry < texts.Count; entry++)
            {
                var count = this.finder.Find(texts[entry].Text, phrase, match).Count;

                if (inTitles)
                {
                    count += TextIndexBuilder.TitleWeight * this.finder.Find(texts[entry].Title, phrase, match).Count;
                }

                if (count > 0)
                {
                    holding.Add(new TextPosting(entry, count));
                }
            }

            return holding;
        }
    }
}
