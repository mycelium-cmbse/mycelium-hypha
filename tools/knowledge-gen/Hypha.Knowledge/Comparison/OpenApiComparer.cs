// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    using Hypha.Knowledge.Api;
    using Hypha.Knowledge.Api.OpenApi;
    using Hypha.Knowledge.Layout;
    using Hypha.Knowledge.Lookup;
    using Hypha.Knowledge.Query;

    /// <summary>
    /// Compares the REST/HTTP binding of two API versions: its endpoints, matched on method and path, and its
    /// schemas, matched on name.
    /// </summary>
    public sealed class OpenApiComparer : IAreaComparer
    {
        /// <summary>The <see cref="VersionChange.ElementKind"/> of an endpoint.</summary>
        private const string Endpoint = "endpoint";

        /// <summary>The <see cref="VersionChange.ElementKind"/> of a schema.</summary>
        private const string Schema = "schema";

        /// <summary>Where each API version's generated knowledge lives.</summary>
        private readonly IApiLayout layout;

        /// <summary>The documents read so far.</summary>
        private readonly IDocumentCache documents;

        /// <summary>Initializes a new instance of the <see cref="OpenApiComparer"/> class.</summary>
        /// <param name="layout">Where each API version's generated knowledge lives.</param>
        /// <param name="documents">The documents read so far.</param>
        /// <exception cref="ArgumentNullException"><paramref name="layout"/> or <paramref name="documents"/> is <c>null</c>.</exception>
        public OpenApiComparer(IApiLayout layout, IDocumentCache documents)
        {
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentNullException.ThrowIfNull(documents);

            this.layout = layout;
            this.documents = documents;
        }

        /// <summary>Gets the subject the area belongs to.</summary>
        public string Subject => DiffSubjects.Api;

        /// <summary>Gets the area's name.</summary>
        public string Area => DiffAreas.OpenApi;

        /// <summary>Gets the area's place in the answer.</summary>
        public int Order => 20;

        /// <summary>Gets the document compared, relative to an API version's knowledge folder.</summary>
        public string Source => "openapi/index.json";

        /// <summary>Compares the REST/HTTP binding of two API versions.</summary>
        /// <param name="from">The older version.</param>
        /// <param name="to">The newer version.</param>
        /// <returns>
        /// The changes. An endpoint is found by its method and path, its path or its operation id, and a
        /// schema by its name.
        /// </returns>
        /// <exception cref="ArgumentException"><paramref name="from"/> or <paramref name="to"/> is <c>null</c>, empty or white space.</exception>
        /// <exception cref="KnowledgeLookupException">
        /// A version has not generated its index, an index is invalid, or their schema versions differ.
        /// </exception>
        public AreaComparison Compare(string from, string to)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(from);
            ArgumentException.ThrowIfNullOrWhiteSpace(to);

            var older = ApiIndexes.OpenApi(this.documents, this.layout, from);
            var newer = ApiIndexes.OpenApi(this.documents, this.layout, to);

            SchemaVersions.CheckSame(ReleaseAxis.Api, "OpenAPI index", (from, older.SchemaVersion), (to, newer.SchemaVersion));

            var found = new List<VersionChange>();

            Pair(
                Endpoints(older).ToDictionary(Name, StringComparer.Ordinal),
                Endpoints(newer).ToDictionary(Name, StringComparer.Ordinal),
                name => new ChangeScope(found, name, Endpoint),
                CompareEndpoint);
            Pair(older.Schemas, newer.Schemas, name => new ChangeScope(found, name, Schema), CompareSchema);

            var changes = ChangeScope.Sorted(found);

            return new(changes, element => Select(changes, older, newer, element), Note(older, newer));
        }

        /// <summary>Compares two sets of elements matched on their names.</summary>
        /// <typeparam name="T">The kind of element.</typeparam>
        /// <param name="from">The older elements.</param>
        /// <param name="to">The newer elements.</param>
        /// <param name="scope">Where the changes to an element are recorded.</param>
        /// <param name="compare">Compares an element found in both.</param>
        internal static void Pair<T>(
            IReadOnlyDictionary<string, T> from, IReadOnlyDictionary<string, T> to, Func<string, ChangeScope> scope, Action<ChangeScope, T, T> compare)
        {
            foreach (var name in from.Keys.Union(to.Keys, StringComparer.Ordinal))
            {
                if (!from.TryGetValue(name, out var older))
                {
                    scope(name).Add(VersionChange.Added);
                }
                else if (!to.TryGetValue(name, out var newer))
                {
                    scope(name).Add(VersionChange.Removed);
                }
                else
                {
                    compare(scope(name), older, newer);
                }
            }
        }

        /// <summary>A flag as text.</summary>
        /// <param name="value">The flag.</param>
        /// <returns><c>true</c> or <c>false</c>.</returns>
        internal static string Text(bool value) => value ? "true" : "false";

        /// <summary>The endpoints of an index.</summary>
        /// <param name="index">The index.</param>
        /// <returns>The endpoints, none when the index lists none.</returns>
        private static IReadOnlyList<OpenApiEndpoint> Endpoints(OpenApiIndexDocument index) => index.Endpoints ?? [];

        /// <summary>What identifies an endpoint.</summary>
        /// <param name="endpoint">The endpoint.</param>
        /// <returns>Its method and path, such as <c>GET /projects</c>.</returns>
        private static string Name(OpenApiEndpoint endpoint) => $"{endpoint.Method} {endpoint.Path}";

        /// <summary>Compares an endpoint found in both versions.</summary>
        /// <param name="scope">Where its changes are recorded.</param>
        /// <param name="from">The older endpoint.</param>
        /// <param name="to">The newer endpoint.</param>
        private static void CompareEndpoint(ChangeScope scope, OpenApiEndpoint from, OpenApiEndpoint to)
        {
            scope.Field("operationId", from.OperationId, to.OperationId);
            scope.Field("request", from.Request, to.Request);
            scope.Documentation(from.Summary, to.Summary);
            scope.Members(
                "parameter",
                from.Parameters ?? [],
                to.Parameters ?? [],
                parameter => $"{parameter.Name} ({parameter.In})",
                (member, older, newer) =>
                {
                    member.Field("type", older.Type, newer.Type);
                    member.Field("required", Text(older.Required), Text(newer.Required));
                    member.Documentation(older.Description, newer.Description);
                });
            scope.Members(
                "response",
                from.Responses ?? [],
                to.Responses ?? [],
                response => response.Status,
                (member, older, newer) =>
                {
                    member.Field("body", older.Body, newer.Body);
                    member.Documentation(older.Description, newer.Description);
                });
        }

        /// <summary>Compares a schema found in both versions.</summary>
        /// <param name="scope">Where its changes are recorded.</param>
        /// <param name="from">The older schema.</param>
        /// <param name="to">The newer schema.</param>
        private static void CompareSchema(ChangeScope scope, OpenApiIndexSchema from, OpenApiIndexSchema to)
        {
            scope.Field("id", from.Id, to.Id);
            scope.Field("kind", from.Kind, to.Kind);
            scope.Field("role", from.Role, to.Role);
            scope.Members("variant", from.Variants ?? [], to.Variants ?? [], variant => variant, (_, _, _) => { });
            scope.Members(
                "property",
                from.Properties ?? [],
                to.Properties ?? [],
                property => property.Name,
                (member, older, newer) =>
                {
                    member.Field("type", older.Type, newer.Type);
                    member.Field("required", Text(older.Required), Text(newer.Required));
                    member.Field("nullable", Text(older.Nullable), Text(newer.Nullable));
                    member.Field("refersTo", older.RefersTo, newer.RefersTo);
                });
        }

        /// <summary>The changes that concern one element.</summary>
        /// <param name="changes">Every change.</param>
        /// <param name="from">The older index.</param>
        /// <param name="to">The newer index.</param>
        /// <param name="element">A schema name, or an endpoint's method and path, path or operation id.</param>
        /// <returns>The changes, or <c>null</c> when neither version has the element.</returns>
        private static List<VersionChange>? Select(
            IReadOnlyList<VersionChange> changes, OpenApiIndexDocument from, OpenApiIndexDocument to, string element)
        {
            var names = Endpoints(from).Concat(Endpoints(to))
                .Where(endpoint => new[] { Name(endpoint), endpoint.Path, endpoint.OperationId }.Contains(element, StringComparer.Ordinal))
                .Select(Name)
                .ToHashSet(StringComparer.Ordinal);

            if (from.Schemas.ContainsKey(element) || to.Schemas.ContainsKey(element))
            {
                names.Add(element);
            }

            return names.Count == 0 ? null : [.. changes.Where(change => names.Contains(change.Element))];
        }

        /// <summary>Says which schemas the index lists without their properties.</summary>
        /// <param name="from">The older index.</param>
        /// <param name="to">The newer index.</param>
        /// <returns>The note, or <c>null</c> when there are no such schemas.</returns>
        private static string? Note(OpenApiIndexDocument from, OpenApiIndexDocument to)
        {
            var mirrored = from.Schemas.Concat(to.Schemas)
                .Where(schema => string.Equals(schema.Value.Namespace, OpenApiNames.MetamodelNamespace, StringComparison.Ordinal))
                .Select(schema => schema.Key)
                .Distinct(StringComparer.Ordinal)
                .Count();

            return mirrored == 0
                ? null
                : $"The properties of the {mirrored.ToString(CultureInfo.InvariantCulture)} schemas that mirror a KerML or SysML metamodel element are "
                  + $"not compared, since the index does not hold them; the area '{DiffAreas.Metamodel}' of the subject '{DiffSubjects.Language}' "
                  + "compares the elements themselves.";
        }
    }
}
