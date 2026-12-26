// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    /// <summary>Reads the pages of a specification into an index of its text.</summary>
    /// <remarks>Implementations must be safe to call from several threads at once.</remarks>
    public interface ISpecificationIndexBuilder
    {
        /// <summary>Reads every clause of a specification.</summary>
        /// <param name="source">The specification.</param>
        /// <returns>The index of its text.</returns>
        /// <exception cref="System.ArgumentNullException"><paramref name="source"/> is <c>null</c>.</exception>
        /// <exception cref="Lookup.KnowledgeLookupException">
        /// A page is missing or outside its folder; the first one in the order of the specification's index.
        /// </exception>
        SpecificationTextIndex Build(SpecificationSource source);
    }
}
