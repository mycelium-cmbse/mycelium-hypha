// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>One example model a search found.</summary>
    /// <param name="Address">The address of the model's page.</param>
    /// <param name="Name">The model's own name, such as <c>Camera</c>.</param>
    /// <param name="Language"><c>KerML</c> or <c>SysML</c>.</param>
    /// <param name="Source">The model's upstream path, which says who wrote it and often what it shows.</param>
    /// <param name="Matched">
    /// The words and phrases looked for that the model or its path holds, as they were asked for.
    /// </param>
    /// <param name="Line">
    /// The line of the page the excerpt starts at, counted from 1, as <see cref="Lookup.LookupRequest"/>
    /// counts its start line.
    /// </param>
    /// <param name="Excerpt">Lines of the model, copied as they are.</param>
    public sealed record ExampleMatch(
        HyphaAddress Address,
        string Name,
        string Language,
        string Source,
        IReadOnlyList<string> Matched,
        int Line,
        string Excerpt);
}
