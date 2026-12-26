// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>Searches the text of specifications.</summary>
    /// <remarks>Implementations must be safe to call from several threads at once.</remarks>
    public interface ISpecificationSearch
    {
        /// <summary>Searches specifications for words and exact phrases.</summary>
        /// <param name="text">The words, and the exact phrases in double quotes.</param>
        /// <param name="sources">The specifications, in the order that settles a tie.</param>
        /// <param name="limit">The most clauses returned.</param>
        /// <returns>The best clauses, how many were found, what none of them holds, and what was not searched on.</returns>
        /// <exception cref="System.ArgumentException">
        /// <paramref name="text"/> is <c>null</c>, empty or white space, or holds nothing but double quotes.
        /// </exception>
        /// <exception cref="System.ArgumentNullException"><paramref name="sources"/> is <c>null</c>.</exception>
        /// <exception cref="Lookup.KnowledgeLookupException">A page is missing or outside its folder.</exception>
        SpecificationSearchAnswer Search(string text, IReadOnlyList<SpecificationSource> sources, int limit);
    }
}
