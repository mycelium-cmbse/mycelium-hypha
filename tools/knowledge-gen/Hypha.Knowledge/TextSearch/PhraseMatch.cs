// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.TextSearch
{
    /// <summary>Where in a text an exact phrase counts as found.</summary>
    public enum PhraseMatch
    {
        /// <summary>Anywhere, also inside a longer word: <c>typed by</c> is in <c>untyped by</c>.</summary>
        Anywhere,

        /// <summary>
        /// Only as whole words and operators: <c>for</c> is not in <c>force</c>, nor <c>:&gt;</c> in
        /// <c>:&gt;&gt;</c>.
        /// </summary>
        WholeWords,
    }
}
