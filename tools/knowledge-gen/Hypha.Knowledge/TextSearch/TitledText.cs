// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.TextSearch
{
    /// <summary>A text as it is read, before it is put into a <see cref="TextIndex"/>.</summary>
    /// <param name="Title">What it is about; its words count for more than those of the text.</param>
    /// <param name="Text">The text.</param>
    public sealed record TitledText(string Title, string Text);
}
