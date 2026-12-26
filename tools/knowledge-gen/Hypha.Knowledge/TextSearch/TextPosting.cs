// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.TextSearch
{
    /// <summary>One text that holds a term.</summary>
    /// <param name="Entry">The text, by its place in <see cref="TextIndex.Entries"/>.</param>
    /// <param name="Count">How many times the text holds the term.</param>
    public readonly record struct TextPosting(int Entry, int Count);
}
