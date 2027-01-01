// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using Hypha.Knowledge.Api.CrossReferences;
    using Hypha.Knowledge.Api.OpenApi;
    using Hypha.Knowledge.Comparison;
    using Hypha.Knowledge.Metamodel;

    /// <summary>
    /// Questions about a Systems Modeling API version, answered from its PIM <c>metamodel.json</c>, its
    /// <c>openapi/index.json</c> and its <c>cross-references.json</c>.
    /// </summary>
    /// <remarks>
    /// The API is a version axis of its own, parallel to the language releases, so its queries take an
    /// API version rather than a release tag, and answer from the default API version without one.
    /// Names match exactly (ordinal). Read-only: it never fetches or generates.
    /// </remarks>
    public interface IApiQuery
    {
        /// <summary>A PIM class with its owned and inherited attributes and its operations.</summary>
        /// <param name="name">The class name, such as <c>Project</c>.</param>
        /// <param name="version">The API version, or <c>null</c> for the default.</param>
        /// <returns>The class, or <c>null</c> when the PIM has no such class.</returns>
        /// <exception cref="Lookup.KnowledgeLookupException">
        /// The version is not installed, has no default, has not been generated, or its documents are invalid.
        /// </exception>
        QueryResult<ClassNode> PimClass(string name, string? version = null);

        /// <summary>
        /// A PIM type's cross-references: the specification clauses that cover it, its REST/HTTP schema
        /// and its members.
        /// </summary>
        /// <param name="name">The type name, such as <c>Commit</c>.</param>
        /// <param name="version">The API version, or <c>null</c> for the default.</param>
        /// <returns>The entry, or <c>null</c> when the cross-references have no such type.</returns>
        /// <exception cref="Lookup.KnowledgeLookupException">
        /// The version is not installed, has no default, has not been generated, or its documents are invalid.
        /// </exception>
        QueryResult<ApiTypeEntry> Type(string name, string? version = null);

        /// <summary>A PIM service operation's cross-references: its clauses and REST/HTTP endpoints.</summary>
        /// <param name="name">The operation, qualified by its service, such as <c>ProjectService.createProject</c>.</param>
        /// <param name="version">The API version, or <c>null</c> for the default.</param>
        /// <returns>The entry, or <c>null</c> when the cross-references have no such operation.</returns>
        /// <exception cref="Lookup.KnowledgeLookupException">
        /// The version is not installed, has no default, has not been generated, or its documents are invalid.
        /// </exception>
        QueryResult<ApiOperationEntry> Operation(string name, string? version = null);

        /// <summary>
        /// A schema of the REST/HTTP PSM, as the OpenAPI document states it: its kind, how the endpoints
        /// use it, its properties and, for a union, its variants.
        /// </summary>
        /// <param name="name">
        /// The schema name, such as <c>Commit</c> or <c>CommitRequest</c>; <see cref="Type"/> names the
        /// schemas of a PIM type.
        /// </param>
        /// <param name="version">The API version, or <c>null</c> for the default.</param>
        /// <returns>
        /// The schema, or <c>null</c> when the OpenAPI document has no such schema. A schema that mirrors
        /// a metamodel element rather than belonging to the API has no properties here.
        /// </returns>
        /// <exception cref="Lookup.KnowledgeLookupException">
        /// The version is not installed, has no default, has not been generated, or its documents are invalid.
        /// </exception>
        QueryResult<OpenApiIndexSchema> Schema(string name, string? version = null);

        /// <summary>One clause of the Systems Modeling API and Services specification, with its verbatim text.</summary>
        /// <param name="clause">The clause number, such as <c>7.1.4</c>, or an annex clause such as <c>A.3</c>; case is ignored.</param>
        /// <param name="version">The API version, or <c>null</c> for the default.</param>
        /// <returns>
        /// The clause, its document named <c>api</c>; <c>null</c> when the specification has no such
        /// clause. When the version has not generated the specification text, the result is
        /// <see cref="QueryResult{T}.Unavailable"/>, saying how to generate it.
        /// </returns>
        /// <exception cref="System.ArgumentException"><paramref name="clause"/> is <c>null</c>, empty or white space.</exception>
        /// <exception cref="Lookup.KnowledgeLookupException">
        /// The version is not installed, has no default, or its specification index or page is invalid.
        /// </exception>
        QueryResult<SpecificationClause> Clause(string clause, string? version = null);

        /// <summary>
        /// What changed between two installed API versions: the subject <see cref="DiffSubjects.Api"/> of
        /// <see cref="IKnowledgeQuery.Diff"/>. Without an <paramref name="area"/> or an
        /// <paramref name="element"/> the answer is a summary of every area; with either, it also lists the
        /// changes.
        /// </summary>
        /// <param name="from">The older API version.</param>
        /// <param name="to">The newer API version.</param>
        /// <param name="area">
        /// Only this area: <see cref="DiffAreas.Pim"/>, <see cref="DiffAreas.OpenApi"/>,
        /// <see cref="DiffAreas.CrossReferences"/> or <see cref="DiffAreas.Specification"/>; <c>null</c> for all of them.
        /// </param>
        /// <param name="element">
        /// Only what concerns this element, by its name in either version: a PIM type or operation, a schema,
        /// an endpoint or a clause number. <c>null</c> for everything.
        /// </param>
        /// <param name="offset">How many changes of each area to skip, which is a <see cref="DiffArea.NextOffset"/> of an earlier answer.</param>
        /// <param name="limit">The most changes listed for each area, or <c>null</c> for all of them.</param>
        /// <returns>
        /// The diff, grounded as <see cref="CrossReferences.Provenance.Derived"/> on <paramref name="to"/>;
        /// <c>null</c> when neither version has <paramref name="element"/>.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="from"/> or <paramref name="to"/> is <c>null</c>, empty or white space,
        /// <paramref name="element"/> is empty or white space, or there is no such <paramref name="area"/>.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="offset"/> is negative, or <paramref name="limit"/> is less than 1.
        /// </exception>
        /// <exception cref="KnowledgeLookupException">Either version is not installed.</exception>
        QueryResult<VersionDiff> Diff(string from, string to, string? area = null, string? element = null, int offset = 0, int? limit = null);
    }
}
