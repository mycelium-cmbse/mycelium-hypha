// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Grammar
{
    using System.Collections.Generic;

    /// <summary>
    /// The whole of <c>knowledge/&lt;tag&gt;/textual-notation/grammar.json</c>: every production of the
    /// release's grammars with its text, for a program to read. The <c>grammar-*.md</c> pages beside it
    /// hold the same productions for a reader.
    /// </summary>
    /// <param name="SchemaVersion">The version of the JSON's shape; see <see cref="CurrentSchemaVersion"/>.</param>
    /// <param name="Tag">The release the grammars were read from.</param>
    /// <param name="Grammars">
    /// The productions of each grammar in the order the grammar declares them, keyed by <see cref="Kerml"/>,
    /// <see cref="Sysml"/> or <see cref="Graphical"/>. A grammar the release does not ship is left out.
    /// </param>
    public sealed record GrammarDocument(
        string SchemaVersion,
        string Tag,
        IReadOnlyDictionary<string, IReadOnlyList<GrammarProduction>> Grammars)
    {
        /// <summary>The version of the JSON's shape.</summary>
        public const string CurrentSchemaVersion = "1.0.0";

        /// <summary>The file's name inside a release's textual-notation folder.</summary>
        public const string FileName = "grammar.json";

        /// <summary>The key of the KerML textual grammar.</summary>
        public const string Kerml = "kerml";

        /// <summary>The key of the SysML textual grammar.</summary>
        public const string Sysml = "sysml";

        /// <summary>The key of the SysML graphical grammar.</summary>
        public const string Graphical = "graphical";
    }
}
