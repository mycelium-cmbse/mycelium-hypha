// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    /// <summary>Reads the example models of a release from their pages.</summary>
    /// <remarks>Implementations must be safe to call from several threads at once.</remarks>
    public interface IExampleReader
    {
        /// <summary>Reads the model on one page.</summary>
        /// <param name="source">The examples.</param>
        /// <param name="name">The page's name, one of the index's own.</param>
        /// <returns>The model, without the page around it.</returns>
        /// <exception cref="System.ArgumentNullException"><paramref name="source"/> is <c>null</c>.</exception>
        /// <exception cref="Lookup.KnowledgeLookupException">
        /// The page is missing, outside its folder, or holds no model.
        /// </exception>
        ExamplePage Read(ExampleSource source, string name);
    }
}
