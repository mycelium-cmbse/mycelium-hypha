// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.TextSearch
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Runtime.ExceptionServices;
    using System.Threading.Tasks;

    /// <summary>Reads texts side by side, and counts the words of a title for more than those of its text.</summary>
    public sealed class TextIndexBuilder : ITextIndexBuilder
    {
        /// <summary>
        /// How many texts are read at once: enough to overlap the first-open scans of a fresh install, few
        /// enough not to swamp a small machine.
        /// </summary>
        private const int Readers = 8;

        /// <summary>
        /// How many times a word of the title counts, so that the text about something comes before those
        /// that only mention it.
        /// </summary>
        internal const int TitleWeight = 3;

        /// <summary>Cuts the texts into words.</summary>
        private readonly ITextTokenizer tokenizer;

        /// <summary>Initializes a new instance of the <see cref="TextIndexBuilder"/> class.</summary>
        /// <param name="tokenizer">Cuts the texts into words.</param>
        /// <exception cref="ArgumentNullException"><paramref name="tokenizer"/> is <c>null</c>.</exception>
        public TextIndexBuilder(ITextTokenizer tokenizer)
        {
            ArgumentNullException.ThrowIfNull(tokenizer);

            this.tokenizer = tokenizer;
        }

        /// <summary>Reads every text and counts its terms.</summary>
        /// <param name="release">The release the texts belong to.</param>
        /// <param name="name">What the texts are together, such as the specification <c>kerml</c>.</param>
        /// <param name="keys">What names each text, in the order that settles a tie.</param>
        /// <param name="read">Reads the text of a key; called from several threads at once, once for each key.</param>
        /// <returns>The index.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="release"/>, <paramref name="name"/>, <paramref name="keys"/> or
        /// <paramref name="read"/> is <c>null</c>. What <paramref name="read"/> throws is thrown on: the
        /// first failure in the order of <paramref name="keys"/>.
        /// </exception>
        public TextIndex Build(string release, string name, IReadOnlyList<string> keys, Func<string, TitledText> read)
        {
            ArgumentNullException.ThrowIfNull(release);
            ArgumentNullException.ThrowIfNull(name);
            ArgumentNullException.ThrowIfNull(keys);
            ArgumentNullException.ThrowIfNull(read);

            // Read in parallel: the first time a page is opened, the virus scanner of the machine may
            // check it, and the scans of some 1,500 freshly installed pages take tens of seconds one
            // after the other but under a second side by side. Each text has its own slot, and the first
            // failure in the order of the keys is the one thrown, so the index does not depend on timing.
            var entries = new (TextEntry Entry, Dictionary<string, int> Terms)[keys.Count];
            var failed = new ExceptionDispatchInfo?[keys.Count];

            Parallel.For(0, keys.Count, new ParallelOptions { MaxDegreeOfParallelism = Readers }, at =>
            {
                try
                {
                    entries[at] = this.Count(keys[at], read(keys[at]));
                }
                catch (Exception exception)
                {
                    failed[at] = ExceptionDispatchInfo.Capture(exception);
                }
            });

            Array.Find(failed, failure => failure is not null)?.Throw();

            var postings = new Dictionary<string, List<TextPosting>>(StringComparer.Ordinal);

            for (var at = 0; at < entries.Length; at++)
            {
                foreach (var (term, count) in entries[at].Terms)
                {
                    if (!postings.TryGetValue(term, out var holding))
                    {
                        postings[term] = holding = [];
                    }

                    holding.Add(new TextPosting(at, count));
                }
            }

            return new TextIndex(
                release,
                name,
                [.. entries.Select(entry => entry.Entry)],
                postings.ToDictionary(
                    entry => entry.Key, IReadOnlyList<TextPosting> (entry) => entry.Value.ToArray(), StringComparer.Ordinal));
        }

        /// <summary>Counts the terms of one text and its title.</summary>
        /// <param name="key">What names the text.</param>
        /// <param name="read">The text and its title.</param>
        /// <returns>The entry, and how many times it holds each term.</returns>
        private (TextEntry Entry, Dictionary<string, int> Terms) Count(string key, TitledText read)
        {
            var text = this.tokenizer.Collapse(read.Text);
            var terms = new Dictionary<string, int>(StringComparer.Ordinal);

            this.Add(text, 1, terms);
            this.Add(read.Title, TitleWeight, terms);

            return (new TextEntry(key, read.Title, text, terms.Values.Sum()), terms);
        }

        /// <summary>Adds the terms of a text to a count.</summary>
        /// <param name="text">The text.</param>
        /// <param name="weight">How many times each term counts.</param>
        /// <param name="terms">The count added to.</param>
        private void Add(string text, int weight, Dictionary<string, int> terms)
        {
            foreach (var term in this.tokenizer.Words(text).SelectMany(word => word.Terms))
            {
                terms[term] = terms.GetValueOrDefault(term) + weight;
            }
        }
    }
}
