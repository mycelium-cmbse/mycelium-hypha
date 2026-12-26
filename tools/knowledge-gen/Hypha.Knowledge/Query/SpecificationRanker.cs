// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using Hypha.Knowledge.Grammar;

    /// <summary>
    /// Ranks clauses by BM25: a clause ranks higher the more of the words it holds, the rarer they are, the
    /// more often it holds them and the shorter it is. A phrase counts as one more word.
    /// </summary>
    public sealed class SpecificationRanker : ISpecificationRanker
    {
        /// <summary>How soon saying a word again stops counting; the usual value.</summary>
        private const double Saturation = 1.2;

        /// <summary>How much the length of a clause matters, from 0 to 1; the usual value.</summary>
        private const double LengthWeight = 0.75;

        /// <summary>Ranks the clauses of one or more specifications together.</summary>
        /// <param name="indexes">The specifications searched, in the order that settles a tie.</param>
        /// <param name="query">What to look for.</param>
        /// <returns>
        /// Every clause that contains all the phrases and, when there are none, at least one of the words,
        /// a camelCase name whole or in all its parts; clauses that rank the same are in the order of their specification, then of their number.
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="indexes"/> or <paramref name="query"/> is <c>null</c>.
        /// </exception>
        public SpecificationRanking Rank(IReadOnlyList<SpecificationTextIndex> indexes, SpecificationSearchQuery query)
        {
            ArgumentNullException.ThrowIfNull(indexes);
            ArgumentNullException.ThrowIfNull(query);

            // The clauses of every specification in one row, so a word is as rare as it is in all of them.
            var clauses = indexes
                .SelectMany((index, order) => index.Clauses.Select(clause => (Index: index, Order: order, Clause: clause)))
                .ToArray();
            var average = clauses.Length == 0 ? 1 : Math.Max(1, clauses.Average(entry => entry.Clause.Length));
            var scores = new double[clauses.Length];

            void Score(IReadOnlyList<SpecificationPosting> holding)
            {
                var rarity = Math.Log(1 + ((clauses.Length - holding.Count + 0.5) / (holding.Count + 0.5)));

                foreach (var (clause, count) in holding)
                {
                    var length = 1 - LengthWeight + (LengthWeight * clauses[clause].Clause.Length / average);

                    scores[clause] += rarity * count * (Saturation + 1) / (count + (Saturation * length));
                }
            }

            var phrases = query.Phrases
                .Select(phrase => (Text: phrase, Holding: Containing(phrase, [.. clauses.Select(entry => entry.Clause.Text)])))
                .ToList();
            var terms = query.Words
                .SelectMany(word => word.Terms)
                .Distinct(StringComparer.Ordinal)
                .ToDictionary(term => term, term => Holding(term, indexes), StringComparer.Ordinal);

            phrases.ForEach(phrase => Score(phrase.Holding));

            // In the order asked, not the dictionary's: a sum of doubles depends on its order.
            foreach (var term in query.Words.SelectMany(word => word.Terms).Distinct(StringComparer.Ordinal))
            {
                Score(terms[term]);
            }

            var phrasesIn = phrases
                .Select(phrase => (phrase.Text, Clauses: phrase.Holding.Select(posting => posting.Clause).ToHashSet()))
                .ToList();
            var asked = phrasesIn.Concat(query.Words.Select(word => (word.Text, Clauses: HoldingWord(word, terms)))).ToList();

            return new SpecificationRanking(
                [.. Enumerable.Range(0, clauses.Length)
                    .Where(clause => phrasesIn.TrueForAll(phrase => phrase.Clauses.Contains(clause))
                        && asked.Exists(part => part.Clauses.Contains(clause)))
                    .OrderByDescending(clause => scores[clause])
                    .ThenBy(clause => clauses[clause].Order)
                    .ThenBy(clause => clauses[clause].Clause.Number, ClauseNumberComparer.Instance)
                    .Select(clause => new SpecificationRankedClause(
                        clauses[clause].Index,
                        clauses[clause].Clause,
                        [.. asked.Where(part => part.Clauses.Contains(clause)).Select(part => part.Text)]))],
                [.. asked.Where(part => part.Clauses.Count == 0).Select(part => part.Text)]);
        }

        /// <summary>The clauses that hold a term, across the specifications.</summary>
        /// <param name="term">The term.</param>
        /// <param name="indexes">The specifications.</param>
        /// <returns>The clauses, by their place in the specifications one after the other.</returns>
        private static List<SpecificationPosting> Holding(string term, IReadOnlyList<SpecificationTextIndex> indexes)
        {
            var holding = new List<SpecificationPosting>();
            var before = 0;

            foreach (var index in indexes)
            {
                if (index.Postings.TryGetValue(term, out var postings))
                {
                    holding.AddRange(postings.Select(posting => posting with { Clause = posting.Clause + before }));
                }

                before += index.Clauses.Count;
            }

            return holding;
        }

        /// <summary>The clauses that hold a word: the whole of it, or every part of a camelCase name.</summary>
        /// <param name="word">The word.</param>
        /// <param name="terms">The clauses that hold each term.</param>
        /// <returns>The clauses.</returns>
        private static HashSet<int> HoldingWord(SpecificationWord word, Dictionary<string, List<SpecificationPosting>> terms)
        {
            HashSet<int> Clauses(string term) => [.. terms[term].Select(posting => posting.Clause)];

            var holding = Clauses(word.Terms[0]);

            if (word.Terms.Count > 1)
            {
                holding.UnionWith(word.Terms.Skip(1).Select(Clauses).Aggregate((all, part) =>
                {
                    all.IntersectWith(part);

                    return all;
                }));
            }

            return holding;
        }

        /// <summary>The clauses whose text contains a phrase, ignoring case.</summary>
        /// <param name="phrase">The phrase.</param>
        /// <param name="texts">The texts of the clauses.</param>
        /// <returns>The clauses, and how often each contains it.</returns>
        private static List<SpecificationPosting> Containing(string phrase, IReadOnlyList<string> texts)
        {
            var holding = new List<SpecificationPosting>();

            for (var clause = 0; clause < texts.Count; clause++)
            {
                var text = texts[clause];
                var count = 0;

                for (var at = text.IndexOf(phrase, StringComparison.OrdinalIgnoreCase);
                     at >= 0;
                     at = text.IndexOf(phrase, at + phrase.Length, StringComparison.OrdinalIgnoreCase))
                {
                    count++;
                }

                if (count > 0)
                {
                    holding.Add(new SpecificationPosting(clause, count));
                }
            }

            return holding;
        }
    }
}
