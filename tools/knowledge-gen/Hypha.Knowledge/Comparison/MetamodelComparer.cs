// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using Hypha.Knowledge.Api;
    using Hypha.Knowledge.Layout;
    using Hypha.Knowledge.Lookup;
    using Hypha.Knowledge.Metamodel;
    using Hypha.Knowledge.Query;

    /// <summary>
    /// Compares the metamodel of two releases, or the platform-independent model (PIM) of two API
    /// versions, which is the same kind of document.
    /// </summary>
    public sealed class MetamodelComparer : IAreaComparer
    {
        /// <summary>What the documents hold, for a message.</summary>
        private readonly string artifact;

        /// <summary>Whether the versions are releases or API versions.</summary>
        private readonly ReleaseAxis axis;

        /// <summary>Reads a version's document.</summary>
        private readonly Func<string, MetamodelDocument> read;

        /// <summary>Compares two documents.</summary>
        private readonly IMetamodelDiffer differ;

        /// <summary>What to say about the changes, or <c>null</c>.</summary>
        private readonly string? note;

        /// <summary>Initializes a new instance of the <see cref="MetamodelComparer"/> class.</summary>
        /// <param name="subject">The subject the area belongs to.</param>
        /// <param name="area">The area's name.</param>
        /// <param name="source">The document compared, relative to a version's folder.</param>
        /// <param name="artifact">What the documents hold, for a message.</param>
        /// <param name="axis">Whether the versions are releases or API versions.</param>
        /// <param name="read">Reads a version's document.</param>
        /// <param name="differ">Compares two documents.</param>
        /// <param name="note">What to say about the changes, or <c>null</c>.</param>
        /// <exception cref="ArgumentNullException"><paramref name="differ"/> is <c>null</c>.</exception>
        private MetamodelComparer(
            string subject, string area, string source, string artifact, ReleaseAxis axis, Func<string, MetamodelDocument> read, IMetamodelDiffer differ, string? note = null)
        {
            ArgumentNullException.ThrowIfNull(differ);

            this.Subject = subject;
            this.Area = area;
            this.Source = source;
            this.artifact = artifact;
            this.axis = axis;
            this.read = read;
            this.differ = differ;
            this.note = note;
        }

        /// <summary>Gets the subject the area belongs to.</summary>
        public string Subject { get; }

        /// <summary>Gets the area's name.</summary>
        public string Area { get; }

        /// <summary>Gets the area's place in the answer.</summary>
        public int Order => 10;

        /// <summary>Gets the document compared, relative to a version's knowledge folder.</summary>
        public string Source { get; }

        /// <summary>The comparer of two releases' metamodels.</summary>
        /// <param name="layout">Where each release's generated knowledge lives.</param>
        /// <param name="documents">The documents read so far.</param>
        /// <param name="differ">Compares two documents.</param>
        /// <returns>The comparer.</returns>
        /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
        public static MetamodelComparer ForLanguage(IKnowledgeLayout layout, IDocumentCache documents, IMetamodelDiffer differ)
        {
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentNullException.ThrowIfNull(documents);

            return new(
                DiffSubjects.Language,
                DiffAreas.Metamodel,
                "metamodel/metamodel.json",
                "metamodel",
                ReleaseAxis.Language,
                release => ReleaseIndexes.Graph(documents, layout, release),
                differ);
        }

        /// <summary>The comparer of two API versions' platform-independent models.</summary>
        /// <param name="layout">Where each API version's generated knowledge lives.</param>
        /// <param name="documents">The documents read so far.</param>
        /// <param name="differ">Compares two documents.</param>
        /// <returns>The comparer.</returns>
        /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
        public static MetamodelComparer ForApi(IApiLayout layout, IDocumentCache documents, IMetamodelDiffer differ)
        {
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentNullException.ThrowIfNull(documents);

            return new(
                DiffSubjects.Api,
                DiffAreas.Pim,
                "pim/metamodel.json",
                "PIM",
                ReleaseAxis.Api,
                version => ApiIndexes.Pim(documents, layout, version),
                differ,
                "The PIM is one OMG document, fetched for every API version, and refers to KerML elements that each version resolves in the "
                + "KerML model of its own release. A change here can come from that model rather than from another edition of the PIM.");
        }

        /// <summary>Compares the models of two versions.</summary>
        /// <param name="from">The older version.</param>
        /// <param name="to">The newer version.</param>
        /// <returns>
        /// The changes. An element renamed between the versions is found by either name, and an operation as
        /// <c>Type.operation</c>, which is how the API's cross-references name it.
        /// </returns>
        /// <exception cref="ArgumentException"><paramref name="from"/> or <paramref name="to"/> is <c>null</c>, empty or white space.</exception>
        /// <exception cref="KnowledgeLookupException">
        /// A version has not generated its model, a document is invalid, or their schema versions differ.
        /// </exception>
        public AreaComparison Compare(string from, string to)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(from);
            ArgumentException.ThrowIfNullOrWhiteSpace(to);

            var older = this.read(from);
            var newer = this.read(to);

            SchemaVersions.CheckSame(this.axis, this.artifact, (from, older.SchemaVersion), (to, newer.SchemaVersion));

            var changes = this.differ.Compare(older, newer);
            var renames = Renames(changes);
            var names = Names(older).Concat(Names(newer)).ToHashSet(StringComparer.Ordinal);

            var operations = Operations(older).Concat(Operations(newer)).ToHashSet();

            IReadOnlyList<VersionChange>? Select(string element)
            {
                if (names.Contains(element))
                {
                    return Concerning(changes, renames, element);
                }

                var separator = element.LastIndexOf('.');

                if (separator < 0)
                {
                    return null;
                }

                var (type, operation) = (element[..separator], element[(separator + 1)..]);

                return operations.Contains((type, operation)) ? ConcerningOperation(Concerning(changes, renames, type), operation) : null;
            }

            return new(changes, Select, changes.Count > 0 ? this.note : null);
        }

        /// <summary>The elements renamed between two versions.</summary>
        /// <param name="changes">The changes to the model.</param>
        /// <returns>The older name of each, with its newer name.</returns>
        internal static Dictionary<string, string> Renames(IEnumerable<VersionChange> changes) =>
            changes
                .Where(change => change is { Member: null, Kind: VersionChange.Renamed })
                .GroupBy(change => change.From!, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First().Element, StringComparer.Ordinal);

        /// <summary>The changes to one element, which are written under its newer name.</summary>
        /// <param name="changes">The changes.</param>
        /// <param name="renames">The older name of each renamed element, with its newer name.</param>
        /// <param name="element">The element, by either name.</param>
        /// <returns>Its changes.</returns>
        internal static List<VersionChange> Concerning(
            IEnumerable<VersionChange> changes, IReadOnlyDictionary<string, string> renames, string element)
        {
            var renamed = renames.GetValueOrDefault(element);

            return
            [
                .. changes.Where(change =>
                    string.Equals(change.Element, element, StringComparison.Ordinal)
                    || string.Equals(change.Element, renamed, StringComparison.Ordinal)),
            ];
        }

        /// <summary>The changes to one operation of a type.</summary>
        /// <param name="changes">The changes to the type.</param>
        /// <param name="operation">The operation, by its name in either version.</param>
        /// <returns>
        /// The changes to the operation and its parameters, and whether the type itself was added, removed or
        /// renamed, which is a change to each of its operations.
        /// </returns>
        private static List<VersionChange> ConcerningOperation(List<VersionChange> changes, string operation)
        {
            // A change is written under the newer name.
            var names = changes
                .Where(change => change is { MemberKind: "operation", Kind: VersionChange.Renamed } && string.Equals(change.From, operation, StringComparison.Ordinal))
                .Select(change => change.Member!)
                .Append(operation)
                .ToHashSet(StringComparer.Ordinal);

            return
            [
                .. changes.Where(change => change switch
                {
                    { Member: null } => change.Kind is VersionChange.Added or VersionChange.Removed or VersionChange.Renamed,
                    { MemberKind: "operation" } => names.Contains(change.Member),
                    { MemberKind: "parameter" } => names.Contains(change.Member.Split('(')[0]),
                    _ => false,
                }),
            ];
        }

        /// <summary>The operations of a model's classes and interfaces.</summary>
        /// <param name="document">The model.</param>
        /// <returns>The name of each operation, with the type that owns it.</returns>
        private static IEnumerable<(string Type, string Operation)> Operations(MetamodelDocument document) =>
            document.Classes.SelectMany(node => node.OwnedOperations.Select(operation => (node.Name, operation.Name)))
                .Concat((document.Interfaces ?? []).SelectMany(node => node.OwnedOperations.Select(operation => (node.Name, operation.Name))));

        /// <summary>The names of a model's elements.</summary>
        /// <param name="document">The model.</param>
        /// <returns>The names.</returns>
        private static IEnumerable<string> Names(MetamodelDocument document) =>
            document.Classes.Select(node => node.Name)
                .Concat(document.Enumerations.Select(node => node.Name))
                .Concat(document.PrimitiveTypes.Select(node => node.Name))
                .Concat((document.Interfaces ?? []).Select(node => node.Name))
                .Concat((document.DataTypes ?? []).Select(node => node.Name));
    }
}
