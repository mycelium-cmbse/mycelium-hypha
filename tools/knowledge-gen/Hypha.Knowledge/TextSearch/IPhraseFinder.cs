// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.TextSearch
{
    using System.Collections.Generic;

    /// <summary>Finds an exact phrase in a text.</summary>
    /// <remarks>Implementations must be safe to call from several threads at once.</remarks>
    public interface IPhraseFinder
    {
        /// <summary>Where a text contains a phrase, ignoring case.</summary>
        /// <param name="text">The text, its white space collapsed.</param>
        /// <param name="phrase">The phrase, with single spaces.</param>
        /// <param name="match">Whether the phrase may be part of a longer word.</param>
        /// <returns>Where each occurrence starts, in order; none overlaps another.</returns>
        /// <exception cref="System.ArgumentNullException"><paramref name="text"/> is <c>null</c>.</exception>
        /// <exception cref="System.ArgumentException"><paramref name="phrase"/> is <c>null</c> or empty.</exception>
        IReadOnlyList<int> Find(string text, string phrase, PhraseMatch match);
    }
}
