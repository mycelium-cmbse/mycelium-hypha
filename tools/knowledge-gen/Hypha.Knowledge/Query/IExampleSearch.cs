// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    /// <summary>Searches the text of the example models a release ships, best models first.</summary>
    /// <remarks>
    /// It finds words, not constructs: the models are not parsed. Implementations must be safe to call from
    /// several threads at once.
    /// </remarks>
    public interface IExampleSearch
    {
        /// <summary>Searches the example models of a release for words and exact phrases.</summary>
        /// <param name="text">The words, and the exact phrases in double quotes, which match whole words only.</param>
        /// <param name="source">The examples.</param>
        /// <param name="language">Only models of this language, whatever its case, or <c>null</c> for every one.</param>
        /// <param name="limit">The most models returned.</param>
        /// <returns>The best models, how many were found, what none of them holds, and what was not searched on.</returns>
        /// <exception cref="System.ArgumentException">
        /// <paramref name="text"/> is <c>null</c>, empty or white space, or holds nothing but double quotes.
        /// </exception>
        /// <exception cref="System.ArgumentNullException"><paramref name="source"/> is <c>null</c>.</exception>
        /// <exception cref="Lookup.KnowledgeLookupException">
        /// A page is missing, outside its folder, or holds no model.
        /// </exception>
        ExampleSearchAnswer Search(string text, ExampleSource source, string? language, int limit);
    }
}
