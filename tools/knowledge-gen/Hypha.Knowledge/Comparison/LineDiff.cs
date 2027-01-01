// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System;
    using System.Collections.Generic;

    /// <summary>Finds the lines that only one of two models has, keeping the longest common run of the others.</summary>
    internal static class LineDiff
    {
        /// <summary>Compares two lists of lines by their keys.</summary>
        /// <param name="from">The older lines.</param>
        /// <param name="to">The newer lines.</param>
        /// <returns>The texts of the lines only the older model has and only the newer one has, each in the order of the model.</returns>
        public static (IReadOnlyList<string> Removed, IReadOnlyList<string> Added) Compare(
            IReadOnlyList<ModelLine> from, IReadOnlyList<ModelLine> to)
        {
            var start = 0;

            while (start < from.Count && start < to.Count && Same(from[start], to[start]))
            {
                start++;
            }

            var fromEnd = from.Count;
            var toEnd = to.Count;

            while (fromEnd > start && toEnd > start && Same(from[fromEnd - 1], to[toEnd - 1]))
            {
                fromEnd--;
                toEnd--;
            }

            // common[i, j] is the length of the longest common run of lines from i and j onwards. A library
            // file has a few thousand lines at most, and the unchanged ends are left out already.
            var common = new int[fromEnd - start + 1, toEnd - start + 1];

            for (var i = fromEnd - start - 1; i >= 0; i--)
            {
                for (var j = toEnd - start - 1; j >= 0; j--)
                {
                    common[i, j] = Same(from[start + i], to[start + j])
                        ? common[i + 1, j + 1] + 1
                        : Math.Max(common[i + 1, j], common[i, j + 1]);
                }
            }

            var removed = new List<string>();
            var added = new List<string>();
            var (older, newer) = (start, start);

            while (older < fromEnd || newer < toEnd)
            {
                if (older < fromEnd && newer < toEnd && Same(from[older], to[newer]))
                {
                    older++;
                    newer++;
                }
                else if (newer == toEnd || (older < fromEnd && common[older - start + 1, newer - start] >= common[older - start, newer - start + 1]))
                {
                    removed.Add(from[older++].Text);
                }
                else
                {
                    added.Add(to[newer++].Text);
                }
            }

            return (removed, added);
        }

        /// <summary>Whether two lines are the same but for whitespace.</summary>
        /// <param name="from">The older line.</param>
        /// <param name="to">The newer line.</param>
        /// <returns><c>true</c> when their keys are equal.</returns>
        private static bool Same(ModelLine from, ModelLine to) => string.Equals(from.Key, to.Key, StringComparison.Ordinal);
    }
}
