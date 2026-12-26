// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Takes the text around the first phrase looked for or, without one, the stretch of text that holds the
    /// most of the words.
    /// </summary>
    public sealed class SpecificationExcerpter : ISpecificationExcerpter
    {
        /// <summary>How many characters stand on either side of a phrase.</summary>
        private const int Reach = 120;

        /// <summary>How many characters an excerpt around words holds.</summary>
        private const int Length = 2 * Reach;

        /// <summary>How many characters stand before the first of the words.</summary>
        private const int Before = 40;

        /// <summary>Cuts the text into words.</summary>
        private readonly ISpecificationTokenizer tokenizer;

        /// <summary>Initializes a new instance of the <see cref="SpecificationExcerpter"/> class.</summary>
        /// <param name="tokenizer">Cuts the text into words.</param>
        /// <exception cref="ArgumentNullException"><paramref name="tokenizer"/> is <c>null</c>.</exception>
        public SpecificationExcerpter(ISpecificationTokenizer tokenizer)
        {
            ArgumentNullException.ThrowIfNull(tokenizer);

            this.tokenizer = tokenizer;
        }

        /// <summary>The part of a text that shows what was looked for.</summary>
        /// <param name="text">The clause's text, its white space collapsed.</param>
        /// <param name="query">What was looked for.</param>
        /// <returns>The excerpt, in whole words, with <c>...</c> where the text goes on.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="text"/> or <paramref name="query"/> is <c>null</c>.
        /// </exception>
        public string Of(string text, SpecificationSearchQuery query)
        {
            ArgumentNullException.ThrowIfNull(text);
            ArgumentNullException.ThrowIfNull(query);

            if (query.Phrases.Count > 0
                && text.IndexOf(query.Phrases[0], StringComparison.OrdinalIgnoreCase) is >= 0 and var at)
            {
                return Cut(text, at - Reach, at + query.Phrases[0].Length + Reach);
            }

            var start = this.Densest(text, query.Words);

            return Cut(text, start, start + Length);
        }

        /// <summary>The text between two places, widened to whole words.</summary>
        /// <param name="text">The text.</param>
        /// <param name="from">Where to start; before the text means at its start.</param>
        /// <param name="to">Where to end; past the text means at its end.</param>
        /// <returns>The text, with <c>...</c> on each side that leaves some out.</returns>
        private static string Cut(string text, int from, int to)
        {
            var start = from <= 0 ? 0 : text.LastIndexOf(' ', from) + 1;
            var space = to >= text.Length ? -1 : text.IndexOf(' ', to);
            var end = space < 0 ? text.Length : space;

            return (start > 0 ? "..." : string.Empty) + text[start..end] + (end < text.Length ? "..." : string.Empty);
        }

        /// <summary>Where the stretch of text starts that holds the most different words looked for.</summary>
        /// <param name="text">The text.</param>
        /// <param name="words">The words looked for.</param>
        /// <returns>The start of the first such stretch; the start of the text when it holds none.</returns>
        private int Densest(string text, IReadOnlyList<SpecificationWord> words)
        {
            var wanted = words.SelectMany(word => word.Terms).ToHashSet(StringComparer.Ordinal);
            var found = this.tokenizer.Words(text).Where(word => word.Terms.Any(wanted.Contains)).ToList();
            var (best, most) = (0, 0);

            for (var first = 0; first < found.Count && most < wanted.Count; first++)
            {
                var start = Math.Max(0, found[first].Index - Before);
                var held = found
                    .Skip(first)
                    .TakeWhile(word => word.Index < start + Length)
                    .SelectMany(word => word.Terms)
                    .Where(wanted.Contains)
                    .Distinct(StringComparer.Ordinal)
                    .Count();

                if (held > most)
                {
                    (best, most) = (start, held);
                }
            }

            return best;
        }
    }
}
