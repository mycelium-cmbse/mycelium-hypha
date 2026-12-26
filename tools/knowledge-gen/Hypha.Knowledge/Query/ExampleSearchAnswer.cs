// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>What a search of the example models found.</summary>
    /// <param name="Hits">The best models, best first.</param>
    /// <param name="Total">How many models were found in all.</param>
    /// <param name="Unmatched">The words and phrases looked for that no model searched holds, as they were asked for.</param>
    /// <param name="Ignored">
    /// The punctuation and the words too common to search on that were left out, as they were asked for,
    /// keywords such as <c>if</c> among them. To look for one, put it between double quotes.
    /// </param>
    public sealed record ExampleSearchAnswer(
        IReadOnlyList<ExampleMatch> Hits, int Total, IReadOnlyList<string> Unmatched, IReadOnlyList<string> Ignored);
}
