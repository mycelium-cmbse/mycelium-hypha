// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Mcp.Tools
{
    using System;
    using System.ComponentModel;

    using Hypha.Knowledge.Comparison;
    using Hypha.Knowledge.Query;

    using ModelContextProtocol;
    using ModelContextProtocol.Server;

    /// <summary>
    /// The tools about the installed releases themselves: what is installed, and what changed between two.
    /// </summary>
    [McpServerToolType]
    public sealed class ReleaseTools
    {
        /// <summary>Answers the questions.</summary>
        private readonly IKnowledgeQuery query;

        /// <summary>Initializes a new instance of the <see cref="ReleaseTools"/> class.</summary>
        /// <param name="query">Answers the questions.</param>
        /// <exception cref="ArgumentNullException"><paramref name="query"/> is <c>null</c>.</exception>
        public ReleaseTools(IKnowledgeQuery query)
        {
            ArgumentNullException.ThrowIfNull(query);

            this.query = query;
        }

        /// <summary>Lists the installed releases and API versions.</summary>
        /// <returns>The inventory as JSON.</returns>
        /// <exception cref="McpException">A manifest could not be read; the message says why.</exception>
        [McpServerTool(Name = "hypha_release_status", Title = "Release status", ReadOnly = true, Idempotent = true, OpenWorld = false, Destructive = false)]
        [Description(
            "Lists the SysML v2 / KerML releases and Systems Modeling API versions installed on this machine, which "
            + "one answers by default, and which artifacts each has generated (metamodel, textual notation, model "
            + "library, specification text, cross-references). Call it first when unsure what is installed. 'leftOut' "
            + "names releases an earlier client had that were not copied here, being in an older format, and why: "
            + "offer to install each again.")]
        public string ReleaseStatus() =>
            Answer.Of(() => this.query.Releases(), QueryJsonContext.Readable.ReleaseInventory);

        /// <summary>Compares two installed releases, or two installed API versions.</summary>
        /// <param name="from">The older version.</param>
        /// <param name="to">The newer version.</param>
        /// <param name="subject">What to compare.</param>
        /// <param name="area">Only this area of the subject, or <c>null</c> for all of them.</param>
        /// <param name="element">Only what concerns this element, or <c>null</c> for everything.</param>
        /// <param name="limit">The most changes listed for each area.</param>
        /// <param name="offset">How many changes of each area to skip.</param>
        /// <returns>The status of each area, and the changes when an area or element was asked for, as JSON.</returns>
        /// <exception cref="McpException">The versions could not be compared; the message says why.</exception>
        [McpServerTool(Name = "hypha_diff", Title = "Release diff", ReadOnly = true, Idempotent = true, OpenWorld = false, Destructive = false)]
        [Description(
            "States what changed between two installed SysML v2 / KerML releases, or two Systems Modeling API versions. Call it "
            + "first without 'area' or 'element': it then summarises every area of the subject as unchanged, changed (with the "
            + "number of changes of each kind) or not-compared (with the reason, which does not mean that nothing changed). Then "
            + "give 'area' or 'element' to list the changes. 'subjectsNotCompared' names what the answer does not cover. It "
            + "states facts and does not judge whether a change breaks a model. Specification changes name the clauses that "
            + "differ, not their text: read a clause in both releases with hypha_spec before saying what changed.")]
        public string Diff(
            [Description("The older release, such as 2026-02, or API version for the subject 'api'.")] string from,
            [Description("The newer release, such as 2026-05, or API version for the subject 'api'.")] string to,
            [Description(
                "What to compare: 'language' (KerML and SysML), 'transformation' (the SysML v1 to v2 Transformation) or 'api' (the "
                + "Systems Modeling API, whose versions are not releases).")]
            DiffSubject subject = DiffSubject.Language,
            [Description(
                "List the changes in this area. For 'language': metamodel, cross-references, grammar, keywords, library, examples "
                + "or specification. For 'transformation': specification. For 'api': pim, openapi, cross-references or specification.")]
            string? area = null,
            [Description(
                "List only what concerns this element, by its name in either version: a metaclass, a qualified library name such as "
                + "Flows::Message, a production, a keyword, an example or a clause number; for 'api', a type, an operation as Type.operation, a schema or an endpoint.")]
            string? element = null,
            [Description("The most changes listed for each area.")] int limit = 150,
            [Description("How many changes of each area to skip: the 'nextOffset' of an earlier answer, which is there when changes are left.")] int offset = 0) =>
            Answer.Of(() => this.query.Diff(from, to, Name(subject), area, element, offset, limit));

        /// <summary>The name a subject has in the knowledge library.</summary>
        /// <param name="subject">The subject.</param>
        /// <returns>One of <see cref="DiffSubjects.All"/>.</returns>
        private static string Name(DiffSubject subject) => subject switch
        {
            DiffSubject.Transformation => DiffSubjects.Transformation,
            DiffSubject.Api => DiffSubjects.Api,
            _ => DiffSubjects.Language,
        };
    }
}
