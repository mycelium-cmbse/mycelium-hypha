// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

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

            var end = 0;

            while (end < from.Count - start && end < to.Count - start && Same(from[from.Count - 1 - end], to[to.Count - 1 - end]))
            {
                end++;
            }

            // A library file has a few thousand lines at most, and the unchanged ends are left out here already.
            return Walk([.. from.Take(from.Count - end).Skip(start)], [.. to.Take(to.Count - end).Skip(start)]);
        }

        /// <summary>Walks two lists of lines side by side, following their longest common run.</summary>
        /// <param name="older">The older lines.</param>
        /// <param name="newer">The newer lines.</param>
        /// <returns>The texts of the lines that are not part of the run, per side and in order.</returns>
        private static (IReadOnlyList<string> Removed, IReadOnlyList<string> Added) Walk(List<ModelLine> older, List<ModelLine> newer)
        {
            var common = CommonRuns(older, newer);
            var removed = new List<string>();
            var added = new List<string>();
            var (i, j) = (0, 0);

            while (i < older.Count && j < newer.Count)
            {
                if (Same(older[i], newer[j]))
                {
                    i++;
                    j++;
                }
                else if (common[i + 1, j] >= common[i, j + 1])
                {
                    removed.Add(older[i++].Text);
                }
                else
                {
                    added.Add(newer[j++].Text);
                }
            }

            removed.AddRange(older.Skip(i).Select(line => line.Text));
            added.AddRange(newer.Skip(j).Select(line => line.Text));

            return (removed, added);
        }

        /// <summary>The length of the longest common run of lines from each pair of positions onwards.</summary>
        /// <param name="older">The older lines.</param>
        /// <param name="newer">The newer lines.</param>
        /// <returns>The lengths, by the position in each list, with a final row and column of zeros.</returns>
        private static int[,] CommonRuns(List<ModelLine> older, List<ModelLine> newer)
        {
            var common = new int[older.Count + 1, newer.Count + 1];

            for (var i = older.Count - 1; i >= 0; i--)
            {
                for (var j = newer.Count - 1; j >= 0; j--)
                {
                    common[i, j] = Same(older[i], newer[j])
                        ? common[i + 1, j + 1] + 1
                        : Math.Max(common[i + 1, j], common[i, j + 1]);
                }
            }

            return common;
        }

        /// <summary>Whether two lines are the same but for whitespace.</summary>
        /// <param name="from">The older line.</param>
        /// <param name="to">The newer line.</param>
        /// <returns><c>true</c> when their keys are equal.</returns>
        private static bool Same(ModelLine from, ModelLine to) => string.Equals(from.Key, to.Key, StringComparison.Ordinal);
    }
}
