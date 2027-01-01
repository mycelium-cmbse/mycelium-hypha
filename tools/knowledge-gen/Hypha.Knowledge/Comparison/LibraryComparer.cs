// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using Hypha.Knowledge.Layout;
    using Hypha.Knowledge.Lookup;
    using Hypha.Knowledge.ModelLibrary;
    using Hypha.Knowledge.Query;

    /// <summary>
    /// Compares the standard model library of two releases: its declarations from the library index, and the
    /// text of each file, in which a change to the declarations and one to the documentation are told apart.
    /// </summary>
    /// <remarks>
    /// Textual only: no specialization or redefinition is resolved. The index does not record where in a
    /// file a declaration stands, so a change to the text is a change to the file.
    /// </remarks>
    public sealed class LibraryComparer : IAreaComparer
    {
        /// <summary>The <see cref="VersionChange.ElementKind"/> of a change to a whole file.</summary>
        private const string FileKind = "file";

        /// <summary>The field of a declaration that moved to another file.</summary>
        private const string SourceField = "source";

        /// <summary>Where each release's generated knowledge lives.</summary>
        private readonly IKnowledgeLayout layout;

        /// <summary>The documents read so far.</summary>
        private readonly IDocumentCache documents;

        /// <summary>The digests of the files' texts.</summary>
        private readonly IPageDigests digests;

        /// <summary>Initializes a new instance of the <see cref="LibraryComparer"/> class.</summary>
        /// <param name="layout">Where each release's generated knowledge lives.</param>
        /// <param name="documents">The documents read so far.</param>
        /// <param name="digests">The digests of the files' texts.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="layout"/>, <paramref name="documents"/> or <paramref name="digests"/> is <c>null</c>.
        /// </exception>
        public LibraryComparer(IKnowledgeLayout layout, IDocumentCache documents, IPageDigests digests)
        {
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentNullException.ThrowIfNull(documents);
            ArgumentNullException.ThrowIfNull(digests);

            this.layout = layout;
            this.documents = documents;
            this.digests = digests;
        }

        /// <summary>Gets the subject the area belongs to.</summary>
        public string Subject => DiffSubjects.Language;

        /// <summary>Gets the area's name.</summary>
        public string Area => DiffAreas.Library;

        /// <summary>Gets the area's place in the answer.</summary>
        public int Order => 50;

        /// <summary>Gets the folder compared, relative to a release's knowledge folder.</summary>
        public string Source => "model-library";

        /// <summary>Compares the model library of two releases.</summary>
        /// <param name="from">The older release.</param>
        /// <param name="to">The newer release.</param>
        /// <returns>
        /// The changes. An element is found by its qualified name, with the changes to what it owns and to
        /// the file that declares it, or by the upstream path of a file, with every change in it
        /// and the declarations that moved out of it.
        /// </returns>
        /// <exception cref="ArgumentException"><paramref name="from"/> or <paramref name="to"/> is <c>null</c>, empty or white space.</exception>
        /// <exception cref="KnowledgeLookupException">
        /// A release has not generated its model library, an index or page is invalid, or the schema versions differ.
        /// </exception>
        public AreaComparison Compare(string from, string to)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(from);
            ArgumentException.ThrowIfNullOrWhiteSpace(to);

            var older = ReleaseIndexes.ModelLibrary(this.documents, this.layout, from);
            var newer = ReleaseIndexes.ModelLibrary(this.documents, this.layout, to);

            SchemaVersions.CheckSame(ReleaseAxis.Language, "model library", (from, older.SchemaVersion), (to, newer.SchemaVersion));

            var found = new List<VersionChange>();

            Declarations(found, older, newer);
            this.Files(found, (from, older), (to, newer));

            var changes = ChangeScope.Sorted(found);

            return new(changes, element => Select(changes, older, newer, element));
        }

        /// <summary>Compares the declarations of two indexes.</summary>
        /// <param name="changes">The changes found so far, added to.</param>
        /// <param name="from">The older index.</param>
        /// <param name="to">The newer index.</param>
        private static void Declarations(List<VersionChange> changes, ModelLibraryDocument from, ModelLibraryDocument to)
        {
            foreach (var (name, older) in from.Declarations)
            {
                if (!to.Declarations.TryGetValue(name, out var newer))
                {
                    new ChangeScope(changes, name, older.Kind, older.Source).Add(VersionChange.Removed);
                    continue;
                }

                var scope = new ChangeScope(changes, name, newer.Kind, newer.Source);

                scope.Field("kind", older.Kind, newer.Kind);
                scope.Field(SourceField, older.Source, newer.Source);
            }

            foreach (var (name, newer) in to.Declarations.Where(entry => !from.Declarations.ContainsKey(entry.Key)))
            {
                new ChangeScope(changes, name, newer.Kind, newer.Source).Add(VersionChange.Added);
            }
        }

        /// <summary>The changes that concern one element.</summary>
        /// <param name="changes">Every change.</param>
        /// <param name="from">The older index.</param>
        /// <param name="to">The newer index.</param>
        /// <param name="element">A qualified name, or the upstream path of a file.</param>
        /// <returns>The changes, or <c>null</c> when neither release has the element.</returns>
        private static List<VersionChange>? Select(
            IReadOnlyList<VersionChange> changes, ModelLibraryDocument from, ModelLibraryDocument to, string element)
        {
            var sources = new[] { from, to }
                .Select(index => index.Declarations.GetValueOrDefault(element)?.Source)
                .Where(source => source is not null)
                .ToHashSet(StringComparer.Ordinal);

            if (sources.Count > 0)
            {
                return
                [
                    .. changes.Where(change => change.ElementKind == FileKind
                        ? sources.Contains(change.Element)
                        : string.Equals(change.Element, element, StringComparison.Ordinal)
                          || change.Element.StartsWith($"{element}::", StringComparison.Ordinal)),
                ];
            }

            return Files(from).ContainsKey(element) || Files(to).ContainsKey(element)
                ?
                [
                    .. changes.Where(change => string.Equals(change.Scope, element, StringComparison.Ordinal)
                        || (change.Field == SourceField && string.Equals(change.From, element, StringComparison.Ordinal))),
                ]
                : null;
        }

        /// <summary>The files an index lists.</summary>
        /// <param name="index">The index.</param>
        /// <returns>The page of each file, relative to the model library's folder, by the file's upstream path.</returns>
        private static Dictionary<string, string> Files(ModelLibraryDocument index) =>
            index.Declarations.Values
                .GroupBy(entry => entry.Source, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First().File, StringComparer.Ordinal);

        /// <summary>Compares the text of the files of two releases.</summary>
        /// <param name="changes">The changes found so far, added to.</param>
        /// <param name="from">The older release and its index.</param>
        /// <param name="to">The newer release and its index.</param>
        private void Files(
            List<VersionChange> changes, (string Release, ModelLibraryDocument Index) from, (string Release, ModelLibraryDocument Index) to)
        {
            var older = Files(from.Index);
            var newer = Files(to.Index);
            var before = this.digests.Of(from.Index, older.Keys, source => this.Read(from.Release, older[source]).Fingerprint);
            var after = this.digests.Of(to.Index, newer.Keys, source => this.Read(to.Release, newer[source]).Fingerprint);

            foreach (var source in older.Keys.Union(newer.Keys, StringComparer.Ordinal))
            {
                var scope = new ChangeScope(changes, source, FileKind, source);

                if (!before.TryGetValue(source, out var was) || !after.TryGetValue(source, out var became))
                {
                    scope.Add(after.ContainsKey(source) ? VersionChange.Added : VersionChange.Removed);
                    continue;
                }

                if (string.Equals(was, became, StringComparison.Ordinal))
                {
                    continue;
                }

                var fromText = this.Read(from.Release, older[source]);
                var toText = this.Read(to.Release, newer[source]);

                if (toText.DeclaresOtherThan(fromText))
                {
                    var (removed, added) = LineDiff.Compare(fromText.Lines, toText.Lines);

                    scope.Add(VersionChange.Changed, "text", Joined(removed), Joined(added));
                }

                if (toText.DocumentsOtherThan(fromText))
                {
                    scope.Add(VersionChange.Documentation);
                }
            }
        }

        /// <summary>Lines as one text.</summary>
        /// <param name="lines">The lines.</param>
        /// <returns>The lines, separated by line endings; <c>null</c> when there are none.</returns>
        private static string? Joined(IReadOnlyList<string> lines) => lines.Count == 0 ? null : string.Join('\n', lines);

        /// <summary>Reads the model a page of the library holds.</summary>
        /// <param name="release">The release.</param>
        /// <param name="file">The page, as the index records it.</param>
        /// <returns>The model's text.</returns>
        /// <exception cref="KnowledgeLookupException">The page is missing, unsafe or holds no model.</exception>
        private ModelText Read(string release, string file)
        {
            var page = KnowledgeLookup.ContainedFile(this.layout.ModelLibrary(release), file, release);

            return ModelPage.Lines(this.documents.ReadText(page)) is { } model
                ? new ModelText(string.Join('\n', model.Lines))
                : throw new KnowledgeLookupException(
                    $"The page '{file}' of release {release} holds no model. Run '{ReleaseAxis.Language.GenerateCommand(release)}'.");
        }
    }
}
