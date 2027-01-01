// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System;

    using Hypha.Knowledge.Lookup;
    using Hypha.Knowledge.Query;

    /// <summary>States what changed between two installed releases, or two installed API versions.</summary>
    public interface IVersionDiffer
    {
        /// <summary>
        /// Compares two versions. Without an <paramref name="area"/> or an <paramref name="element"/> the
        /// answer is a summary: the status of every area of the subject, with the number of changes of each
        /// kind. With either, it also lists the changes.
        /// </summary>
        /// <param name="from">The older version.</param>
        /// <param name="to">The newer version.</param>
        /// <param name="subject">What to compare, one of <see cref="DiffSubjects.All"/>, or <c>null</c> for <see cref="DiffSubjects.Language"/>.</param>
        /// <param name="area">Only this area of the subject, or <c>null</c> for all of them.</param>
        /// <param name="element">
        /// Only what concerns this element, by its name in either version, or <c>null</c> for everything.
        /// </param>
        /// <param name="offset">How many changes of each area to skip, which is a <see cref="DiffArea.NextOffset"/> of an earlier answer.</param>
        /// <param name="limit">The most changes listed for each area, or <c>null</c> for all of them.</param>
        /// <returns>
        /// The diff, grounded as <see cref="CrossReferences.Provenance.Derived"/> on <paramref name="to"/>.
        /// <c>null</c> when <paramref name="element"/> is in neither version, in any of the areas; when one
        /// of them could not be compared, the areas are returned instead, since it may be there.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="from"/> or <paramref name="to"/> is <c>null</c>, empty or white space;
        /// <paramref name="element"/> is empty or white space; <paramref name="subject"/> is not a subject,
        /// or does not have <paramref name="area"/>.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="offset"/> is negative, or <paramref name="limit"/> is less than 1.
        /// </exception>
        /// <exception cref="KnowledgeLookupException">Either version is not installed.</exception>
        QueryResult<VersionDiff> Diff(string from, string to, string? subject = null, string? area = null, string? element = null, int offset = 0, int? limit = null);
    }
}
