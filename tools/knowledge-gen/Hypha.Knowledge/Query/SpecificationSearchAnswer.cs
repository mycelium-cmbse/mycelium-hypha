// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>What a specification search found.</summary>
    /// <param name="Hits">The best clauses, best first, no more than were asked for.</param>
    /// <param name="Total">How many clauses were found in all.</param>
    /// <param name="Unmatched">
    /// The words and phrases looked for that no clause searched holds, as they were asked for. The
    /// specification may say it in other words.
    /// </param>
    /// <param name="Ignored">
    /// The symbols and the words too common to search on that were left out, as they were asked for. To look
    /// for one, such as <c>:&gt;&gt;</c>, put it between double quotes.
    /// </param>
    public sealed record SpecificationSearchAnswer(
        IReadOnlyList<SpecificationMatch> Hits, int Total, IReadOnlyList<string> Unmatched, IReadOnlyList<string> Ignored);
}
