// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System.Collections.Generic;

    /// <summary>What changed between two installed releases, or two installed API versions.</summary>
    /// <param name="Subject">What was compared: one of <see cref="DiffSubjects.All"/>.</param>
    /// <param name="SubjectsNotCompared">
    /// The other subjects, which this answer says nothing about: each needs a comparison of its own.
    /// </param>
    /// <param name="From">The older version, compared from.</param>
    /// <param name="To">The newer version, compared to.</param>
    /// <param name="Areas">The areas compared, in a fixed order: every area of the subject, or the one asked for.</param>
    public sealed record VersionDiff(
        string Subject,
        IReadOnlyList<string> SubjectsNotCompared,
        DiffSide From,
        DiffSide To,
        IReadOnlyList<DiffArea> Areas);
}
