// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>One word of a text, with the terms a specification search knows it by.</summary>
    /// <param name="Text">The word as it is written.</param>
    /// <param name="Index">Where the word starts in the text.</param>
    /// <param name="Terms">
    /// The term of the whole word first, then, for a camelCase name such as <c>FeatureChainExpression</c>,
    /// the terms of its parts. Never empty.
    /// </param>
    public sealed record SpecificationWord(string Text, int Index, IReadOnlyList<string> Terms);
}
