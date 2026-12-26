// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using Hypha.Knowledge.TextSearch;

    /// <summary>Takes from an example model the lines that show best why a search found it.</summary>
    /// <remarks>Implementations must be safe to call from several threads at once.</remarks>
    public interface IExampleExcerpter
    {
        /// <summary>The lines of a model that show what was looked for.</summary>
        /// <param name="page">The model.</param>
        /// <param name="query">What was looked for.</param>
        /// <returns>
        /// The stretch of lines that holds the most of it, from the first line that holds some; the start of
        /// the model when only its path does.
        /// </returns>
        /// <exception cref="System.ArgumentNullException">
        /// <paramref name="page"/> or <paramref name="query"/> is <c>null</c>.
        /// </exception>
        ExampleExcerpt Of(ExamplePage page, TextQuery query);
    }
}
