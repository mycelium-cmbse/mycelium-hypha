// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    /// <summary>One of the two versions a diff compares.</summary>
    /// <param name="Release">The release tag, or the API version.</param>
    /// <param name="Source">
    /// The folder its generated knowledge was read from, relative to the output root, with <c>/</c>
    /// separators: <c>knowledge/2026-05</c> or <c>knowledge/api/2026-04</c>, for example.
    /// </param>
    public sealed record DiffSide(string Release, string Source);
}
