// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System;

    /// <summary>Finds the model in a generated page: the one fenced block of an example or a library page.</summary>
    internal static class ModelPage
    {
        /// <summary>The fence that closes the block; the one that opens it also names the language.</summary>
        private const string Fence = "```";

        /// <summary>The lines of the model a page holds.</summary>
        /// <param name="page">The page's text.</param>
        /// <returns>
        /// The one-based number of the model's first line in the page, and its lines; <c>null</c> when the
        /// page holds no model.
        /// </returns>
        public static ExamplePage? Lines(string page)
        {
            var lines = page.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

            // The last fence closes the block, since a comment of the model may hold one of its own.
            var open = Array.FindIndex(lines, line => line.StartsWith(Fence, StringComparison.Ordinal));
            var close = Array.FindLastIndex(lines, line => string.Equals(line, Fence, StringComparison.Ordinal));

            return open >= 0 && close > open ? new ExamplePage(open + 2, lines[(open + 1)..close]) : null;
        }
    }
}
