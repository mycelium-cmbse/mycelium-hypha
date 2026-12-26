// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System.Collections.Generic;

    using Hypha.Knowledge.TextSearch;

    /// <summary>The example models of a release, ready to search.</summary>
    /// <param name="Languages">
    /// The texts of each language's models, KerML before SysML, named as the examples index names the
    /// language and keyed by page name.
    /// </param>
    /// <param name="Pages">The model of each page, by page name.</param>
    public sealed record ExampleIndex(IReadOnlyList<TextIndex> Languages, IReadOnlyDictionary<string, ExamplePage> Pages);
}
