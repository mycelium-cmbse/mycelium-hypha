// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Mcp.Tools
{
    using System;
    using System.ComponentModel;

    using Hypha.Knowledge.Query;

    using ModelContextProtocol;
    using ModelContextProtocol.Server;

    /// <summary>The tool that searches the example models a release ships.</summary>
    [McpServerToolType]
    public sealed class ExampleTools
    {
        /// <summary>Answers the search.</summary>
        private readonly IKnowledgeQuery query;

        /// <summary>Initializes a new instance of the <see cref="ExampleTools"/> class.</summary>
        /// <param name="query">Answers the search.</param>
        /// <exception cref="ArgumentNullException"><paramref name="query"/> is <c>null</c>.</exception>
        public ExampleTools(IKnowledgeQuery query)
        {
            ArgumentNullException.ThrowIfNull(query);

            this.query = query;
        }

        /// <summary>Searches the example models for words and exact phrases, best models first.</summary>
        /// <param name="text">The words to look for, and exact phrases in double quotes.</param>
        /// <param name="language">Only models of this language, or <c>null</c> for both.</param>
        /// <param name="limit">The most models returned.</param>
        /// <param name="tag">The release; the default release when <c>null</c>.</param>
        /// <returns>The models, with their grounding, as JSON.</returns>
        /// <exception cref="McpException">The search could not be run; the message says why.</exception>
        [McpServerTool(Name = "hypha_search_examples", Title = "Search example models", ReadOnly = true, Idempotent = true, OpenWorld = false, Destructive = false)]
        [Description(
            "Finds the example SysML v2 and KerML models a release ships that show a subject or a construct, by the words of "
            + "their text, comments and path, best first. Use it before writing a model, or to see how something is written. A "
            + "model need not hold every word; put double quotes around a phrase it or its path must contain, which matches whole words and "
            + "operators. Each hit has a hypha:// address, its upstream 'source', what it 'matched', and an 'excerpt' copied "
            + "from the model, starting at 'line': pass the address's name and that line to hypha_lookup (kind 'examples') to "
            + "read on. 'unmatched' names the words no model holds. 'ignored' names the punctuation and common words not "
            + "searched on, keywords such as if and for among them: put one in double quotes to look for it. It finds words, "
            + "and does not parse the models.")]
        public string SearchExamples(
            [Description("The words to look for, such as: state transition guard effect. Notation helps: transition accept :>>. An exact phrase stands in double quotes, such as: \"part def\".")] string text,
            [Description("Only models of this language: kerml or sysml.")]string? language = null,
            [Description("The most models returned, from 1 to 200.")] int limit = 10,
            [Description("The installed release to answer from, such as 2026-05. The default release when omitted.")] string? tag = null) =>
            Answer.Of(() => this.query.SearchExamples(text, language, limit, tag));
    }
}
