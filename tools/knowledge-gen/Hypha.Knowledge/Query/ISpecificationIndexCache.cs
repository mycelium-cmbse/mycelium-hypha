// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    /// <summary>Keeps the text index of each specification searched, until the specification changes.</summary>
    /// <remarks>Implementations must be safe to call from several threads at once.</remarks>
    public interface ISpecificationIndexCache
    {
        /// <summary>Returns the text index of a specification, building it when it is not held.</summary>
        /// <param name="source">The specification.</param>
        /// <returns>The index of its text.</returns>
        /// <exception cref="System.ArgumentNullException"><paramref name="source"/> is <c>null</c>.</exception>
        /// <exception cref="Lookup.KnowledgeLookupException">A page is missing or outside its folder.</exception>
        SpecificationTextIndex Get(SpecificationSource source);
    }
}
