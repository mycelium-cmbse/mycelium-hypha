// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Tools.Commands
{
    using System.CommandLine;

    /// <summary>
    /// <c>hypha skills</c>: the skills this <c>hypha</c> carries, for a client that reads them from a folder.
    /// </summary>
    public sealed class SkillsCommand : Command
    {
        /// <summary>Initializes a new instance of the <see cref="SkillsCommand"/> class.</summary>
        public SkillsCommand()
            : base("skills", "The skills that tell an AI client how to use hypha, for a client that reads them from a folder")
        {
        }
    }
}
