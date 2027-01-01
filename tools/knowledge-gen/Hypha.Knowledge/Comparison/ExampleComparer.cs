// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using Hypha.Knowledge.Layout;
    using Hypha.Knowledge.Lookup;
    using Hypha.Knowledge.Query;
    using Hypha.Knowledge.TextualNotation;

    /// <summary>Compares the example models two releases ship, by their upstream path and text.</summary>
    public sealed class ExampleComparer : IAreaComparer
    {
        /// <summary>The <see cref="VersionChange.ElementKind"/> of an example.</summary>
        private const string Example = "example";

        /// <summary>Where each release's generated knowledge lives.</summary>
        private readonly IKnowledgeLayout layout;

        /// <summary>The documents read so far.</summary>
        private readonly IDocumentCache documents;

        /// <summary>Reads the models.</summary>
        private readonly IExampleReader reader;

        /// <summary>The digests of the models' texts.</summary>
        private readonly IPageDigests digests;

        /// <summary>Initializes a new instance of the <see cref="ExampleComparer"/> class.</summary>
        /// <param name="layout">Where each release's generated knowledge lives.</param>
        /// <param name="documents">The documents read so far.</param>
        /// <param name="reader">Reads the models.</param>
        /// <param name="digests">The digests of the models' texts.</param>
        /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
        public ExampleComparer(IKnowledgeLayout layout, IDocumentCache documents, IExampleReader reader, IPageDigests digests)
        {
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentNullException.ThrowIfNull(documents);
            ArgumentNullException.ThrowIfNull(reader);
            ArgumentNullException.ThrowIfNull(digests);

            this.layout = layout;
            this.documents = documents;
            this.reader = reader;
            this.digests = digests;
        }

        /// <summary>Gets the subject the area belongs to.</summary>
        public string Subject => DiffSubjects.Language;

        /// <summary>Gets the area's name.</summary>
        public string Area => DiffAreas.Examples;

        /// <summary>Gets the area's place in the answer.</summary>
        public int Order => 60;

        /// <summary>Gets the folder compared, relative to a release's knowledge folder.</summary>
        public string Source => "textual-notation/examples";

        /// <summary>Compares the example models of two releases.</summary>
        /// <param name="from">The older release.</param>
        /// <param name="to">The newer release.</param>
        /// <returns>
        /// The models added, removed or changed in more than whitespace, comments included. An element is
        /// found by its upstream path, the name of its page or the name of the model.
        /// </returns>
        /// <exception cref="ArgumentException"><paramref name="from"/> or <paramref name="to"/> is <c>null</c>, empty or white space.</exception>
        /// <exception cref="KnowledgeLookupException">
        /// A release has not indexed its examples, an index or page is invalid, or the schema versions differ.
        /// </exception>
        public AreaComparison Compare(string from, string to)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(from);
            ArgumentException.ThrowIfNullOrWhiteSpace(to);

            var older = ReleaseIndexes.Examples(this.documents, this.layout, from);
            var newer = ReleaseIndexes.Examples(this.documents, this.layout, to);

            SchemaVersions.CheckSame(ReleaseAxis.Language, "worked-example index", (from, older.SchemaVersion), (to, newer.SchemaVersion));

            var before = this.Digests(from, older);
            var after = this.Digests(to, newer);
            var found = new List<VersionChange>();

            foreach (var source in before.Keys.Union(after.Keys, StringComparer.Ordinal))
            {
                var scope = new ChangeScope(found, source, Example);

                if (!before.TryGetValue(source, out var was))
                {
                    scope.Add(VersionChange.Added);
                }
                else if (!after.TryGetValue(source, out var became))
                {
                    scope.Add(VersionChange.Removed);
                }
                else if (!string.Equals(was, became, StringComparison.Ordinal))
                {
                    scope.Add(VersionChange.Changed, "text", null, null);
                }
            }

            var changes = ChangeScope.Sorted(found);

            return new(changes, element => Select(changes, [.. older.Examples, .. newer.Examples], element));
        }

        /// <summary>The changes to the models of one name.</summary>
        /// <param name="changes">Every change.</param>
        /// <param name="examples">The examples of both releases, by page name.</param>
        /// <param name="element">The upstream path, the page name or the model's name.</param>
        /// <returns>The changes, or <c>null</c> when neither release has such a model.</returns>
        private static List<VersionChange>? Select(
            IReadOnlyList<VersionChange> changes, IReadOnlyList<KeyValuePair<string, ExampleIndexEntry>> examples, string element)
        {
            var sources = examples
                .Where(example => new[] { example.Key, example.Value.Name, example.Value.Source }.Contains(element, StringComparer.Ordinal))
                .Select(example => example.Value.Source)
                .ToHashSet(StringComparer.Ordinal);

            return sources.Count == 0 ? null : [.. changes.Where(change => sources.Contains(change.Element))];
        }

        /// <summary>The digest of each model of a release.</summary>
        /// <param name="release">The release.</param>
        /// <param name="index">The release's example index.</param>
        /// <returns>The digests, by the model's upstream path.</returns>
        private Dictionary<string, string> Digests(string release, ExampleDocument index)
        {
            var source = new ExampleSource(this.layout.Examples(release), index, release, ReleaseAxis.Language.GenerateCommand(release));
            var pages = this.digests.Of(
                index,
                [.. index.Examples.Keys],
                name => new ModelText(string.Join('\n', this.reader.Read(source, name).Lines)).Fingerprint);

            return index.Examples.ToDictionary(example => example.Value.Source, example => pages[example.Key], StringComparer.Ordinal);
        }
    }
}
