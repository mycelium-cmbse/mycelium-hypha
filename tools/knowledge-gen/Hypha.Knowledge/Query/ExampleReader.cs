// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System;

    using Hypha.Knowledge.Lookup;

    /// <summary>Reads the example models from the code block of their generated pages.</summary>
    public sealed class ExampleReader : IExampleReader
    {
        /// <summary>What opens and closes the code block.</summary>
        private const string Fence = "```";

        /// <summary>Reads the pages.</summary>
        private readonly IDocumentCache documents;

        /// <summary>Initializes a new instance of the <see cref="ExampleReader"/> class.</summary>
        /// <param name="documents">Reads the pages.</param>
        /// <exception cref="ArgumentNullException"><paramref name="documents"/> is <c>null</c>.</exception>
        public ExampleReader(IDocumentCache documents)
        {
            ArgumentNullException.ThrowIfNull(documents);

            this.documents = documents;
        }

        /// <summary>Reads the model on one page.</summary>
        /// <param name="source">The examples.</param>
        /// <param name="name">The page's name, one of the index's own.</param>
        /// <returns>The model, without the page around it.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is <c>null</c>.</exception>
        /// <exception cref="Lookup.KnowledgeLookupException">
        /// The page is missing, outside its folder, or holds no model.
        /// </exception>
        public ExamplePage Read(ExampleSource source, string name)
        {
            ArgumentNullException.ThrowIfNull(source);

            var file = source.Document.Examples[name].File;
            var page = KnowledgeLookup.ContainedFile(source.Folder, file, source.Release, regenerate: source.Regenerate);
            var lines = this.documents.ReadText(page).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

            // The last fence closes the block, since a comment of the model may hold one of its own.
            var open = Array.FindIndex(lines, line => line.StartsWith(Fence, StringComparison.Ordinal));
            var close = Array.FindLastIndex(lines, line => string.Equals(line, Fence, StringComparison.Ordinal));

            return open >= 0 && close > open
                ? new ExamplePage(open + 2, lines[(open + 1)..close])
                : throw new KnowledgeLookupException(
                    $"The page '{file}' of release {source.Release} holds no model. Run '{source.Regenerate}'.");
        }
    }
}
