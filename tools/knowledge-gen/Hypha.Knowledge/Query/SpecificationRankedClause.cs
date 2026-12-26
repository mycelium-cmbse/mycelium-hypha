// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>One clause a specification search found.</summary>
    /// <param name="Index">The specification the clause belongs to.</param>
    /// <param name="Clause">The clause.</param>
    /// <param name="Matched">The words and phrases looked for that the clause holds, as they were asked for.</param>
    public sealed record SpecificationRankedClause(SpecificationTextIndex Index, SpecificationTextClause Clause, IReadOnlyList<string> Matched);
}
