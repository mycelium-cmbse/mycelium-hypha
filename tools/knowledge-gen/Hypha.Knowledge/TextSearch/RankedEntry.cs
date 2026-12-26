// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.TextSearch
{
    using System.Collections.Generic;

    /// <summary>One text a search found.</summary>
    /// <param name="Index">The index the text belongs to.</param>
    /// <param name="Entry">The text.</param>
    /// <param name="Matched">The words and phrases looked for that the text holds, as they were asked for.</param>
    public sealed record RankedEntry(TextIndex Index, TextEntry Entry, IReadOnlyList<string> Matched);
}
