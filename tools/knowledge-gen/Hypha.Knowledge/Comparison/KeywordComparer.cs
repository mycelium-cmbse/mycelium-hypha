// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using Hypha.Knowledge.Keywords;
    using Hypha.Knowledge.Layout;
    using Hypha.Knowledge.Lookup;
    using Hypha.Knowledge.Query;

    /// <summary>
    /// Compares the keywords and operators of two releases' textual grammars: which were added and removed,
    /// and which became reserved or contextual. Which productions write them is the grammar's to say.
    /// </summary>
    public sealed class KeywordComparer : IAreaComparer
    {
        /// <summary>Where each release's generated knowledge lives.</summary>
        private readonly IKnowledgeLayout layout;

        /// <summary>The documents read so far.</summary>
        private readonly IDocumentCache documents;

        /// <summary>Initializes a new instance of the <see cref="KeywordComparer"/> class.</summary>
        /// <param name="layout">Where each release's generated knowledge lives.</param>
        /// <param name="documents">The documents read so far.</param>
        /// <exception cref="ArgumentNullException"><paramref name="layout"/> or <paramref name="documents"/> is <c>null</c>.</exception>
        public KeywordComparer(IKnowledgeLayout layout, IDocumentCache documents)
        {
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentNullException.ThrowIfNull(documents);

            this.layout = layout;
            this.documents = documents;
        }

        /// <summary>Gets the subject the area belongs to.</summary>
        public string Subject => DiffSubjects.Language;

        /// <summary>Gets the area's name.</summary>
        public string Area => DiffAreas.Keywords;

        /// <summary>Gets the area's place in the answer.</summary>
        public int Order => 40;

        /// <summary>Gets the document compared, relative to a release's knowledge folder.</summary>
        public string Source => "textual-notation/keywords.json";

        /// <summary>Compares the keywords of two releases.</summary>
        /// <param name="from">The older release.</param>
        /// <param name="to">The newer release.</param>
        /// <returns>The changes.</returns>
        /// <exception cref="ArgumentException"><paramref name="from"/> or <paramref name="to"/> is <c>null</c>, empty or white space.</exception>
        /// <exception cref="KnowledgeLookupException">
        /// A release has not generated its keywords, a document is invalid, or their schema versions differ.
        /// </exception>
        public AreaComparison Compare(string from, string to)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(from);
            ArgumentException.ThrowIfNullOrWhiteSpace(to);

            var older = ReleaseIndexes.Keywords(this.documents, this.layout, from);
            var newer = ReleaseIndexes.Keywords(this.documents, this.layout, to);

            SchemaVersions.CheckSame(ReleaseAxis.Language, "keywords document", (from, older.SchemaVersion), (to, newer.SchemaVersion));

            var found = new List<VersionChange>();

            foreach (var grammar in older.Grammars.Keys.Union(newer.Grammars.Keys, StringComparer.Ordinal))
            {
                var before = Entries(older, grammar);
                var after = Entries(newer, grammar);

                foreach (var word in before.Keys.Union(after.Keys, StringComparer.Ordinal))
                {
                    var was = before.GetValueOrDefault(word)?.Kind;
                    var became = after.GetValueOrDefault(word)?.Kind;
                    var scope = new ChangeScope(found, word, became ?? was!, grammar);

                    if (was is null || became is null)
                    {
                        scope.Add(was is null ? VersionChange.Added : VersionChange.Removed);
                    }
                    else
                    {
                        scope.Field("kind", was, became);
                    }
                }
            }

            var changes = ChangeScope.Sorted(found);

            return new(
                changes,
                element => older.Grammars.Values.Concat(newer.Grammars.Values).Any(grammar => grammar.Entries.ContainsKey(element))
                    ? changes.Where(change => string.Equals(change.Element, element, StringComparison.Ordinal)).ToList()
                    : null);
        }

        /// <summary>The keywords of one grammar.</summary>
        /// <param name="document">The release's keywords.</param>
        /// <param name="grammar">The grammar.</param>
        /// <returns>The entries, none when the release does not ship the grammar.</returns>
        private static IReadOnlyDictionary<string, KeywordEntry> Entries(KeywordDocument document, string grammar) =>
            document.Grammars.GetValueOrDefault(grammar)?.Entries ?? new Dictionary<string, KeywordEntry>(StringComparer.Ordinal);
    }
}
