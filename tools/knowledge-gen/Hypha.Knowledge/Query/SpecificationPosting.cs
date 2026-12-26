// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    /// <summary>One clause that holds a term.</summary>
    /// <param name="Clause">The clause, by its place in <see cref="SpecificationTextIndex.Clauses"/>.</param>
    /// <param name="Count">How many times the clause holds the term.</param>
    public readonly record struct SpecificationPosting(int Clause, int Count);
}
