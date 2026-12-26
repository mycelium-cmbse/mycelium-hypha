// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.TextSearch
{
    using System.Collections.Generic;

    /// <summary>Every text a search found, best first.</summary>
    /// <param name="Entries">The texts.</param>
    /// <param name="Unmatched">The words and phrases looked for that no text searched holds, as they were asked for.</param>
    public sealed record TextRanking(IReadOnlyList<RankedEntry> Entries, IReadOnlyList<string> Unmatched);
}
