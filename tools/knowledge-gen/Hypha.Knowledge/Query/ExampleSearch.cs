// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System;
    using System.Linq;

    using Hypha.Knowledge.TextSearch;

    /// <summary>
    /// Searches the example models: reads what is asked for, ranks the models of the index held for the
    /// release, and takes the lines that show each hit.
    /// </summary>
    public sealed class ExampleSearch : IExampleSearch
    {
        /// <summary>Reads what is looked for.</summary>
        private readonly ITextQueryParser parser;

        /// <summary>Builds the index of a release's models.</summary>
        private readonly IExampleIndexBuilder builder;

        /// <summary>Holds the indexes.</summary>
        private readonly ITextIndexCache indexes;

        /// <summary>Finds the models and orders them.</summary>
        private readonly ITextRanker ranker;

        /// <summary>Takes the excerpts.</summary>
        private readonly IExampleExcerpter excerpter;

        /// <summary>Initializes a new instance of the <see cref="ExampleSearch"/> class.</summary>
        /// <param name="parser">Reads what is looked for.</param>
        /// <param name="builder">Builds the index of a release's models.</param>
        /// <param name="indexes">Holds the indexes.</param>
        /// <param name="ranker">Finds the models and orders them.</param>
        /// <param name="excerpter">Takes the excerpts.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="parser"/>, <paramref name="builder"/>, <paramref name="indexes"/>,
        /// <paramref name="ranker"/> or <paramref name="excerpter"/> is <c>null</c>.
        /// </exception>
        public ExampleSearch(
            ITextQueryParser parser,
            IExampleIndexBuilder builder,
            ITextIndexCache indexes,
            ITextRanker ranker,
            IExampleExcerpter excerpter)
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

        /// <summary>Searches the example models of a release for words and exact phrases.</summary>
        /// <param name="text">The words, and the exact phrases in double quotes, which match whole words only.</param>
        /// <param name="source">The examples.</param>
        /// <param name="language">Only models of this language, whatever its case, or <c>null</c> for every one.</param>
        /// <param name="limit">The most models returned.</param>
        /// <returns>The best models, how many were found, what none of them holds, and what was not searched on.</returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="text"/> is <c>null</c>, empty or white space, or holds nothing but double quotes.
        /// </exception>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is <c>null</c>.</exception>
        /// <exception cref="Lookup.KnowledgeLookupException">
        /// A page is missing, outside its folder, or holds no model.
        /// </exception>
        public ExampleSearchAnswer Search(string text, ExampleSource source, string? language, int limit)
        {
            ArgumentNullException.ThrowIfNull(source);

            var query = this.parser.Parse(text);
            var index = this.indexes.Get(source.Document, () => this.builder.Build(source));
            var searched = index.Languages
                .Where(models => language is null || string.Equals(models.Name, language, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var ranking = this.ranker.Rank(searched, query, PhraseMatch.WholeWords, inTitles: true);

            return new ExampleSearchAnswer(
                [.. ranking.Entries.Take(limit).Select(found =>
                {
                    var name = found.Entry.Key;
                    var example = source.Document.Examples[name];
                    var excerpt = this.excerpter.Of(index.Pages[name], query);

                    return new ExampleMatch(
                        new HyphaAddress(source.Release, HyphaAddress.Examples, name),
                        example.Name,
                        example.Language,
                        example.Source,
                        found.Matched,
                        excerpt.Line,
                        excerpt.Text);
                })],
                ranking.Entries.Count,
                ranking.Unmatched,
                query.Ignored);
        }
    }
}
