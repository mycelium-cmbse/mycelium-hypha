// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>One clause a specification search found.</summary>
    /// <param name="Address">The clause, to read in full or cite.</param>
    /// <param name="Title">The clause title.</param>
    /// <param name="Matched">
    /// The words and phrases looked for that the clause holds, as they were asked for; a clause that holds
    /// only some of them may be about something else.
    /// </param>
    /// <param name="Excerpt">
    /// The text that shows best what was found, with its white space collapsed, to judge whether the clause
    /// is the one wanted; read the clause itself before quoting it.
    /// </param>
    public sealed record SpecificationMatch(HyphaAddress Address, string Title, IReadOnlyList<string> Matched, string Excerpt);
}
