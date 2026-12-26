// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Runtime.ExceptionServices;
    using System.Threading.Tasks;

    using Hypha.Knowledge.CrossReferences;

    /// <summary>Reads the pages of a specification, several at once, into an index of its text.</summary>
    public sealed class SpecificationIndexBuilder : ISpecificationIndexBuilder
    {
        /// <summary>
        /// How many clauses are read at once: enough to overlap the first-open scans of a fresh install,
        /// few enough not to swamp a small machine.
        /// </summary>
        private const int Readers = 8;

        /// <summary>
        /// How many times a word of the title counts, beside the heading in the clause's own text, so that
        /// the clause about something comes before those that only mention it.
        /// </summary>
        private const int TitleWeight = 3;

        /// <summary>Reads the clauses.</summary>
        private readonly ISpecificationReader reader;

        /// <summary>Cuts the clauses into words.</summary>
        private readonly ISpecificationTokenizer tokenizer;

        /// <summary>Initializes a new instance of the <see cref="SpecificationIndexBuilder"/> class.</summary>
        /// <param name="reader">Reads the clauses.</param>
        /// <param name="tokenizer">Cuts the clauses into words.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="reader"/> or <paramref name="tokenizer"/> is <c>null</c>.
        /// </exception>
        public SpecificationIndexBuilder(ISpecificationReader reader, ISpecificationTokenizer tokenizer)
        {
            ArgumentNullException.ThrowIfNull(reader);
            ArgumentNullException.ThrowIfNull(tokenizer);

            this.reader = reader;
            this.tokenizer = tokenizer;
        }

        /// <summary>Reads every clause of a specification.</summary>
        /// <param name="source">The specification.</param>
        /// <returns>The index of its text.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is <c>null</c>.</exception>
        /// <exception cref="Lookup.KnowledgeLookupException">
        /// A page is missing or outside its folder; the first one in the order of the specification's index.
        /// </exception>
        public SpecificationTextIndex Build(SpecificationSource source)
        {
            ArgumentNullException.ThrowIfNull(source);

            // Read in parallel: the first time a page is opened, the virus scanner of the machine may
            // check it, and the scans of some 1,500 freshly installed pages take tens of seconds one
            // after the other but under a second side by side. Each clause has its own slot, and the
            // first failure in clause order is the one thrown, so the index does not depend on timing.
            var numbers = source.Index.Entries.Keys.ToList();
            var read = new (SpecificationTextClause Clause, Dictionary<string, int> Terms)[numbers.Count];
            var failed = new ExceptionDispatchInfo?[numbers.Count];

            Parallel.For(0, numbers.Count, new ParallelOptions { MaxDegreeOfParallelism = Readers }, at =>
            {
                try
                {
                    read[at] = this.Read(source, numbers[at]);
                }
                catch (Exception exception)
                {
                    failed[at] = ExceptionDispatchInfo.Capture(exception);
                }
            });

            Array.Find(failed, failure => failure is not null)?.Throw();

            var postings = new Dictionary<string, List<SpecificationPosting>>(StringComparer.Ordinal);

            for (var at = 0; at < read.Length; at++)
            {
                foreach (var (term, count) in read[at].Terms)
                {
                    if (!postings.TryGetValue(term, out var holding))
                    {
                        postings[term] = holding = [];
                    }

                    holding.Add(new SpecificationPosting(at, count));
                }
            }

            return new SpecificationTextIndex(
                source.Release,
                source.Document,
                [.. read.Select(clause => clause.Clause)],
                postings.ToDictionary(
                    entry => entry.Key, IReadOnlyList<SpecificationPosting> (entry) => entry.Value.ToArray(), StringComparer.Ordinal));
        }

        /// <summary>Reads one clause and counts its terms.</summary>
        /// <param name="source">The specification.</param>
        /// <param name="number">The clause number, one of the specification's index.</param>
        /// <returns>The clause, and how many times it holds each term.</returns>
        /// <exception cref="Lookup.KnowledgeLookupException">The page is missing or outside its folder.</exception>
        private (SpecificationTextClause Clause, Dictionary<string, int> Terms) Read(SpecificationSource source, string number)
        {
            // Never null: the number is one of this index's own.
            var clause = this.reader.Read(
                source.Catalog,
                source.Index,
                source.Document,
                number,
                source.Release,
                $"release {source.Release}",
                source.Regenerate,
                file => new Grounding(Provenance.Normative, source.Release, file.FullName)).Value!;
            var text = this.tokenizer.Collapse(clause.Text);
            var terms = new Dictionary<string, int>(StringComparer.Ordinal);

            this.Count(text, 1, terms);
            this.Count(clause.Title, TitleWeight, terms);

            return (new SpecificationTextClause(number, clause.Title, text, terms.Values.Sum()), terms);
        }

        /// <summary>Adds the terms of a text to a count.</summary>
        /// <param name="text">The text.</param>
        /// <param name="weight">How many times each term counts.</param>
        /// <param name="terms">The count added to.</param>
        private void Count(string text, int weight, Dictionary<string, int> terms)
        {
            foreach (var term in this.tokenizer.Words(text).SelectMany(word => word.Terms))
            {
                terms[term] = terms.GetValueOrDefault(term) + weight;
            }
        }
    }
}
