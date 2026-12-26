// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>
    /// The text of one specification, ready to search: its clauses, and which of them hold each term.
    /// Held in memory only, since the specification text may not be distributed and is generated on the
    /// machine that reads it.
    /// </summary>
    /// <param name="Release">The release the specification belongs to.</param>
    /// <param name="Document">The specification, as the knowledge keys it, such as <c>kerml</c>.</param>
    /// <param name="Clauses">The clauses, in the order the specification's index lists them.</param>
    /// <param name="Postings">The clauses that hold each term, in the order of <paramref name="Clauses"/>.</param>
    public sealed record SpecificationTextIndex(
        string Release,
        string Document,
        IReadOnlyList<SpecificationTextClause> Clauses,
        IReadOnlyDictionary<string, IReadOnlyList<SpecificationPosting>> Postings);
}
