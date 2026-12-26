// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using Hypha.Knowledge.TextSearch;

    /// <summary>Takes from a clause the text that shows best why a search found it.</summary>
    /// <remarks>Implementations must be safe to call from several threads at once.</remarks>
    public interface ISpecificationExcerpter
    {
        /// <summary>The part of a text that shows what was looked for.</summary>
        /// <param name="text">The clause's text, its white space collapsed.</param>
        /// <param name="query">What was looked for.</param>
        /// <returns>The excerpt, in whole words, with <c>...</c> where the text goes on.</returns>
        /// <exception cref="System.ArgumentNullException">
        /// <paramref name="text"/> or <paramref name="query"/> is <c>null</c>.
        /// </exception>
        string Of(string text, TextQuery query);
    }
}
