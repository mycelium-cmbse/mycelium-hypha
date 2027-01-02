// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Mcp.Skills
{
    /// <summary>One of hypha's skills: a <c>SKILL.md</c> that tells an AI client how to answer with hypha's tools.</summary>
    /// <param name="Name">The skill's name, which is also the name of the folder a client expects it in.</param>
    /// <param name="Text">The whole <c>SKILL.md</c>, front matter included, with LF line endings.</param>
    public sealed record HyphaSkill(string Name, string Text)
    {
        /// <summary>The name of the file every skill consists of.</summary>
        public const string FileName = "SKILL.md";
    }
}
