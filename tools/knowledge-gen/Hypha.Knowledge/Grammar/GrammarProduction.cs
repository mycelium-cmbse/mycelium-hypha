// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Grammar
{
    /// <summary>One production in <c>grammar.json</c>.</summary>
    /// <param name="Name">
    /// The production's name. Unique in a textual grammar; the graphical one extends a production by
    /// declaring it again.
    /// </param>
    /// <param name="Clause">The specification clause the grammar says it is defined in, or <c>null</c> when it says none.</param>
    /// <param name="Produces">The metaclass its header declares, or <c>null</c>.</param>
    /// <param name="Text">The production as the grammar writes it, header included, with LF line endings.</param>
    public sealed record GrammarProduction(string Name, string? Clause, string? Produces, string Text);
}
