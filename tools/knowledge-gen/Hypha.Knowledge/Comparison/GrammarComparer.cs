// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using Hypha.Knowledge.Grammar;
    using Hypha.Knowledge.Layout;
    using Hypha.Knowledge.Lookup;
    using Hypha.Knowledge.Query;

    /// <summary>Compares the productions of two releases' KerML, SysML and graphical grammars, by their text.</summary>
    public sealed class GrammarComparer : IAreaComparer
    {
        /// <summary>The <see cref="VersionChange.ElementKind"/> of a production.</summary>
        private const string Production = "production";

        /// <summary>The <see cref="VersionChange.Field"/> of a production's text.</summary>
        private const string Text = "text";

        /// <summary>Where each release's generated knowledge lives.</summary>
        private readonly IKnowledgeLayout layout;

        /// <summary>The documents read so far.</summary>
        private readonly IDocumentCache documents;

        /// <summary>Initializes a new instance of the <see cref="GrammarComparer"/> class.</summary>
        /// <param name="layout">Where each release's generated knowledge lives.</param>
        /// <param name="documents">The documents read so far.</param>
        /// <exception cref="ArgumentNullException"><paramref name="layout"/> or <paramref name="documents"/> is <c>null</c>.</exception>
        public GrammarComparer(IKnowledgeLayout layout, IDocumentCache documents)
        {
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentNullException.ThrowIfNull(documents);

            this.layout = layout;
            this.documents = documents;
        }

        /// <summary>Gets the subject the area belongs to.</summary>
        public string Subject => DiffSubjects.Language;

        /// <summary>Gets the area's name.</summary>
        public string Area => DiffAreas.Grammar;

        /// <summary>Gets the area's place in the answer.</summary>
        public int Order => 30;

        /// <summary>Gets the document compared, relative to a release's knowledge folder.</summary>
        public string Source => "textual-notation/grammar.json";

        /// <summary>Compares the grammars of two releases.</summary>
        /// <param name="from">The older release.</param>
        /// <param name="to">The newer release.</param>
        /// <returns>The changes, each with the text of the production in both releases.</returns>
        /// <exception cref="ArgumentException"><paramref name="from"/> or <paramref name="to"/> is <c>null</c>, empty or white space.</exception>
        /// <exception cref="KnowledgeLookupException">
        /// A release has no <c>grammar.json</c>, which an earlier hypha did not write, a document is invalid,
        /// or their schema versions differ.
        /// </exception>
        public AreaComparison Compare(string from, string to)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(from);
            ArgumentException.ThrowIfNullOrWhiteSpace(to);

            var older = ReleaseIndexes.Grammar(this.documents, this.layout, from);
            var newer = ReleaseIndexes.Grammar(this.documents, this.layout, to);

            SchemaVersions.CheckSame(ReleaseAxis.Language, "machine-readable grammar", (from, older.SchemaVersion), (to, newer.SchemaVersion));

            var found = new List<VersionChange>();

            foreach (var grammar in older.Grammars.Keys.Union(newer.Grammars.Keys, StringComparer.Ordinal))
            {
                var after = Named(newer, grammar);

                foreach (var (name, productions) in Named(older, grammar))
                {
                    after.Remove(name, out var candidates);
                    Compare(new ChangeScope(found, name, Production, grammar), productions, candidates ?? []);
                }

                foreach (var (name, productions) in after)
                {
                    Compare(new ChangeScope(found, name, Production, grammar), [], productions);
                }
            }

            var changes = ChangeScope.Sorted(found);
            var names = older.Grammars.Values.Concat(newer.Grammars.Values)
                .SelectMany(productions => productions.Select(production => production.Name))
                .ToHashSet(StringComparer.Ordinal);

            return new(
                changes,
                element => names.Contains(element)
                    ? changes.Where(change => string.Equals(change.Element, element, StringComparison.Ordinal)).ToList()
                    : null);
        }

        /// <summary>
        /// Compares the productions of one name. The graphical grammar declares a name more than once, so the
        /// ones found in both releases are left out first, and the others are paired in their order.
        /// </summary>
        /// <param name="scope">Where the changes are recorded.</param>
        /// <param name="from">The older productions.</param>
        /// <param name="to">The newer productions.</param>
        private static void Compare(ChangeScope scope, List<GrammarProduction> from, List<GrammarProduction> to)
        {
            var older = new List<GrammarProduction>(from);
            var newer = new List<GrammarProduction>(to);

            older.RemoveAll(newer.Remove);

            var paired = Math.Min(older.Count, newer.Count);

            for (var at = 0; at < paired; at++)
            {
                scope.Field(Text, older[at].Text, newer[at].Text);
                scope.Field("clause", older[at].Clause, newer[at].Clause);
            }

            older.Skip(paired).ToList().ForEach(production => scope.Add(VersionChange.Removed, Text, production.Text, null));
            newer.Skip(paired).ToList().ForEach(production => scope.Add(VersionChange.Added, Text, null, production.Text));
        }

        /// <summary>The productions of one grammar, by name.</summary>
        /// <param name="document">The release's grammars.</param>
        /// <param name="grammar">The grammar.</param>
        /// <returns>The productions of each name, none when the release does not ship the grammar.</returns>
        private static Dictionary<string, List<GrammarProduction>> Named(GrammarDocument document, string grammar) =>
            (document.Grammars.GetValueOrDefault(grammar) ?? [])
            .GroupBy(production => production.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
    }
}
