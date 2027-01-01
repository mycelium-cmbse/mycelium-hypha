// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using Hypha.Knowledge.Api;
    using Hypha.Knowledge.Api.CrossReferences;
    using Hypha.Knowledge.Api.OpenApi;
    using Hypha.Knowledge.Layout;
    using Hypha.Knowledge.Lookup;
    using Hypha.Knowledge.Metamodel;

    /// <summary>
    /// Reads an API version's generated documents, for the queries and the diff alike, so that every
    /// reader of one file applies the same check; see <see cref="ReleaseIndexes"/>.
    /// </summary>
    internal static class ApiIndexes
    {
        /// <summary>Reads an API version's <c>pim/metamodel.json</c>.</summary>
        /// <param name="documents">The document cache.</param>
        /// <param name="layout">Where the version's knowledge lives.</param>
        /// <param name="version">The API version.</param>
        /// <returns>The platform-independent model.</returns>
        /// <exception cref="KnowledgeLookupException">The version has not generated it, or it is invalid.</exception>
        public static MetamodelDocument Pim(IDocumentCache documents, IApiLayout layout, string version) =>
            documents.Get(
                layout.PimGraph(version),
                ReadContracts.MetamodelGraph,
                document => document.Classes is not null,
                ReleaseAxis.Api.NotGenerated("PIM", version),
                ReleaseAxis.Api.GenerateCommand(version));

        /// <summary>Reads an API version's <c>openapi/index.json</c>.</summary>
        /// <param name="documents">The document cache.</param>
        /// <param name="layout">Where the version's knowledge lives.</param>
        /// <param name="version">The API version.</param>
        /// <returns>The index of the endpoints and schemas.</returns>
        /// <exception cref="KnowledgeLookupException">The version has not generated it, or it is invalid.</exception>
        public static OpenApiIndexDocument OpenApi(IDocumentCache documents, IApiLayout layout, string version) =>
            documents.Get(
                layout.OpenApiIndex(version),
                ReadContracts.OpenApiIndex,
                document => document.Schemas is not null,
                ReleaseAxis.Api.NotGenerated("REST schemas", version),
                ReleaseAxis.Api.GenerateCommand(version));

        /// <summary>Reads an API version's <c>cross-references.json</c>.</summary>
        /// <param name="documents">The document cache.</param>
        /// <param name="layout">Where the version's knowledge lives.</param>
        /// <param name="version">The API version.</param>
        /// <returns>The cross-references.</returns>
        /// <exception cref="KnowledgeLookupException">The version has not generated them, or they are invalid.</exception>
        public static ApiCrossReferenceDocument CrossReferences(IDocumentCache documents, IApiLayout layout, string version) =>
            documents.Get(
                layout.CrossReferences(version),
                ReadContracts.ApiCrossReferences,
                document => document.Types is not null && document.Operations is not null,
                ReleaseAxis.Api.NotGenerated("cross-references", version),
                ReleaseAxis.Api.GenerateCommand(version));
    }
}
