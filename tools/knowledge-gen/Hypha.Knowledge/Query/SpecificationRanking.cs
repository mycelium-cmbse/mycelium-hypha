// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>Every clause a specification search found, best first.</summary>
    /// <param name="Clauses">The clauses.</param>
    /// <param name="Unmatched">The words and phrases looked for that no clause searched holds, as they were asked for.</param>
    public sealed record SpecificationRanking(IReadOnlyList<SpecificationRankedClause> Clauses, IReadOnlyList<string> Unmatched);
}
