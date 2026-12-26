// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.TextSearch
{
    using System.Collections.Generic;

    /// <summary>Finds the texts that hold what a search looks for, and puts the best first.</summary>
    /// <remarks>Implementations must be safe to call from several threads at once.</remarks>
    public interface ITextRanker
    {
        /// <summary>Ranks the texts of one or more indexes together.</summary>
        /// <param name="indexes">The indexes searched, in the order that settles a tie.</param>
        /// <param name="query">What to look for.</param>
        /// <param name="phrases">Whether a phrase may be part of a longer word.</param>
        /// <param name="inTitles">
        /// Whether a phrase is looked for in the titles too, where it counts as much more as a word does; not
        /// for texts that repeat their title.
        /// </param>
        /// <returns>
        /// Every text that holds all the phrases and, when there are none, at least one of the words, a
        /// camelCase name whole or in all its parts; texts that rank the same are in the order of the
        /// indexes, then of their entries.
        /// </returns>
        /// <exception cref="System.ArgumentNullException">
        /// <paramref name="indexes"/> or <paramref name="query"/> is <c>null</c>.
        /// </exception>
        TextRanking Rank(IReadOnlyList<TextIndex> indexes, TextQuery query, PhraseMatch phrases, bool inTitles);
    }
}
