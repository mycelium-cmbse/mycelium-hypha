// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    /// <summary>One line of a model's declarations, without documentation.</summary>
    /// <param name="Key">The line without the whitespace that carries no meaning, which is what is compared.</param>
    /// <param name="Text">The line as the model writes it, without its indentation and documentation.</param>
    internal sealed record ModelLine(string Key, string Text);
}
