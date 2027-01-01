// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using Hypha.Knowledge.Api;
    using Hypha.Knowledge.Api.CrossReferences;
    using Hypha.Knowledge.Layout;
    using Hypha.Knowledge.Lookup;
    using Hypha.Knowledge.Query;

    /// <summary>
    /// Compares where two API versions treat the types and operations of the platform-independent model (PIM):
    /// the clauses, schemas and endpoints <c>cross-references.json</c> links them to.
    /// </summary>
    public sealed class ApiCrossReferenceComparer : IAreaComparer
    {
        /// <summary>The <see cref="VersionChange.ElementKind"/> of an operation of a service.</summary>
        private const string Operation = "operation";

        /// <summary>The <see cref="VersionChange.ElementKind"/> of a row of the specification's table that maps the PIM to schemas.</summary>
        private const string ModelMapping = "modelMapping";

        /// <summary>Where each API version's generated knowledge lives.</summary>
        private readonly IApiLayout layout;

        /// <summary>The documents read so far.</summary>
        private readonly IDocumentCache documents;

        /// <summary>Initializes a new instance of the <see cref="ApiCrossReferenceComparer"/> class.</summary>
        /// <param name="layout">Where each API version's generated knowledge lives.</param>
        /// <param name="documents">The documents read so far.</param>
        /// <exception cref="ArgumentNullException"><paramref name="layout"/> or <paramref name="documents"/> is <c>null</c>.</exception>
        public ApiCrossReferenceComparer(IApiLayout layout, IDocumentCache documents)
        {
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentNullException.ThrowIfNull(documents);

            this.layout = layout;
            this.documents = documents;
        }

        /// <summary>Gets the subject the area belongs to.</summary>
        public string Subject => DiffSubjects.Api;

        /// <summary>Gets the area's name.</summary>
        public string Area => DiffAreas.CrossReferences;

        /// <summary>Gets the area's place in the answer.</summary>
        public int Order => 30;

        /// <summary>Gets the document compared, relative to an API version's knowledge folder.</summary>
        public string Source => "cross-references.json";

        /// <summary>Compares the cross-references of two API versions.</summary>
        /// <param name="from">The older version.</param>
        /// <param name="to">The newer version.</param>
        /// <returns>The changes, by the name of the type or operation.</returns>
        /// <exception cref="ArgumentException"><paramref name="from"/> or <paramref name="to"/> is <c>null</c>, empty or white space.</exception>
        /// <exception cref="KnowledgeLookupException">
        /// A version has not generated its cross-references, a document is invalid, their schema versions
        /// differ, or the two were generated from different inputs, such as one without the specification.
        /// </exception>
        public AreaComparison Compare(string from, string to)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(from);
            ArgumentException.ThrowIfNullOrWhiteSpace(to);

            var older = ApiIndexes.CrossReferences(this.documents, this.layout, from);
            var newer = ApiIndexes.CrossReferences(this.documents, this.layout, to);

            SchemaVersions.CheckSame(ReleaseAxis.Api, "cross-references document", (from, older.SchemaVersion), (to, newer.SchemaVersion));

            // Without the specification, for example, there are no links to clauses: comparing those with the
            // links of a version that has it would report every one of them as added or removed.
            if (older.Sources != newer.Sources)
            {
                throw new KnowledgeLookupException(
                    $"The cross-references of {from} and {to} were generated from different inputs (PIM, OpenAPI document, specification), "
                    + "so they cannot be compared. Fetch both with their specification, then generate both "
                    + $"('{ReleaseAxis.Api.GenerateCommand(from)}' and '{ReleaseAxis.Api.GenerateCommand(to)}').");
            }

            var found = new List<VersionChange>();

            OpenApiComparer.Pair(
                older.Types,
                newer.Types,
                name => new ChangeScope(found, name, (newer.Types.GetValueOrDefault(name) ?? older.Types[name]).Kind),
                CompareType);
            OpenApiComparer.Pair(older.Operations, newer.Operations, name => new ChangeScope(found, name, Operation), CompareOperation);

            var oldRows = older.ModelMapping ?? [];
            var newRows = newer.ModelMapping ?? [];

            foreach (var type in oldRows.Concat(newRows).Select(row => row.Pim).Distinct(StringComparer.Ordinal))
            {
                new ChangeScope(found, type, ModelMapping).Members(
                    "schema",
                    oldRows.Where(row => string.Equals(row.Pim, type, StringComparison.Ordinal)),
                    newRows.Where(row => string.Equals(row.Pim, type, StringComparison.Ordinal)),
                    row => row.Psm,
                    (member, before, after) => member.Field("clause", before.Clause, after.Clause));
            }

            var changes = ChangeScope.Sorted(found);
            var names = new[] { older, newer }
                .SelectMany(document => document.Types.Keys.Concat(document.Operations.Keys))
                .Concat(oldRows.Concat(newRows).Select(row => row.Pim))
                .ToHashSet(StringComparer.Ordinal);

            return new(
                changes,
                element => names.Contains(element)
                    ? changes.Where(change => string.Equals(change.Element, element, StringComparison.Ordinal)).ToList()
                    : null);
        }

        /// <summary>Compares a type found in both versions.</summary>
        /// <param name="scope">Where its changes are recorded.</param>
        /// <param name="from">The older entry.</param>
        /// <param name="to">The newer entry.</param>
        private static void CompareType(ChangeScope scope, ApiTypeEntry from, ApiTypeEntry to)
        {
            scope.Field("kind", from.Kind, to.Kind);
            Clauses(scope, from.Clauses, to.Clauses);

            Schema(scope, "response", from.Schema?.Response, from.Schema?.ResponseMethod, to.Schema?.Response, to.Schema?.ResponseMethod);
            Schema(scope, "request", from.Schema?.Request, from.Schema?.RequestMethod, to.Schema?.Request, to.Schema?.RequestMethod);

            scope.Members(
                "member",
                from.Members ?? [],
                to.Members ?? [],
                member => member.Name,
                (member, older, newer) =>
                {
                    member.Field("multiplicity", older.Multiplicity, newer.Multiplicity);
                    member.Field("derived", OpenApiComparer.Text(older.Derived), OpenApiComparer.Text(newer.Derived));
                    member.Field("inheritedFrom", older.InheritedFrom, newer.InheritedFrom);
                    member.Field("response", OpenApiComparer.Text(older.Response), OpenApiComparer.Text(newer.Response));
                    member.Field("request", OpenApiComparer.Text(older.Request), OpenApiComparer.Text(newer.Request));
                });
            scope.Members("psmOnly", from.PsmOnly ?? [], to.PsmOnly ?? [], property => property, (_, _, _) => { });
        }

        /// <summary>Compares an operation found in both versions.</summary>
        /// <param name="scope">Where its changes are recorded.</param>
        /// <param name="from">The older entry.</param>
        /// <param name="to">The newer entry.</param>
        private static void CompareOperation(ChangeScope scope, ApiOperationEntry from, ApiOperationEntry to)
        {
            scope.Field("service", from.Service, to.Service);
            scope.Field("mappingClause", from.MappingClause, to.MappingClause);
            Clauses(scope, from.Clauses, to.Clauses);
            scope.Members(
                "endpoint",
                from.Endpoints,
                to.Endpoints,
                endpoint => $"{endpoint.Method} {endpoint.Path}",
                (member, older, newer) => member.Field("operationId", older.OperationId, newer.OperationId));
        }

        /// <summary>Compares the clauses an element is linked to.</summary>
        /// <param name="scope">Where the changes are recorded.</param>
        /// <param name="from">The older links.</param>
        /// <param name="to">The newer links.</param>
        private static void Clauses(ChangeScope scope, IReadOnlyList<ApiClauseEdge> from, IReadOnlyList<ApiClauseEdge> to) =>
            scope.Members("clause", from, to, edge => edge.Clause, (member, older, newer) => member.Field("method", older.Method, newer.Method));

        /// <summary>Compares the schema a type is linked to for one use.</summary>
        /// <param name="scope">Where the changes are recorded.</param>
        /// <param name="use">The use: <c>response</c> or <c>request</c>.</param>
        /// <param name="from">The older schema.</param>
        /// <param name="fromMethod">The method that linked it.</param>
        /// <param name="to">The newer schema.</param>
        /// <param name="toMethod">The method that linked it.</param>
        private static void Schema(ChangeScope scope, string use, string? from, string? fromMethod, string? to, string? toMethod)
        {
            var member = scope.Member(use, "schema");

            member.Field("name", from, to);
            member.Field("method", fromMethod, toMethod);
        }
    }
}
