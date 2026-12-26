// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System;
    using System.Collections.Concurrent;
    using System.IO;
    using System.Linq;

    using Hypha.Knowledge.TextSearch;

    /// <summary>
    /// Reads the example models into one index per language. The upstream path titles a model, since its
    /// folders, such as <c>17. Control</c>, say what the model shows.
    /// </summary>
    public sealed class ExampleIndexBuilder : IExampleIndexBuilder
    {
        /// <summary>How many folders every upstream path starts with, such as <c>sysml/src</c>.</summary>
        private const int CommonFolders = 2;

        /// <summary>Reads the models.</summary>
        private readonly IExampleReader reader;

        /// <summary>Puts the models into an index.</summary>
        private readonly ITextIndexBuilder builder;

        /// <summary>Initializes a new instance of the <see cref="ExampleIndexBuilder"/> class.</summary>
        /// <param name="reader">Reads the models.</param>
        /// <param name="builder">Puts the models into an index.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="reader"/> or <paramref name="builder"/> is <c>null</c>.
        /// </exception>
        public ExampleIndexBuilder(IExampleReader reader, ITextIndexBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(reader);
            ArgumentNullException.ThrowIfNull(builder);

            this.reader = reader;
            this.builder = builder;
        }

        /// <summary>Reads every example model.</summary>
        /// <param name="source">The examples.</param>
        /// <returns>The index of the models.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is <c>null</c>.</exception>
        /// <exception cref="Lookup.KnowledgeLookupException">
        /// A page is missing, outside its folder, or holds no model; the first one in the order of the
        /// languages, then of the page names.
        /// </exception>
        public ExampleIndex Build(ExampleSource source)
        {
            ArgumentNullException.ThrowIfNull(source);

            var pages = new ConcurrentDictionary<string, ExamplePage>(StringComparer.Ordinal);

            return new ExampleIndex(
                [.. source.Document.Examples
                    .GroupBy(example => example.Value.Language, example => example.Key, StringComparer.Ordinal)
                    .OrderBy(language => language.Key, StringComparer.Ordinal)
                    .Select(language => this.builder.Build(
                        source.Release,
                        language.Key,
                        [.. language.Order(StringComparer.Ordinal)],
                        name =>
                        {
                            var page = pages[name] = this.reader.Read(source, name);

                            return new TitledText(TitleOf(source.Document.Examples[name].Source), string.Join('\n', page.Lines));
                        }))],
                pages);
        }

        /// <summary>What a model's upstream path says about it.</summary>
        /// <param name="path">The path, <c>/</c>-separated, such as <c>sysml/src/training/17. Control/Fork Join Example.sysml</c>.</param>
        /// <returns>The path without the folders all of them share and without the extension.</returns>
        private static string TitleOf(string path) =>
            Path.ChangeExtension(string.Join('/', path.Split('/').Skip(CommonFolders)), null);
    }
}
