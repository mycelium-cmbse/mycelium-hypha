// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    /// <summary>Reads the example models of a release into an index of their text.</summary>
    /// <remarks>Implementations must be safe to call from several threads at once.</remarks>
    public interface IExampleIndexBuilder
    {
        /// <summary>Reads every example model.</summary>
        /// <param name="source">The examples.</param>
        /// <returns>The index of the models.</returns>
        /// <exception cref="System.ArgumentNullException"><paramref name="source"/> is <c>null</c>.</exception>
        /// <exception cref="Lookup.KnowledgeLookupException">
        /// A page is missing, outside its folder, or holds no model; the first one in the order of the
        /// languages, then of the page names.
        /// </exception>
        ExampleIndex Build(ExampleSource source);
    }
}
