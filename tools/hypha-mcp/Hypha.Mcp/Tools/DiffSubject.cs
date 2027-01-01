// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Mcp.Tools
{
    using System.Text.Json.Serialization;

    /// <summary>What <c>hypha_diff</c> compares. One call compares one subject.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<DiffSubject>))]
    public enum DiffSubject
    {
        /// <summary>KerML and SysML v2, between two releases.</summary>
        [JsonStringEnumMemberName("language")]
        Language,

        /// <summary>The SysML v1 to v2 Transformation, between two releases.</summary>
        [JsonStringEnumMemberName("transformation")]
        Transformation,

        /// <summary>The Systems Modeling API and Services, between two API versions.</summary>
        [JsonStringEnumMemberName("api")]
        Api,
    }
}
