// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using Hypha.Knowledge.TextSearch;

    /// <summary>
    /// Searches the text of specifications through an index held in memory, built the first time a
    /// specification is searched.
    /// </summary>
    public sealed class SpecificationSearch : ISpecificationSearch
    {
        /// <summary>Reads what is looked for.</summary>
        private readonly ITextQueryParser parser;

        /// <summary>Builds the text index of a specification.</summary>
        private readonly ISpecificationIndexBuilder builder;

        /// <summary>Holds the text indexes.</summary>
        private readonly ITextIndexCache indexes;

        /// <summary>Finds the clauses and orders them.</summary>
        private readonly ITextRanker ranker;

        /// <summary>Takes the excerpts.</summary>
        private readonly ISpecificationExcerpter excerpter;

        /// <summary>Initializes a new instance of the <see cref="SpecificationSearch"/> class.</summary>
        /// <param name="parser">Reads what is looked for.</param>
        /// <param name="builder">Builds the text index of a specification.</param>
        /// <param name="indexes">Holds the text indexes.</param>
        /// <param name="ranker">Finds the clauses and orders them.</param>
        /// <param name="excerpter">Takes the excerpts.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="parser"/>, <paramref name="builder"/>, <paramref name="indexes"/>,
        /// <paramref name="ranker"/> or <paramref name="excerpter"/> is <c>null</c>.
        /// </exception>
        public SpecificationSearch(
            ITextQueryParser parser,
            ISpecificationIndexBuilder builder,
            ITextIndexCache indexes,
            ITextRanker ranker,
            ISpecificationExcerpter excerpter)
        {
            ArgumentNullException.ThrowIfNull(parser);
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentNullException.ThrowIfNull(indexes);
            ArgumentNullException.ThrowIfNull(ranker);
            ArgumentNullException.ThrowIfNull(excerpter);

            this.parser = parser;
            this.builder = builder;
            this.indexes = indexes;
            this.ranker = ranker;
            this.excerpter = excerpter;
        }

        /// <summary>Searches specifications for words and exact phrases.</summary>
        /// <param name="text">The words, and the exact phrases in double quotes.</param>
        /// <param name="sources">The specifications, in the order that settles a tie.</param>
        /// <param name="limit">The most clauses returned.</param>
        /// <returns>The best clauses, how many were found, what none of them holds, and what was not searched on.</returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="text"/> is <c>null</c>, empty or white space, or holds nothing but double quotes.
        /// </exception>
        /// <exception cref="ArgumentNullException"><paramref name="sources"/> is <c>null</c>.</exception>
        /// <exception cref="Lookup.KnowledgeLookupException">A page is missing or outside its folder.</exception>
        public SpecificationSearchAnswer Search(string text, IReadOnlyList<SpecificationSource> sources, int limit)
        {
            ArgumentNullException.ThrowIfNull(sources);

            var query = this.parser.Parse(text);
            var ranking = this.ranker.Rank(
                [.. sources.Select(source => this.indexes.Get(source.Index, () => this.builder.Build(source)))],
                query,
                PhraseMatch.Anywhere, inTitles: false);

            return new SpecificationSearchAnswer(
                [.. ranking.Entries.Take(limit).Select(found => new SpecificationMatch(
                    new HyphaAddress(found.Index.Release, found.Index.Name, found.Entry.Key),
                    found.Entry.Title,
                    found.Matched,
                    this.excerpter.Of(found.Entry.Text, query)))],
                ranking.Entries.Count,
                ranking.Unmatched,
                query.Ignored);
        }
    }
}
