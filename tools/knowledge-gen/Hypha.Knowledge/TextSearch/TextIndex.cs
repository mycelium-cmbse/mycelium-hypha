// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.TextSearch
{
    using System.Collections.Generic;

    /// <summary>
    /// A set of texts, ready to search: the clauses of one specification, or the example models of one
    /// language, and which of them hold each term.
    /// </summary>
    /// <remarks>
    /// Held in memory only, since the specification text may not be distributed and is generated on the
    /// machine that reads it.
    /// </remarks>
    /// <param name="Release">The release the texts belong to.</param>
    /// <param name="Name">What the texts are together, such as the specification <c>kerml</c>.</param>
    /// <param name="Entries">The texts, in the order that settles a tie.</param>
    /// <param name="Postings">The texts that hold each term, in the order of <paramref name="Entries"/>.</param>
    public sealed record TextIndex(
        string Release,
        string Name,
        IReadOnlyList<TextEntry> Entries,
        IReadOnlyDictionary<string, IReadOnlyList<TextPosting>> Postings);
}
