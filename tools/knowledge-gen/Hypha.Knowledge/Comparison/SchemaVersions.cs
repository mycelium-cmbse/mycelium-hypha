// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System;

    using Hypha.Knowledge.Layout;
    using Hypha.Knowledge.Lookup;

    /// <summary>Checks that two versions' documents have the same shape, so that they can be compared.</summary>
    internal static class SchemaVersions
    {
        /// <summary>Refuses two documents written in different schema versions.</summary>
        /// <param name="axis">Whether the versions are releases or API versions.</param>
        /// <param name="artifact">What the documents hold, for the message.</param>
        /// <param name="from">The older version and its document's schema version.</param>
        /// <param name="to">The newer version and its document's schema version.</param>
        /// <exception cref="KnowledgeLookupException">The schema versions differ.</exception>
        public static void CheckSame(ReleaseAxis axis, string artifact, (string Version, string Schema) from, (string Version, string Schema) to)
        {
            if (!string.Equals(from.Schema, to.Schema, StringComparison.Ordinal))
            {
                throw new KnowledgeLookupException(
                    $"The {artifact} of {from.Version} has schema {from.Schema} and that of {to.Version} has {to.Schema}, "
                    + "so they cannot be compared. Generate both with the same hypha "
                    + $"('{axis.GenerateCommand(from.Version)}' and '{axis.GenerateCommand(to.Version)}').");
            }
        }
    }
}
