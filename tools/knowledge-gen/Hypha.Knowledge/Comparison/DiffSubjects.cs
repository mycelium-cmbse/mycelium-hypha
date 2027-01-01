// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System.Collections.Generic;

    /// <summary>What a diff can compare. One diff compares one subject.</summary>
    public static class DiffSubjects
    {
        /// <summary>KerML and SysML v2, by release. The default.</summary>
        public const string Language = "language";

        /// <summary>The SysML v1 to v2 Transformation (SysML v2 Part 2), by release.</summary>
        public const string Transformation = "transformation";

        /// <summary>The Systems Modeling API and Services, by API version.</summary>
        public const string Api = "api";

        /// <summary>Gets every subject.</summary>
        public static IReadOnlyList<string> All { get; } = [Language, Transformation, Api];
    }
}
