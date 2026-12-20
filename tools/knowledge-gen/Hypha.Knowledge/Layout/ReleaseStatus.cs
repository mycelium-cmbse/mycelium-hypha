// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Layout
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json.Serialization;

    /// <summary>
    /// One installed release: whether it is the default, whether its inputs were fetched, and which
    /// of its artifacts have been generated.
    /// </summary>
    /// <remarks>
    /// The single place that decides what "generated" means for a release, so a host reports
    /// readiness from here rather than probing the file layout itself. Part of the
    /// <c>hypha list --json</c> contract.
    /// </remarks>
    /// <param name="Tag">The release tag.</param>
    /// <param name="IsDefault">The release every lookup answers from when none is named.</param>
    /// <param name="SourcesFetched">The release's XMI or textual sources are present.</param>
    /// <param name="Artifacts">Which generated artifacts are present.</param>
    public sealed record ReleaseStatus(
        [property: JsonPropertyName("tag")] string Tag,
        [property: JsonPropertyName("isDefault")] bool IsDefault,
        [property: JsonPropertyName("sourcesFetched")] bool SourcesFetched,
        [property: JsonPropertyName("artifacts")] ReleaseArtifacts Artifacts)
    {
        /// <summary>
        /// The specification documents whose catalogs make up the language's specification text: what a
        /// release needs to count as having it, and what a search that names no document reads.
        /// </summary>
        public static readonly IReadOnlyList<string> SpecificationDocuments = ["kerml", "sysml2"];

        /// <summary>
        /// The SysML v1 to v2 Transformation, Part 2 of the SysML v2 specification. Optional: a release
        /// installed before hypha fetched it is complete without it.
        /// </summary>
        public const string TransformationDocument = "sysml2-transformation";

        /// <summary>Every specification document a release may hold, the optional one last.</summary>
        public static readonly IReadOnlyList<string> AllSpecificationDocuments = [.. SpecificationDocuments, TransformationDocument];

        /// <summary>Reads the status of every installed release, in manifest order (newest first).</summary>
        /// <param name="layout">Where the releases' inputs and generated knowledge live.</param>
        /// <returns>One status per installed release; empty when none is installed.</returns>
        public static IReadOnlyList<ReleaseStatus> ReadAll(IKnowledgeLayout layout)
        {
            ArgumentNullException.ThrowIfNull(layout);

            return [.. layout.InstalledTags.Select(tag => Read(layout, tag))];
        }

        /// <summary>Reads the status of one release.</summary>
        /// <param name="layout">Where the release's inputs and generated knowledge live.</param>
        /// <param name="tag">The release tag; it does not have to be installed, so a missing release reads as nothing present.</param>
        /// <returns>The release's status, read from disk now.</returns>
        public static ReleaseStatus Read(IKnowledgeLayout layout, string tag)
        {
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentException.ThrowIfNullOrWhiteSpace(tag);

            var artifacts = new ReleaseArtifacts(
                Present(layout.MetamodelIndex(tag)),
                // A release generated before the example index existed has the pages but not the index
                // the readers find them by, so it is not complete until it is generated again.
                Present(new FileInfo(Path.Combine(layout.TextualNotation(tag).FullName, "index.md")))
                    && Present(layout.ExamplesIndex(tag)),
                Present(layout.ModelLibraryIndex(tag)),
                Present(layout.CrossReferences(tag)),
                SpecificationDocuments.All(document => Present(layout.SpecificationCatalog(tag, document))));

            var isDefault = string.Equals(tag, layout.DefaultTag, StringComparison.Ordinal);

            return new ReleaseStatus(tag, isDefault, layout.Xmi(tag).Exists || layout.TextualSources(tag).Exists, artifacts);
        }

        /// <summary>An empty file is what an interrupted write leaves, so it does not count.</summary>
        /// <param name="file">The generated file; its cached state is refreshed first.</param>
        /// <returns><c>true</c> when the file exists and is not empty.</returns>
        private static bool Present(FileInfo file)
        {
            file.Refresh();

            return file.Exists && file.Length > 0;
        }
    }
}
