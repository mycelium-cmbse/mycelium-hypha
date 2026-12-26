// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>Finds the clauses that hold what a search looks for, and puts the best first.</summary>
    /// <remarks>Implementations must be safe to call from several threads at once.</remarks>
    public interface ISpecificationRanker
    {
        /// <summary>Ranks the clauses of one or more specifications together.</summary>
        /// <param name="indexes">The specifications searched, in the order that settles a tie.</param>
        /// <param name="query">What to look for.</param>
        /// <returns>
        /// Every clause that contains all the phrases and, when there are none, at least one of the words,
        /// a camelCase name whole or in all its parts; clauses that rank the same are in the order of their specification, then of their number.
        /// </returns>
        /// <exception cref="System.ArgumentNullException">
        /// <paramref name="indexes"/> or <paramref name="query"/> is <c>null</c>.
        /// </exception>
        SpecificationRanking Rank(IReadOnlyList<SpecificationTextIndex> indexes, SpecificationSearchQuery query);
    }
}
