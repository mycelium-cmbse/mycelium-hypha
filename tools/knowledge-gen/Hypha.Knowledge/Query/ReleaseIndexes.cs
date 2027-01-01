// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System.Linq;

    using Hypha.Knowledge.CrossReferences;
    using Hypha.Knowledge.Grammar;
    using Hypha.Knowledge.Keywords;
    using Hypha.Knowledge.Layout;
    using Hypha.Knowledge.Lookup;
    using Hypha.Knowledge.Metamodel;
    using Hypha.Knowledge.ModelLibrary;
    using Hypha.Knowledge.TextualNotation;

    /// <summary>
    /// Reads a release's generated documents, for <see cref="KnowledgeQuery"/>, <see cref="KnowledgeLookup"/> and the
    /// diff alike.
    /// </summary>
    /// <remarks>
    /// The <see cref="IDocumentCache"/> checks a document is whole only when it first reads it, so every
    /// reader of one file has to apply the same check; reading through here is what keeps them the same.
    /// </remarks>
    internal static class ReleaseIndexes
    {
        /// <summary>Reads a release's metamodel <c>index.json</c>.</summary>
        /// <param name="documents">The document cache.</param>
        /// <param name="layout">Where the release's knowledge lives.</param>
        /// <param name="release">The release.</param>
        /// <returns>The index.</returns>
        /// <exception cref="KnowledgeLookupException">
        /// The release has not generated its metamodel, or the index is invalid or has an empty entry.
        /// </exception>
        public static MetamodelLookup Metamodel(IDocumentCache documents, IKnowledgeLayout layout, string release) =>
            documents.Get(
                layout.MetamodelIndex(release),
                ReadContracts.MetamodelIndex,
                document => document.Entries is not null && document.Entries.Values.All(entry => entry is not null),
                ReleaseAxis.Language.NotGenerated("metamodel", release),
                ReleaseAxis.Language.GenerateCommand(release));

        /// <summary>Reads a release's model-library <c>index.json</c>.</summary>
        /// <param name="documents">The document cache.</param>
        /// <param name="layout">Where the release's knowledge lives.</param>
        /// <param name="release">The release.</param>
        /// <returns>The index.</returns>
        /// <exception cref="KnowledgeLookupException">
        /// The release has not generated its model library, or the index is invalid or has an empty entry.
        /// </exception>
        public static ModelLibraryDocument ModelLibrary(IDocumentCache documents, IKnowledgeLayout layout, string release) =>
            documents.Get(
                layout.ModelLibraryIndex(release),
                ReadContracts.ModelLibrary,
                document => document.Declarations is not null && document.Declarations.Values.All(entry => entry is not null),
                ReleaseAxis.Language.NotGenerated("model library", release),
                ReleaseAxis.Language.GenerateCommand(release));

        /// <summary>Reads a release's worked-example <c>index.json</c>.</summary>
        /// <param name="documents">The document cache.</param>
        /// <param name="layout">Where the release's knowledge lives.</param>
        /// <param name="release">The release.</param>
        /// <returns>The index.</returns>
        /// <exception cref="KnowledgeLookupException">
        /// The release has not generated its example index (a release generated before it existed needs
        /// generating again), or the index is invalid or has an empty entry.
        /// </exception>
        public static ExampleDocument Examples(IDocumentCache documents, IKnowledgeLayout layout, string release) =>
            documents.Get(
                layout.ExamplesIndex(release),
                ReadContracts.Examples,
                document => document.Examples is not null && document.Examples.Values.All(entry => entry is not null),
                ReleaseAxis.Language.NotGenerated("worked-example index", release),
                ReleaseAxis.Language.GenerateCommand(release));

        /// <summary>Reads a release's <c>metamodel/metamodel.json</c>.</summary>
        /// <param name="documents">The document cache.</param>
        /// <param name="layout">Where the release's knowledge lives.</param>
        /// <param name="release">The release.</param>
        /// <returns>The metamodel.</returns>
        /// <exception cref="KnowledgeLookupException">The release has not generated it, or it is invalid.</exception>
        public static MetamodelDocument Graph(IDocumentCache documents, IKnowledgeLayout layout, string release) =>
            documents.Get(
                layout.MetamodelGraph(release),
                ReadContracts.MetamodelGraph,
                document => document.Classes is not null,
                ReleaseAxis.Language.NotGenerated("metamodel", release),
                ReleaseAxis.Language.GenerateCommand(release));

        /// <summary>Reads a release's <c>cross-references.json</c>.</summary>
        /// <param name="documents">The document cache.</param>
        /// <param name="layout">Where the release's knowledge lives.</param>
        /// <param name="release">The release.</param>
        /// <returns>The cross-references.</returns>
        /// <exception cref="KnowledgeLookupException">The release has not generated it, or it is invalid.</exception>
        public static CrossReferenceDocument CrossReferences(IDocumentCache documents, IKnowledgeLayout layout, string release) =>
            documents.Get(
                layout.CrossReferences(release),
                ReadContracts.CrossReferences,
                document => document.Entries is not null,
                ReleaseAxis.Language.NotGenerated("cross-references", release),
                ReleaseAxis.Language.GenerateCommand(release));

        /// <summary>Reads a release's <c>textual-notation/keywords.json</c>.</summary>
        /// <param name="documents">The document cache.</param>
        /// <param name="layout">Where the release's knowledge lives.</param>
        /// <param name="release">The release.</param>
        /// <returns>The keywords.</returns>
        /// <exception cref="KnowledgeLookupException">The release has not generated it, or it is invalid.</exception>
        public static KeywordDocument Keywords(IDocumentCache documents, IKnowledgeLayout layout, string release) =>
            documents.Get(
                layout.Keywords(release),
                ReadContracts.Keywords,
                document => document.Grammars is not null,
                ReleaseAxis.Language.NotGenerated("keywords", release),
                ReleaseAxis.Language.GenerateCommand(release));

        /// <summary>Reads a release's <c>textual-notation/grammar.json</c>.</summary>
        /// <param name="documents">The document cache.</param>
        /// <param name="layout">Where the release's knowledge lives.</param>
        /// <param name="release">The release.</param>
        /// <returns>The productions.</returns>
        /// <exception cref="KnowledgeLookupException">The release has not generated it, or it is invalid.</exception>
        public static GrammarDocument Grammar(IDocumentCache documents, IKnowledgeLayout layout, string release) =>
            documents.Get(
                layout.GrammarIndex(release),
                ReadContracts.Grammar,
                document => document.Grammars is not null,
                ReleaseAxis.Language.NotGenerated("machine-readable grammar", release)
                + " A release generated by an earlier hypha does not have it; installing it again with hypha_install_release (makeDefault false keeps the default) adds it too.",
                ReleaseAxis.Language.GenerateCommand(release));
    }
}
