// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>What a specification search looks for.</summary>
    /// <param name="Words">
    /// The words, each once. A clause need not hold them all; the more it holds, and the rarer they are,
    /// the higher it ranks.
    /// </param>
    /// <param name="Phrases">
    /// The exact phrases, each once and with single spaces. Every clause found contains all of them,
    /// whatever their case.
    /// </param>
    /// <param name="Ignored">
    /// The punctuation and the words too common to search on that were left out, each once, as they were
    /// asked for. Between double quotes they are part of a phrase, and not left out.
    /// </param>
    public sealed record SpecificationSearchQuery(
        IReadOnlyList<SpecificationWord> Words, IReadOnlyList<string> Phrases, IReadOnlyList<string> Ignored);
}
