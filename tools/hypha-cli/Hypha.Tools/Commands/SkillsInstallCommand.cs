// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Tools.Commands
{
    using System;
    using System.Collections.Generic;
    using System.CommandLine;
    using System.IO;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;

    using Hypha.Knowledge.Layout;
    using Hypha.Mcp.Skills;

    using Spectre.Console;

    /// <summary>
    /// <c>hypha skills install</c>: writes the skills into the folder an AI client reads skills from, one folder each.
    /// </summary>
    /// <remarks>
    /// Running it again updates them. Each skill it writes ends in a comment with the hash of its text, and it
    /// replaces a skill only when that is there and still right: other packages have skills of the same name
    /// (<c>metamodel-lookup</c>), a user may have written one about hypha, or changed one of hypha's. It checks
    /// that for every skill before it writes the first.
    /// </remarks>
    public sealed class SkillsInstallCommand : Command
    {
        /// <summary>The folder the skills go into.</summary>
        public static readonly Option<DirectoryInfo> To =
            new("--to")
            {
                Description = "The folder the client reads skills from, such as .agents/skills in your home folder; each skill gets a folder of its own in it.",
                Required = true,
            };

        /// <summary>What the last line of an installed skill starts with; the SHA-256 of the text before it follows.</summary>
        private const string MarkerStart = "<!-- Written by hypha skills install, which replaces it unless it was changed. SHA-256: ";

        /// <summary>What the last line of an installed skill ends with.</summary>
        private const string MarkerEnd = " -->\n";

        /// <summary>Initializes a new instance of the <see cref="SkillsInstallCommand"/> class.</summary>
        public SkillsInstallCommand()
            : base("install", "Write hypha's skills into the folder an AI client reads skills from, or update them there")
        {
            this.Options.Add(To);
        }

        /// <summary>Runs the <see cref="SkillsInstallCommand"/>.</summary>
        public sealed class Handler
        {
            /// <summary>The skills to write.</summary>
            private readonly IReadOnlyList<HyphaSkill> skills;

            /// <summary>Initializes a new instance of the <see cref="Handler"/> class.</summary>
            /// <param name="skills">The skills to write.</param>
            /// <exception cref="ArgumentNullException"><paramref name="skills"/> is <c>null</c>.</exception>
            public Handler(IReadOnlyList<HyphaSkill> skills)
            {
                ArgumentNullException.ThrowIfNull(skills);

                this.skills = skills;
            }

            /// <summary>Writes the skills and says what it wrote.</summary>
            /// <param name="parseResult">The parsed command line.</param>
            /// <returns>0 once they are written; 1 when the folder holds a skill of the same name that it did not write, or that was changed since, or cannot be written.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="parseResult"/> is <c>null</c>.</exception>
            public int Invoke(ParseResult parseResult)
            {
                ArgumentNullException.ThrowIfNull(parseResult);

                var folder = parseResult.GetValue(To)!;

                try
                {
                    var foreign = this.skills
                        .Select(skill => FileOf(folder, skill))
                        .Where(file => file.Exists && !IsOwn(File.ReadAllText(file.FullName)))
                        .ToList();

                    if (foreign.Count > 0)
                    {
                        foreach (var file in foreign)
                        {
                            AnsiConsole.MarkupLine($"[red]{Markup.Escape(file.FullName)} is not a skill this command wrote, or was changed since.[/]");
                        }

                        AnsiConsole.MarkupLine("Nothing was written. Move it away, or choose another folder with --to.");

                        return 1;
                    }

                    foreach (var skill in this.skills)
                    {
                        ReaderSafeFile.WriteAllText(FileOf(folder, skill).FullName, Mark(skill.Text));
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    AnsiConsole.MarkupLine($"[red]The skills could not be written: {Markup.Escape(exception.Message)}[/]");

                    return 1;
                }

                AnsiConsole.MarkupLine(
                    $"Wrote {this.skills.Count} skills to [bold]{Markup.Escape(folder.FullName)}[/]: "
                    + $"{Markup.Escape(string.Join(", ", this.skills.Select(skill => skill.Name)))}.");

                return 0;
            }

            /// <summary>Adds the line that says who wrote a skill.</summary>
            /// <param name="text">The skill's text.</param>
            /// <returns>The text to write.</returns>
            private static string Mark(string text) =>
                $"{text}{MarkerStart}{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))}{MarkerEnd}";

            /// <summary>Whether a skill is one this command wrote, unchanged since.</summary>
            /// <param name="installed">The text of the skill that is there.</param>
            /// <returns><c>true</c> when it can be replaced without losing anything.</returns>
            private static bool IsOwn(string installed)
            {
                // Git or an editor may have changed the line endings, which is no change to the skill.
                var text = installed.Replace("\r\n", "\n", StringComparison.Ordinal);
                var marker = text.LastIndexOf(MarkerStart, StringComparison.Ordinal);

                return marker >= 0 && text == Mark(text[..marker]);
            }

            /// <summary>Where a skill goes.</summary>
            /// <param name="folder">The client's skills folder.</param>
            /// <param name="skill">The skill.</param>
            /// <returns>The skill's <c>SKILL.md</c>.</returns>
            private static FileInfo FileOf(DirectoryInfo folder, HyphaSkill skill) =>
                new(Path.Combine(folder.FullName, skill.Name, HyphaSkill.FileName));
        }
    }
}
