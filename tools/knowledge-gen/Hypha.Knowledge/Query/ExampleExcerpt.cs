// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    /// <summary>The part of an example model that shows why a search found it.</summary>
    /// <param name="Line">The line of the page it starts at, counted from 1.</param>
    /// <param name="Text">The lines, copied as they are.</param>
    public sealed record ExampleExcerpt(int Line, string Text);
}
