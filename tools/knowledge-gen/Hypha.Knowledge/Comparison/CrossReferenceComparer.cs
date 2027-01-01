// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System;
    using System.Collections.Generic;

    using Hypha.Knowledge.CrossReferences;
    using Hypha.Knowledge.Layout;
    using Hypha.Knowledge.Lookup;
    using Hypha.Knowledge.Query;

    /// <summary>
    /// Compares where two releases treat the elements found in both: the clauses, productions, features and
    /// examples <c>cross-references.json</c> links them to.
    /// </summary>
    public sealed class CrossReferenceComparer : IAreaComparer
    {
        /// <summary>Where each release's generated knowledge lives.</summary>
        private readonly IKnowledgeLayout layout;

        /// <summary>The documents read so far.</summary>
        private readonly IDocumentCache documents;

        /// <summary>Compares two metamodels, which is how a renamed element is recognised.</summary>
        private readonly IMetamodelDiffer metamodel;

        /// <summary>Compares two cross-reference documents.</summary>
        private readonly ICrossReferenceDiffer differ;

        /// <summary>Initializes a new instance of the <see cref="CrossReferenceComparer"/> class.</summary>
        /// <param name="layout">Where each release's generated knowledge lives.</param>
        /// <param name="documents">The documents read so far.</param>
        /// <param name="metamodel">Compares two metamodels, which is how a renamed element is recognised.</param>
        /// <param name="differ">Compares two cross-reference documents.</param>
        /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
        public CrossReferenceComparer(
            IKnowledgeLayout layout, IDocumentCache documents, IMetamodelDiffer metamodel, ICrossReferenceDiffer differ)
        {
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentNullException.ThrowIfNull(documents);
            ArgumentNullException.ThrowIfNull(metamodel);
            ArgumentNullException.ThrowIfNull(differ);

            this.layout = layout;
            this.documents = documents;
            this.metamodel = metamodel;
            this.differ = differ;
        }

        /// <summary>Gets the subject the area belongs to.</summary>
        public string Subject => DiffSubjects.Language;

        /// <summary>Gets the area's name.</summary>
        public string Area => DiffAreas.CrossReferences;

        /// <summary>Gets the area's place in the answer.</summary>
        public int Order => 20;

        /// <summary>Gets the document compared, relative to a release's knowledge folder.</summary>
        public string Source => "cross-references.json";

        /// <summary>Compares the cross-references of two releases.</summary>
        /// <param name="from">The older release.</param>
        /// <param name="to">The newer release.</param>
        /// <returns>The changes, an element renamed between the releases being found by either name.</returns>
        /// <exception cref="ArgumentException"><paramref name="from"/> or <paramref name="to"/> is <c>null</c>, empty or white space.</exception>
        /// <exception cref="KnowledgeLookupException">
        /// A release has not generated its cross-references, a document is invalid, their schema versions differ,
        /// or only one of them was generated with the specification text.
        /// </exception>
        public AreaComparison Compare(string from, string to)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(from);
            ArgumentException.ThrowIfNullOrWhiteSpace(to);

            var older = ReleaseIndexes.CrossReferences(this.documents, this.layout, from);
            var newer = ReleaseIndexes.CrossReferences(this.documents, this.layout, to);

            SchemaVersions.CheckSame(ReleaseAxis.Language, "cross-references document", (from, older.SchemaVersion), (to, newer.SchemaVersion));

            CheckSameDocuments((from, older), (to, newer));

            var (renames, note) = this.Renames(from, to);
            var changes = this.differ.Compare(older, newer, renames);

            return new(
                changes,
                element => older.Entries.ContainsKey(element) || newer.Entries.ContainsKey(element)
                    ? MetamodelComparer.Concerning(changes, renames, element)
                    : null,
                note);
        }

        /// <summary>Refuses two documents whose clause links were made from different specifications.</summary>
        /// <param name="from">The older release and its cross-references.</param>
        /// <param name="to">The newer release and its cross-references.</param>
        /// <exception cref="KnowledgeLookupException">One of them lacks a specification the other was generated with.</exception>
        private static void CheckSameDocuments(
            (string Release, CrossReferenceDocument Document) from, (string Release, CrossReferenceDocument Document) to)
        {
            // Without the specification text there are no links matched on a clause title: comparing with a
            // release that has them would report every one of them as added or removed.
            var missing = new[] { (Side: from, Other: to), (Side: to, Other: from) }
                .Select(pair => (pair.Side.Release, Names: pair.Other.Document.Documents.Keys
                    .Except(pair.Side.Document.Documents.Keys, StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal)
                    .ToList()))
                .Where(side => side.Names.Count > 0)
                .Select(side =>
                    $"The cross-references of {side.Release} were generated without the specification text ({string.Join(", ", side.Names)}), "
                    + "and those of the other release with it, so they cannot be compared. Install it again with hypha_install_release "
                    + $"(makeDefault false keeps the default), or run 'hypha fetch --tag {side.Release} --no-default' and "
                    + $"'{ReleaseAxis.Language.GenerateCommand(side.Release)}'.")
                .ToList();

            if (missing.Count > 0)
            {
                throw new KnowledgeLookupException(string.Join(" ", missing));
            }
        }

        /// <summary>The metamodel elements renamed between two releases.</summary>
        /// <param name="from">The older release.</param>
        /// <param name="to">The newer release.</param>
        /// <returns>
        /// The older name of each, with its newer name. Without two metamodels to compare there are none, and
        /// a note says that a renamed element is listed as removed and added.
        /// </returns>
        private (IReadOnlyDictionary<string, string> Renames, string? Note) Renames(string from, string to)
        {
            try
            {
                return (
                    MetamodelComparer.Renames(this.metamodel.Compare(
                        ReleaseIndexes.Graph(this.documents, this.layout, from),
                        ReleaseIndexes.Graph(this.documents, this.layout, to))),
                    null);
            }
            catch (KnowledgeLookupException)
            {
                return (
                    new Dictionary<string, string>(StringComparer.Ordinal),
                    "The metamodels could not be compared, so an element renamed between the releases is listed as removed and added.");
            }
        }
    }
}
