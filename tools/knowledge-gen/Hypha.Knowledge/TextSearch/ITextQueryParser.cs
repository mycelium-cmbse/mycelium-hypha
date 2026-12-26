// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.TextSearch
{
    /// <summary>Reads the text a search is asked for into its words and exact phrases.</summary>
    /// <remarks>Implementations must be safe to call from several threads at once.</remarks>
    public interface ITextQueryParser
    {
        /// <summary>Reads the text asked for.</summary>
        /// <param name="text">Words, and exact phrases in double quotes.</param>
        /// <returns>
        /// What to look for. A text without any word to search on, such as <c>is a</c> or <c>{ }</c>, is
        /// one exact phrase.
        /// </returns>
        /// <exception cref="System.ArgumentException">
        /// <paramref name="text"/> is <c>null</c>, empty or white space, or holds nothing but double quotes.
        /// </exception>
        TextQuery Parse(string text);
    }
}
