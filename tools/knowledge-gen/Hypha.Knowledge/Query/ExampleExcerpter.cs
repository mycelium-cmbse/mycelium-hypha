// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;

    using Hypha.Knowledge.TextSearch;

    /// <summary>Takes whole lines from an example model, and never changes them.</summary>
    public sealed class ExampleExcerpter : IExampleExcerpter
    {
        /// <summary>The most lines an excerpt holds.</summary>
        private const int MostLines = 8;

        /// <summary>Cuts the model into words.</summary>
        private readonly ITextTokenizer tokenizer;

        /// <summary>Finds the phrases.</summary>
        private readonly IPhraseFinder finder;

        /// <summary>Initializes a new instance of the <see cref="ExampleExcerpter"/> class.</summary>
        /// <param name="tokenizer">Cuts the model into words.</param>
        /// <param name="finder">Finds the phrases.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="tokenizer"/> or <paramref name="finder"/> is <c>null</c>.
        /// </exception>
        public ExampleExcerpter(ITextTokenizer tokenizer, IPhraseFinder finder)
        {
            ArgumentNullException.ThrowIfNull(tokenizer);
            ArgumentNullException.ThrowIfNull(finder);

            this.tokenizer = tokenizer;
            this.finder = finder;
        }

        /// <summary>The lines of a model that show what was looked for.</summary>
        /// <param name="page">The model.</param>
        /// <param name="query">What was looked for.</param>
        /// <returns>
        /// The stretch of lines that holds the most of it, from the first line that holds some; the start of
        /// the model when only its path does.
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="page"/> or <paramref name="query"/> is <c>null</c>.
        /// </exception>
        public ExampleExcerpt Of(ExamplePage page, TextQuery query)
        {
            ArgumentNullException.ThrowIfNull(page);
            ArgumentNullException.ThrowIfNull(query);

            var start = this.Densest(page.Lines, query);
            var end = Math.Min(start + MostLines, page.Lines.Count);

            while (end > start + 1 && string.IsNullOrWhiteSpace(page.Lines[end - 1]))
            {
                end--;
            }

            return new ExampleExcerpt(page.FirstLine + start, string.Join('\n', page.Lines.Skip(start).Take(end - start)));
        }

        /// <summary>
        /// The line from which an excerpt holds the most different things looked for and, among those that
        /// hold as many, the most lines with one.
        /// </summary>
        /// <param name="lines">The lines of the model.</param>
        /// <param name="query">What was looked for.</param>
        /// <returns>The first such line, counted from 0; 0 when the model holds none of it.</returns>
        private int Densest(IReadOnlyList<string> lines, TextQuery query)
        {
            var found = this.Found(lines, query);
            var (best, most) = (0, (Things: 0, Lines: 0));

            foreach (var first in found.Select(part => part.Line).Distinct().Order())
            {
                var near = found.Where(part => part.Line >= first && part.Line < first + MostLines).ToList();

                // The name of a package often holds every word on one line; of two stretches that hold as
                // many, the one with more lines about them shows how it is written.
                var held = (
                    Things: near.Select(part => part.What).Distinct(StringComparer.Ordinal).Count(),
                    Lines: near.Select(part => part.Line).Distinct().Count());

                if (held.CompareTo(most) > 0)
                {
                    (best, most) = (first, held);
                }
            }

            return best;
        }

        /// <summary>Where a model holds what was looked for.</summary>
        /// <param name="lines">The lines of the model.</param>
        /// <param name="query">What was looked for.</param>
        /// <returns>Each term and phrase found, with the line it starts on, counted from 0.</returns>
        private HashSet<(int Line, string What)> Found(IReadOnlyList<string> lines, TextQuery query)
        {
            // The text as the search reads it, so that a phrase is found across a line break too, with where
            // each line starts in it.
            var text = new StringBuilder();
            var starts = new List<int>(lines.Count);

            foreach (var line in lines.Select(this.tokenizer.Collapse))
            {
                if (line.Length > 0 && text.Length > 0)
                {
                    text.Append(' ');
                }

                starts.Add(text.Length);
                text.Append(line);
            }

            var collapsed = text.ToString();

            // The last line that starts there: an empty line starts where the one after it does.
            int LineOf(int at)
            {
                var line = starts.BinarySearch(at);

                line = line < 0 ? ~line - 1 : line;

                while (line + 1 < starts.Count && starts[line + 1] <= at)
                {
                    line++;
                }

                return line;
            }

            var wanted = query.Words.SelectMany(word => word.Terms).ToHashSet(StringComparer.Ordinal);
            var found = new HashSet<(int Line, string What)>();

            foreach (var word in this.tokenizer.Words(collapsed))
            {
                foreach (var term in word.Terms.Where(wanted.Contains))
                {
                    found.Add((LineOf(word.Index), term));
                }
            }

            foreach (var phrase in query.Phrases)
            {
                foreach (var at in this.finder.Find(collapsed, phrase, PhraseMatch.WholeWords))
                {
                    // In quotes, so that a phrase of one word is not taken for a term.
                    found.Add((LineOf(at), $"\"{phrase}\""));
                }
            }

            return found;
        }
    }
}
