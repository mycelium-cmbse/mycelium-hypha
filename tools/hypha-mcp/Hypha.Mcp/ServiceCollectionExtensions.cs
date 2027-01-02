// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Mcp
{
    using System;
    using System.Linq;
    using System.Reflection;

    using Hypha.Mcp.Prompts;
    using Hypha.Mcp.Resources;
    using Hypha.Mcp.Skills;
    using Hypha.Mcp.Tools;

    using Microsoft.Extensions.DependencyInjection;

    using ModelContextProtocol.Extensions.Skills;
    using ModelContextProtocol.Protocol;

    /// <summary>
    /// Registers the hypha MCP server: its identity, its <see cref="ServerInstructions"/> and its tools.
    /// </summary>
    public static class ServiceCollectionExtensions
    {
        /// <summary>The name the server reports to a client.</summary>
        public const string ServerName = "hypha";

        /// <summary>
        /// Adds the hypha MCP server and every one of its tools.
        /// </summary>
        /// <remarks>
        /// The tools read through <c>IKnowledgeQuery</c>, <c>IApiQuery</c> and <c>IKnowledgeLookup</c>,
        /// so the caller registers the knowledge services too (<c>AddHyphaKnowledge</c>). The transport is
        /// left to the caller as well: <c>hypha serve</c> adds the standard input and output one, and a
        /// test can add its own.
        /// </remarks>
        /// <param name="services">The services to add to.</param>
        /// <param name="serveSkills">
        /// Whether the server offers <see cref="HyphaSkills"/> to a client that reads skills from a server;
        /// <c>false</c> when the client has them already.
        /// </param>
        /// <returns>The server builder, so the caller can add a transport.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="services"/> is <c>null</c>.</exception>
        public static IMcpServerBuilder AddHyphaMcp(this IServiceCollection services, bool serveSkills = true)
        {
            ArgumentNullException.ThrowIfNull(services);

            var version = typeof(ServiceCollectionExtensions).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                ?? typeof(ServiceCollectionExtensions).Assembly.GetName().Version?.ToString()
                ?? "0.0.0";

            var builder = services
                .AddMcpServer(options =>
                {
                    options.ServerInfo = new Implementation
                    {
                        Name = ServerName,
                        Title = "hypha: OMG SysML v2 and KerML knowledge",
                        Version = version,
                    };
                    options.ServerInstructions = ServerInstructions.Text;
                })
                .WithTools<ReleaseTools>()
                .WithTools<MetamodelTools>()
                .WithTools<SyntaxTools>()
                .WithTools<SpecificationTools>()
                .WithTools<ExampleTools>()
                .WithTools<LookupTools>()
                .WithTools<ApiTools>()
                .WithTools<ReleaseChangeTools>()
                .WithTools<UpstreamTools>()
                .WithResources<KnowledgeResources>()
                .WithPrompts<KnowledgePrompts>()
                .WithRequestFilters(filters => filters
                    .AddGetPromptFilter(PromptArguments.RequireArguments)
                    .AddCallToolFilter(ToolRefusals.AsToolErrors));

#pragma warning disable MCPEXP005 // The protocol's Skills extension is final, the SDK's support for it is not: only this call depends on it.
            return serveSkills
                ? builder.WithSkillPackages(HyphaSkills.All.Select(skill =>
                    McpServerSkillPackage.Create([McpServerSkillFile.FromText(HyphaSkill.FileName, skill.Text, "text/markdown")])))
                : builder;
#pragma warning restore MCPEXP005
        }
    }
}
