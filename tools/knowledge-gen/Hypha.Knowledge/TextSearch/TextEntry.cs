// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.TextSearch
{
    /// <summary>One text of a <see cref="TextIndex"/>, such as a clause.</summary>
    /// <param name="Key">What names the text among the others, such as a clause number.</param>
    /// <param name="Title">The title.</param>
    /// <param name="Text">The text, its white space collapsed.</param>
    /// <param name="Length">How many terms the text counts for, those of its title included.</param>
    public sealed record TextEntry(string Key, string Title, string Text, int Length);
}
