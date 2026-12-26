// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>The model on an example's page.</summary>
    /// <param name="FirstLine">The line of the page the model starts at, counted from 1.</param>
    /// <param name="Lines">The lines of the model, copied as they are.</param>
    public sealed record ExamplePage(int FirstLine, IReadOnlyList<string> Lines);
}
