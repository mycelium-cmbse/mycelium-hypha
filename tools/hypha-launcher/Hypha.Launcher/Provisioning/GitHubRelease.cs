// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Launcher.Provisioning
{
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// The parts of the GitHub Releases API response the launcher reads.
    /// </summary>
    /// <param name="Assets">The files attached to the release.</param>
    public sealed record GitHubRelease(
        [property: JsonPropertyName("assets")] IReadOnlyList<GitHubReleaseAsset>? Assets);

}
