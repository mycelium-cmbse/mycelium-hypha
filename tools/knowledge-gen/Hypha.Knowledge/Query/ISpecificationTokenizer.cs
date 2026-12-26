// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>
    /// Cuts text into the words a specification search compares, the same way for a clause and for what
    /// is looked for in it.
    /// </summary>
    /// <remarks>Implementations must be safe to call from several threads at once.</remarks>
    public interface ISpecificationTokenizer
    {
        /// <summary>The words of a text, in the order it has them.</summary>
        /// <param name="text">The text.</param>
        /// <returns>
        /// The words that say something, the operators of the textual notation among them; words as common as
        /// <c>the</c> and punctuation are left out.
        /// </returns>
        /// <exception cref="System.ArgumentNullException"><paramref name="text"/> is <c>null</c>.</exception>
        IReadOnlyList<SpecificationWord> Words(string text);

        /// <summary>The text with every run of white space, line breaks included, made one space.</summary>
        /// <param name="text">The text.</param>
        /// <returns>The collapsed, trimmed text.</returns>
        /// <exception cref="System.ArgumentNullException"><paramref name="text"/> is <c>null</c>.</exception>
        string Collapse(string text);
    }
}
