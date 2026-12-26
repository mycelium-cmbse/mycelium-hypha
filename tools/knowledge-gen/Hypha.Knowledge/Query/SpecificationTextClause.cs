// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    /// <summary>One clause of a <see cref="SpecificationTextIndex"/>.</summary>
    /// <param name="Number">The clause number, as the specification's index writes it.</param>
    /// <param name="Title">The clause title.</param>
    /// <param name="Text">The clause's text, its white space collapsed.</param>
    /// <param name="Length">How many terms the clause counts for, those of its title included.</param>
    public sealed record SpecificationTextClause(string Number, string Title, string Text, int Length);
}
