// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System;
    using System.Collections.Generic;

    /// <summary>What an <see cref="IAreaComparer"/> found between two versions.</summary>
    /// <param name="Changes">Every change, in a fixed order.</param>
    /// <param name="Select">
    /// The changes that concern one element, by its name in either version; <c>null</c> when neither
    /// version has the element in this area.
    /// </param>
    /// <param name="Note">What the comparison leaves out, or <c>null</c> when it leaves out nothing.</param>
    public sealed record AreaComparison(
        IReadOnlyList<VersionChange> Changes,
        Func<string, IReadOnlyList<VersionChange>?> Select,
        string? Note = null);
}
