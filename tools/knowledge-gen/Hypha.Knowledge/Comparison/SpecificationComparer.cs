// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;

    using Hypha.Knowledge.Api;
    using Hypha.Knowledge.CrossReferences;
    using Hypha.Knowledge.Layout;
    using Hypha.Knowledge.Lookup;
    using Hypha.Knowledge.Query;
    using Hypha.Knowledge.Specification;

    /// <summary>
    /// Compares the specification text of two versions, clause by clause. It says which clauses differ and
    /// never holds their text, which is read from each version with its clause number instead.
    /// </summary>
    /// <remarks>
    /// The text is extracted from a PDF, so a difference can come from the extraction. Dropping or
    /// adding one heading renumbers every clause after it, often onto a number another clause had, so clauses
    /// are matched on their title and text, and on where their subclauses went, before their number. They are
    /// never matched on the name of their page, which is made from the title.
    /// </remarks>
    public sealed class SpecificationComparer : IAreaComparer
    {
        /// <summary>What every answer says about the texts.</summary>
        private const string ExtractionNote =
            "A clause whose 'text' changed differs in the text extracted from the PDF, which can come from the extraction rather than "
            + "from an edit: read the clause in both versions before saying what changed.";

        /// <summary>Whether the versions are releases or API versions.</summary>
        private readonly ReleaseAxis axis;

        /// <summary>The documents compared.</summary>
        private readonly IReadOnlyList<string> specifications;

        /// <summary>Finds a version's index of a document.</summary>
        private readonly Func<string, string, FileInfo> catalog;

        /// <summary>The command that generates a version's text.</summary>
        private readonly Func<string, string> command;

        /// <summary>Why a version has no text, and how to generate it.</summary>
        private readonly Func<string, string, string> unavailable;

        /// <summary>What a version is called in a message.</summary>
        private readonly Func<string, string> owner;

        /// <summary>Reads the clauses.</summary>
        private readonly ISpecificationReader reader;

        /// <summary>The digests of the clauses' texts.</summary>
        private readonly IPageDigests digests;

        /// <summary>Initializes a new instance of the <see cref="SpecificationComparer"/> class.</summary>
        /// <param name="subject">The subject the area belongs to.</param>
        /// <param name="axis">Whether the versions are releases or API versions.</param>
        /// <param name="specifications">The documents compared.</param>
        /// <param name="catalog">Finds a version's index of a document.</param>
        /// <param name="command">The command that generates a version's text.</param>
        /// <param name="unavailable">Why a version has no text of a document, and how to generate it.</param>
        /// <param name="owner">What a version is called in a message.</param>
        /// <param name="reader">Reads the clauses.</param>
        /// <param name="digests">The digests of the clauses' texts.</param>
        /// <exception cref="ArgumentNullException"><paramref name="reader"/> or <paramref name="digests"/> is <c>null</c>.</exception>
        private SpecificationComparer(
            string subject,
            ReleaseAxis axis,
            IReadOnlyList<string> specifications,
            Func<string, string, FileInfo> catalog,
            Func<string, string> command,
            Func<string, string, string> unavailable,
            Func<string, string> owner,
            ISpecificationReader reader,
            IPageDigests digests)
        {
            ArgumentNullException.ThrowIfNull(reader);
            ArgumentNullException.ThrowIfNull(digests);

            this.Subject = subject;
            this.axis = axis;
            this.specifications = specifications;
            this.catalog = catalog;
            this.command = command;
            this.unavailable = unavailable;
            this.owner = owner;
            this.reader = reader;
            this.digests = digests;
        }

        /// <summary>Gets the subject the area belongs to.</summary>
        public string Subject { get; }

        /// <summary>Gets the area's name.</summary>
        public string Area => DiffAreas.Specification;

        /// <summary>Gets the area's place in the answer.</summary>
        public int Order => 70;

        /// <summary>Gets the folder compared, relative to a version's knowledge folder.</summary>
        public string Source => "spec";

        /// <summary>The comparer of the KerML and SysML specifications of two releases.</summary>
        /// <param name="layout">Where each release's generated knowledge lives.</param>
        /// <param name="reader">Reads the clauses.</param>
        /// <param name="digests">The digests of the clauses' texts.</param>
        /// <returns>The comparer.</returns>
        /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
        public static SpecificationComparer ForLanguage(IKnowledgeLayout layout, ISpecificationReader reader, IPageDigests digests) =>
            ForRelease(DiffSubjects.Language, ReleaseStatus.SpecificationDocuments, layout, reader, digests);

        /// <summary>The comparer of the SysML v1 to v2 Transformation of two releases.</summary>
        /// <param name="layout">Where each release's generated knowledge lives.</param>
        /// <param name="reader">Reads the clauses.</param>
        /// <param name="digests">The digests of the clauses' texts.</param>
        /// <returns>The comparer.</returns>
        /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
        public static SpecificationComparer ForTransformation(IKnowledgeLayout layout, ISpecificationReader reader, IPageDigests digests) =>
            ForRelease(DiffSubjects.Transformation, [ReleaseStatus.TransformationDocument], layout, reader, digests);

        /// <summary>The comparer of the Systems Modeling API specification of two API versions.</summary>
        /// <param name="layout">Where each API version's generated knowledge lives.</param>
        /// <param name="reader">Reads the clauses.</param>
        /// <param name="digests">The digests of the clauses' texts.</param>
        /// <returns>The comparer.</returns>
        /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
        public static SpecificationComparer ForApi(IApiLayout layout, ISpecificationReader reader, IPageDigests digests)
        {
            ArgumentNullException.ThrowIfNull(layout);

            return new(
                DiffSubjects.Api,
                ReleaseAxis.Api,
                [ApiQuery.Document],
                (version, _) => layout.SpecificationCatalog(version),
                SpecificationText.ApiCommand,
                (version, _) => SpecificationText.ApiUnavailable(version),
                version => $"API version {version}",
                reader,
                digests);
        }

        /// <summary>Compares the specification text of two versions.</summary>
        /// <param name="from">The older version.</param>
        /// <param name="to">The newer version.</param>
        /// <returns>
        /// The clauses added, removed, renumbered and retitled, and the ones whose text differs in more than whitespace.
        /// An element is found by its clause number, whose case is ignored.
        /// </returns>
        /// <exception cref="ArgumentException"><paramref name="from"/> or <paramref name="to"/> is <c>null</c>, empty or white space.</exception>
        /// <exception cref="KnowledgeLookupException">
        /// A version has not generated the text of one of the documents, or an index or page is invalid.
        /// </exception>
        public AreaComparison Compare(string from, string to)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(from);
            ArgumentException.ThrowIfNullOrWhiteSpace(to);

            // Every index is read first, so that a missing one is found before any text is read.
            var pairs = this.specifications.Select(document => (Document: document, From: this.Index(from, document), To: this.Index(to, document))).ToList();
            var found = new List<VersionChange>();

            foreach (var (document, older, newer) in pairs)
            {
                SchemaVersions.CheckSame(this.axis, $"{document} specification index", (from, older.SchemaVersion), (to, newer.SchemaVersion));

                this.Clauses(found, document, (from, older), (to, newer));
            }

            var changes = ChangeScope.Sorted(found);

            return new(
                changes,
                element => pairs.Exists(pair => pair.From.TryFind(element, out _, out _) || pair.To.TryFind(element, out _, out _))
                    ? Concerning(changes, element)
                    : null,
                changes.Any(change => change.Field == "text") ? ExtractionNote : null);
        }

        /// <summary>The comparer of documents that belong to a release.</summary>
        /// <param name="subject">The subject the area belongs to.</param>
        /// <param name="specifications">The documents compared.</param>
        /// <param name="layout">Where each release's generated knowledge lives.</param>
        /// <param name="reader">Reads the clauses.</param>
        /// <param name="digests">The digests of the clauses' texts.</param>
        /// <returns>The comparer.</returns>
        private static SpecificationComparer ForRelease(
            string subject, IReadOnlyList<string> specifications, IKnowledgeLayout layout, ISpecificationReader reader, IPageDigests digests)
        {
            ArgumentNullException.ThrowIfNull(layout);

            return new(
                subject,
                ReleaseAxis.Language,
                specifications,
                layout.SpecificationCatalog,
                SpecificationText.Command,
                SpecificationText.Unavailable,
                release => $"release {release}",
                reader,
                digests);
        }

        /// <summary>The changes that concern a clause, by its number in either version.</summary>
        /// <param name="changes">Every change.</param>
        /// <param name="number">The clause number, whose case is ignored.</param>
        /// <returns>The changes to the clause of that number, and to the one that had it and was renumbered.</returns>
        private static List<VersionChange> Concerning(IReadOnlyList<VersionChange> changes, string number)
        {
            bool Is(string? other) => string.Equals(other, number, StringComparison.OrdinalIgnoreCase);

            var became = changes
                .Where(change => change.Kind == VersionChange.Renumbered && Is(change.From))
                .Select(change => (change.Scope, change.Element))
                .ToHashSet();

            // A clause removed from the number another one was given is not the clause asked for.
            return
            [
                .. changes.Where(change =>
                    Is(change.Element) || (change.Kind != VersionChange.Removed && became.Contains((change.Scope, change.Element)))),
            ];
        }

        /// <summary>A clause's text as it is compared: without its heading, which the title covers, and without line breaks.</summary>
        /// <param name="text">The text of the clause's page.</param>
        /// <returns>The text, with each run of whitespace as one space.</returns>
        private static string Body(string text)
        {
            var body = text;

            if (text.StartsWith("# ", StringComparison.Ordinal))
            {
                var end = text.IndexOf('\n', StringComparison.Ordinal);
                body = end < 0 ? string.Empty : text[end..];
            }

            return string.Join(' ', body.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>Compares the clauses of one document.</summary>
        /// <param name="changes">The changes found so far, added to.</param>
        /// <param name="document">The document.</param>
        /// <param name="from">The older version and its index.</param>
        /// <param name="to">The newer version and its index.</param>
        private void Clauses(
            List<VersionChange> changes, string document, (string Version, SpecificationIndex Index) from, (string Version, SpecificationIndex Index) to)
        {
            var before = this.Digests(from.Version, document, from.Index);
            var after = this.Digests(to.Version, document, to.Index);

            var matches = Match(from.Index, before, to.Index, after);

            foreach (var (number, clause) in from.Index.Entries)
            {
                if (!matches.TryGetValue(number, out var became))
                {
                    new ChangeScope(changes, number, "clause", document).Add(VersionChange.Removed, "title", clause.Title, null);
                    continue;
                }

                var scope = new ChangeScope(changes, became, "clause", document);

                scope.Field(VersionChange.Renumbered, "number", number, became);
                scope.Field("title", clause.Title, to.Index.Entries[became].Title);

                if (!string.Equals(before[number], after[became], StringComparison.Ordinal))
                {
                    scope.Add(VersionChange.Changed, "text", null, null);
                }
            }

            foreach (var number in to.Index.Entries.Keys.Except(matches.Values, StringComparer.Ordinal))
            {
                new ChangeScope(changes, number, "clause", document).Add(VersionChange.Added, "title", null, to.Index.Entries[number].Title);
            }
        }

        /// <summary>
        /// Finds each older clause in the newer version, the surest way first: unchanged under its own number;
        /// the same title and text under another number; its own number and title with another text; a title
        /// that each version has only once; the same title over the same subclauses; and last its own number
        /// alone, which is a clause with another title.
        /// </summary>
        /// <param name="from">The older index.</param>
        /// <param name="before">The older digests, by clause number.</param>
        /// <param name="to">The newer index.</param>
        /// <param name="after">The newer digests, by clause number.</param>
        /// <returns>The newer number of each older clause that was found, by its older number.</returns>
        private static Dictionary<string, string> Match(
            SpecificationIndex from, IReadOnlyDictionary<string, string> before, SpecificationIndex to, IReadOnlyDictionary<string, string> after)
        {
            var matches = new Dictionary<string, string>(StringComparer.Ordinal);
            var older = from.Entries.Keys.ToHashSet(StringComparer.Ordinal);
            var newer = to.Entries.Keys.ToHashSet(StringComparer.Ordinal);

            void Found(string was, string became)
            {
                matches.Add(was, became);
                older.Remove(was);
                newer.Remove(became);
            }

            void InPlace(Func<string, bool> same)
            {
                foreach (var number in older.Where(number => newer.Contains(number) && same(number)).ToList())
                {
                    Found(number, number);
                }
            }

            bool SameTitle(string number) => string.Equals(from.Entries[number].Title, to.Entries[number].Title, StringComparison.Ordinal);

            InPlace(number => SameTitle(number) && string.Equals(before[number], after[number], StringComparison.Ordinal));

            var texts = Once(newer, number => (to.Entries[number].Title, after[number]));

            foreach (var (text, number) in Once(older, number => (from.Entries[number].Title, before[number])))
            {
                if (texts.TryGetValue(text, out var became))
                {
                    Found(number, became);
                }
            }

            InPlace(SameTitle);

            // Counted over every clause, so that a title such as 'Overview' never matches two that have nothing to do with each other.
            var titles = Once(to.Entries.Keys, number => to.Entries[number].Title);

            foreach (var (title, number) in Once(from.Entries.Keys, number => from.Entries[number].Title))
            {
                if (older.Contains(number) && titles.TryGetValue(title, out var became) && newer.Contains(became))
                {
                    Found(number, became);
                }
            }

            // The deepest first, so that a clause found here helps to find the one it is in.
            foreach (var number in from.Entries.Keys.Where(older.Contains).OrderByDescending(number => number.Count(character => character == '.')).ToList())
            {
                if (ParentOfSubclauses(number) is { } became
                    && newer.Contains(became)
                    && string.Equals(from.Entries[number].Title, to.Entries[became].Title, StringComparison.Ordinal))
                {
                    Found(number, became);
                }
            }

            InPlace(_ => true);

            return matches;

            string? ParentOfSubclauses(string number)
            {
                var parents = matches
                    .Where(match => string.Equals(Parent(match.Key), number, StringComparison.Ordinal))
                    .Select(match => Parent(match.Value))
                    .Distinct(StringComparer.Ordinal)
                    .ToList();

                return parents.Count == 1 ? parents[0] : null;
            }
        }

        /// <summary>The number of the clause that a clause is directly in.</summary>
        /// <param name="number">The clause number.</param>
        /// <returns>The number without its last part, or <c>null</c> for a clause at the top.</returns>
        private static string? Parent(string number)
        {
            var separator = number.LastIndexOf('.');

            return separator < 0 ? null : number[..separator];
        }

        /// <summary>The clauses that are the only ones with their key.</summary>
        /// <typeparam name="TKey">The kind of key.</typeparam>
        /// <param name="numbers">The clause numbers.</param>
        /// <param name="key">The key of a clause.</param>
        /// <returns>The number of each such clause, by its key.</returns>
        private static Dictionary<TKey, string> Once<TKey>(IEnumerable<string> numbers, Func<string, TKey> key)
            where TKey : notnull =>
            numbers
                .GroupBy(key)
                .Where(group => group.Count() == 1)
                .ToDictionary(group => group.Key, group => group.Single());

        /// <summary>The digest of each clause of a document.</summary>
        /// <param name="version">The version.</param>
        /// <param name="document">The document.</param>
        /// <param name="index">The version's index of the document.</param>
        /// <returns>The digests, by clause number.</returns>
        private IReadOnlyDictionary<string, string> Digests(string version, string document, SpecificationIndex index)
        {
            var file = this.catalog(version, document);

            // Never null: the numbers are the index's own.
            return this.digests.Of(
                index,
                [.. index.Entries.Keys],
                number => Body(this.reader.Read(
                    file,
                    index,
                    document,
                    number,
                    version,
                    this.owner(version),
                    this.command(version),
                    page => new Grounding(Provenance.Normative, version, page.FullName)).Value!.Text));
        }

        /// <summary>A version's index of a document.</summary>
        /// <param name="version">The version.</param>
        /// <param name="document">The document.</param>
        /// <returns>The index.</returns>
        /// <exception cref="KnowledgeLookupException">The version has not generated the text, or the index is invalid.</exception>
        private SpecificationIndex Index(string version, string document) =>
            this.reader.ReadIndex(this.catalog(version, document), this.command(version))
            ?? throw new KnowledgeLookupException(this.unavailable(version, document));
    }
}
