// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.TextSearch
{
    using System;
    using System.Collections.Generic;

    /// <summary>Reads texts into an index of them.</summary>
    /// <remarks>Implementations must be safe to call from several threads at once.</remarks>
    public interface ITextIndexBuilder
    {
        /// <summary>Reads every text and counts its terms.</summary>
        /// <param name="release">The release the texts belong to.</param>
        /// <param name="name">What the texts are together, such as the specification <c>kerml</c>.</param>
        /// <param name="keys">What names each text, in the order that settles a tie.</param>
        /// <param name="read">Reads the text of a key; called from several threads at once, once for each key.</param>
        /// <returns>The index.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="release"/>, <paramref name="name"/>, <paramref name="keys"/> or
        /// <paramref name="read"/> is <c>null</c>. What <paramref name="read"/> throws is thrown on: the
        /// first failure in the order of <paramref name="keys"/>.
        /// </exception>
        TextIndex Build(string release, string name, IReadOnlyList<string> keys, Func<string, TitledText> read);
    }
}
