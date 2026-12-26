// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.TextSearch
{
    using System;
    using System.Collections.Frozen;
    using System.Collections.Generic;

    /// <summary>Finds an exact phrase in a text by comparing characters, ignoring case.</summary>
    public sealed class PhraseFinder : IPhraseFinder
    {
        /// <summary>
        /// The characters that stand next to each other in an operator of the textual notation, such as
        /// <c>:&gt;&gt;</c>, <c>!==</c> and <c>**</c>. Two operators written without a space between them,
        /// such as the <c>:~</c> of <c>port p:~P</c>, are not one.
        /// </summary>
        private static readonly FrozenSet<(char Left, char Right)> OperatorPairs = FrozenSet.ToFrozenSet(
        [
            (':', ':'), (':', '>'), ('>', '>'), (':', '='), ('=', '='), ('!', '='), ('<', '='), ('>', '='),
            ('=', '>'), ('-', '>'), ('.', '.'), ('.', '?'), ('?', '?'), ('@', '@'), ('*', '*'),
        ]);

        /// <summary>Where a text contains a phrase, ignoring case.</summary>
        /// <param name="text">The text, its white space collapsed.</param>
        /// <param name="phrase">The phrase, with single spaces.</param>
        /// <param name="match">Whether the phrase may be part of a longer word.</param>
        /// <returns>Where each occurrence starts, in order; none overlaps another.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="text"/> is <c>null</c>.</exception>
        /// <exception cref="ArgumentException"><paramref name="phrase"/> is <c>null</c> or empty.</exception>
        public IReadOnlyList<int> Find(string text, string phrase, PhraseMatch match)
        {
            ArgumentNullException.ThrowIfNull(text);
            ArgumentException.ThrowIfNullOrEmpty(phrase);

            var found = new List<int>();
            var at = text.IndexOf(phrase, StringComparison.OrdinalIgnoreCase);

            while (at >= 0)
            {
                var end = at + phrase.Length;
                var counts = match == PhraseMatch.Anywhere
                    || ((at == 0 || !Joined(text[at - 1], text[at])) && (end == text.Length || !Joined(text[end - 1], text[end])));

                if (counts)
                {
                    found.Add(at);
                }

                at = text.IndexOf(phrase, counts ? end : at + 1, StringComparison.OrdinalIgnoreCase);
            }

            return found;
        }

        /// <summary>Whether two characters next to each other are part of one word or one operator.</summary>
        /// <param name="left">The first character.</param>
        /// <param name="right">The character after it.</param>
        /// <returns>Whether nothing ends between them.</returns>
        private static bool Joined(char left, char right) =>
            (IsWord(left) && IsWord(right)) || OperatorPairs.Contains((left, right));

        /// <summary>Whether a character is part of a word.</summary>
        /// <param name="character">The character.</param>
        /// <returns>Whether it is a letter, a digit or an underscore.</returns>
        private static bool IsWord(char character) => char.IsLetterOrDigit(character) || character == '_';
    }
}
