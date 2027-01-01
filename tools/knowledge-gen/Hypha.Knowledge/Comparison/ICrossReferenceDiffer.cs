// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System;
    using System.Collections.Generic;

    using Hypha.Knowledge.CrossReferences;

    /// <summary>
    /// Compares two <c>cross-references.json</c> documents edge by edge, for the release diff.
    /// </summary>
    /// <remarks>
    /// An element that only one release has is one change, added or removed: its edges follow from it and are
    /// not listed. An element renamed between the releases is compared under
    /// both of its names. Implementations must be safe to call from several threads at once.
    /// </remarks>
    public interface ICrossReferenceDiffer
    {
        /// <summary>The elements only one document has, and every change to the edges of the ones in both.</summary>
        /// <param name="from">The older document.</param>
        /// <param name="to">The newer document.</param>
        /// <param name="renames">
        /// The elements renamed between the releases, older name to newer name, as the metamodel diff
        /// found them.
        /// </param>
        /// <returns>The changes, sorted by element, element kind, facet, edge, kind and then field.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="from"/>, <paramref name="to"/> or <paramref name="renames"/> is <c>null</c>.
        /// </exception>
        IReadOnlyList<VersionChange> Compare(
            CrossReferenceDocument from, CrossReferenceDocument to, IReadOnlyDictionary<string, string> renames);
    }
}
