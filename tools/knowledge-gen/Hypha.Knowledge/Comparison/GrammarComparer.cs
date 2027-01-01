// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;

    using Hypha.Knowledge.Grammar;
    using Hypha.Knowledge.Layout;
    using Hypha.Knowledge.Lookup;
    using Hypha.Knowledge.Query;

    /// <summary>Compares the productions of two releases' KerML, SysML and graphical grammars, by their text.</summary>
    /// <remarks>
    /// Whitespace outside a quoted terminal does not count. A note does, since some of them state how a
    /// production is to be parsed.
    /// </remarks>
    public sealed partial class GrammarComparer : IAreaComparer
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
            var older = from.Select(production => (production.Text, production.Clause, Key: Key(production.Text))).ToList();
            var newer = to.Select(production => (production.Text, production.Clause, Key: Key(production.Text))).ToList();

            older.RemoveAll(production =>
            {
                var same = newer.FindIndex(other => other.Key == production.Key && other.Clause == production.Clause);

                if (same >= 0)
                {
                    newer.RemoveAt(same);
                }

                return same >= 0;
            });

            var paired = Math.Min(older.Count, newer.Count);

            for (var at = 0; at < paired; at++)
            {
                if (older[at].Key != newer[at].Key)
                {
                    scope.Field(Text, older[at].Text, newer[at].Text);
                }

                scope.Field("clause", older[at].Clause, newer[at].Clause);
            }

            older.Skip(paired).ToList().ForEach(production => scope.Add(VersionChange.Removed, Text, production.Text, null));
            newer.Skip(paired).ToList().ForEach(production => scope.Add(VersionChange.Added, Text, null, production.Text));
        }

        /// <summary>A text that is the same for two productions that differ only in whitespace.</summary>
        /// <param name="text">The production's text.</param>
        /// <returns>
        /// The text without the whitespace that separates nothing. A quoted terminal is kept as it is, and a
        /// note keeps its words and its end, since what follows on the next line is not part of it.
        /// </returns>
        private static string Key(string text)
        {
            var key = new StringBuilder(text.Length);
            var separated = false;

            foreach (var token in Token().EnumerateMatches(text))
            {
                var value = text.AsSpan(token.Index, token.Length);

                if (value.IsWhiteSpace())
                {
                    separated = true;
                    continue;
                }

                if (separated && key.Length > 0 && Separates(key[^1], value[0]))
                {
                    key.Append(' ');
                }

                separated = false;

                if (value.StartsWith("//", StringComparison.Ordinal))
                {
                    key.AppendJoin(' ', value.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Append('\n');
                }
                else
                {
                    key.Append(value);
                }
            }

            return key.ToString();
        }

        /// <summary>Whether the whitespace between two characters keeps them from being read as one symbol.</summary>
        /// <param name="before">The character before it.</param>
        /// <param name="after">The character after it.</param>
        /// <returns><c>true</c> between two words, and where the two would form an operator of the grammar.</returns>
        private static bool Separates(char before, char after) =>
            (IsWord(before) && IsWord(after))
            || (after == '=' && before is '?' or '+' or ':')
            || (before == '=' && after == '|');

        /// <summary>Whether a character can be part of a name.</summary>
        /// <param name="character">The character.</param>
        /// <returns><c>true</c> for a letter, a digit, an underscore or a hyphen, which the graphical grammar's names hold.</returns>
        private static bool IsWord(char character) => char.IsLetterOrDigit(character) || character is '_' or '-';

        /// <summary>Matches a run of whitespace, a note, a quoted text, a word, or any other character.</summary>
        /// <returns>The pattern.</returns>
        [GeneratedRegex(@"\s+|//[^\n]*|'(?:\\.|[^'\\\n])*'|""[^""\n]*""|[\w-]+|.")]
        private static partial Regex Token();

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
