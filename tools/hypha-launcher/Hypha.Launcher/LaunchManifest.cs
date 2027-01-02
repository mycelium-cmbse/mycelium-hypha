// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Launcher
{
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// <c>bin/hypha-launch.json</c>, beside the launcher in a client package: which <c>hypha</c> it starts.
    /// </summary>
    /// <remarks>
    /// Every package format (the Claude plugin, an Agent Plugin, a Gemini extension) ships the same
    /// <c>bin/</c>, so the launcher reads its version from there rather than from one client's manifest.
    /// The launcher and the <c>hypha</c> it starts come from the same release; nothing else is agreed
    /// between them. The SHA-256 of each archive is pinned here, in the package's reviewed and tagged
    /// commit, so the launcher checks a download against what the package was released with rather than
    /// against anything the release itself says.
    /// </remarks>
    /// <param name="HyphaVersion">The <c>hypha</c> version to start, the <c>tools-v</c> release it is downloaded from.</param>
    /// <param name="Sha256">
    /// The SHA-256 of each <c>hypha-&lt;version&gt;-&lt;rid&gt;.zip</c> of that release, as hexadecimal, by runtime
    /// identifier such as <c>win-x64</c>; <c>null</c> when the manifest pins none.
    /// </param>
    /// <param name="Image">
    /// The container image of that release, named by its digest; <c>null</c> when the release has none.
    /// </param>
    public sealed record LaunchManifest(
        [property: JsonPropertyName("hyphaVersion")] string? HyphaVersion,
        [property: JsonPropertyName("sha256")] Dictionary<string, string>? Sha256 = null,
        [property: JsonPropertyName("image")] string? Image = null)
    {
        /// <summary>The manifest's file name.</summary>
        public const string FileName = "hypha-launch.json";
    }
}
