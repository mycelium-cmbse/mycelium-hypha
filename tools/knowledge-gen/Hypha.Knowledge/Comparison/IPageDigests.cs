// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Digests of the texts an index lists, such as the clauses of a specification, so that two versions'
    /// texts are compared without holding them in memory.
    /// </summary>
    /// <remarks>Implementations must be safe to call from several threads at once.</remarks>
    public interface IPageDigests
    {
        /// <summary>The digest of every text of an index, computed once for as long as the index is held.</summary>
        /// <param name="index">The index the texts belong to, as the document cache holds it.</param>
        /// <param name="keys">What identifies each text in the index.</param>
        /// <param name="read">Reads one text, as it is to be compared. Called from several threads at once.</param>
        /// <returns>The digest of each text, by its key.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="index"/>, <paramref name="keys"/> or <paramref name="read"/> is <c>null</c>.</exception>
        IReadOnlyDictionary<string, string> Of(object index, IReadOnlyCollection<string> keys, Func<string, string> read);
    }
}
