// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Mcp.Skills
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;

    /// <summary>
    /// The skills hypha carries: the ones in the repository's <c>skills/</c> folder, embedded in this assembly,
    /// so that every <c>hypha</c> has the skills of its own version wherever it runs.
    /// </summary>
    /// <remarks>
    /// The server offers them to a client that reads skills from a server, and <c>hypha skills install</c> writes
    /// them into the folder of a client that does not.
    /// </remarks>
    public static class HyphaSkills
    {
        /// <summary>The environment variable that turns the server's skills off.</summary>
        /// <remarks>
        /// The launcher sets it for a client package that carries the skills itself, whose user would otherwise
        /// see each of them twice.
        /// </remarks>
        public const string Variable = "HYPHA_SKILLS";

        /// <summary>The value of <see cref="Variable"/> that turns the server's skills off.</summary>
        public const string Off = "off";

        /// <summary>What the name of every embedded skill starts with.</summary>
        private const string ResourcePrefix = "skills/";

        /// <summary>The skills, read once.</summary>
        private static readonly Lazy<IReadOnlyList<HyphaSkill>> Loaded = new(Load);

        /// <summary>Gets every skill, ordered by name.</summary>
        public static IReadOnlyList<HyphaSkill> All => Loaded.Value;

        /// <summary>Whether the server offers the skills to its client.</summary>
        /// <param name="getEnvironmentVariable">Reads an environment variable.</param>
        /// <returns><c>false</c> when <see cref="Variable"/> is <see cref="Off"/>, otherwise <c>true</c>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="getEnvironmentVariable"/> is <c>null</c>.</exception>
        public static bool AreServed(Func<string, string?> getEnvironmentVariable)
        {
            ArgumentNullException.ThrowIfNull(getEnvironmentVariable);

            return !string.Equals(getEnvironmentVariable(Variable)?.Trim(), Off, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Reads the embedded skills.</summary>
        /// <returns>The skills, ordered by name.</returns>
        private static IReadOnlyList<HyphaSkill> Load()
        {
            var assembly = typeof(HyphaSkills).Assembly;

            return assembly.GetManifestResourceNames()
                .Where(resource => resource.StartsWith(ResourcePrefix, StringComparison.Ordinal))
                .Order(StringComparer.Ordinal)
                .Select(resource =>
                {
                    using var reader = new StreamReader(assembly.GetManifestResourceStream(resource)!, Encoding.UTF8);

                    // A checkout on Windows may have CRLF line endings; a skill is the same whatever built hypha.
                    return new HyphaSkill(
                        resource[ResourcePrefix.Length..],
                        reader.ReadToEnd().Replace("\r\n", "\n", StringComparison.Ordinal));
                })
                .ToList();
        }
    }
}
