// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Launcher
{
    using System;
    using System.IO;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// The MCP server the launcher runs itself when it has no <c>hypha</c> to start yet: its one tool,
    /// <c>hypha_status</c>, says why, so the model can tell the user instead of the server silently
    /// failing to start.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Just enough of the protocol for that, written by hand so the launcher stays small and NativeAOT-safe:
    /// <c>initialize</c> (whose <c>instructions</c> carry the reason too), <c>ping</c>, <c>tools/list</c>
    /// and <c>tools/call</c>, one JSON-RPC message per line. Notifications are read and ignored, and any
    /// other request is answered "method not found".
    /// </para>
    /// <para>
    /// It answers in one of two ways. When there is no <c>hypha</c> to start at all, <c>hypha_status</c>
    /// says why and how to fix it. While the first start downloads <c>hypha</c> (<see cref="BootstrapServer"/>),
    /// it says so instead, announces that its tools, resources and prompts can change, and answers the
    /// resource and prompt lists empty, so that the client asks again once the real server has taken over.
    /// </para>
    /// </remarks>
    internal static class FallbackServer
    {
        /// <summary>The name of the protocol's skills extension.</summary>
        private const string SkillsExtension = "io.modelcontextprotocol/skills";

        /// <summary>The one tool's name.</summary>
        public const string ToolName = "hypha_status";

        /// <summary>The protocol version answered when the client asks for none.</summary>
        private const string DefaultProtocolVersion = "2025-06-18";

        /// <summary>Serves until the client closes standard input.</summary>
        /// <param name="input">The client's messages, one per line.</param>
        /// <param name="output">Where the answers go, one per line.</param>
        /// <param name="failure">Why there is no <c>hypha</c> to start, and how to fix it.</param>
        /// <param name="version">The launcher's version, reported as the server's.</param>
        /// <param name="cancellationToken">Stops the server.</param>
        /// <returns>A task that completes once the client has gone.</returns>
        /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
        public static async Task RunAsync(TextReader input, TextWriter output, string failure, string version, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(output);
            ArgumentNullException.ThrowIfNull(failure);
            ArgumentNullException.ThrowIfNull(version);

            while (await input.ReadLineAsync(cancellationToken) is { } line)
            {
                if (Answer(line, failure, version) is { } answer)
                {
                    await output.WriteAsync(answer.ToJsonString() + "\n");
                    await output.FlushAsync(cancellationToken);
                }
            }
        }

        /// <summary>The answer to one message, or <c>null</c> for a notification or a line that is not one.</summary>
        /// <param name="line">The message.</param>
        /// <param name="failure">Why there is no <c>hypha</c>, or, while <paramref name="settingUp"/>, how far its download is.</param>
        /// <param name="version">The <c>hypha</c> version, reported as the server's.</param>
        /// <param name="settingUp">Whether <c>hypha</c> is being downloaded, rather than missing for good.</param>
        /// <param name="offersSkills">Whether <c>hypha serve</c> will offer its skills, which is announced while setting up.</param>
        /// <returns>The answer, or <c>null</c>.</returns>
        public static JsonObject? Answer(string line, string failure, string version, bool settingUp = false, bool offersSkills = false)
        {
            JsonObject? request;
            try
            {
                request = JsonNode.Parse(line) as JsonObject;
            }
            catch (JsonException)
            {
                return Error(null, -32700, "Parse error");
            }

            // A notification has no id and gets no answer.
            if (request is null || !request.TryGetPropertyValue("id", out var id) || id is null)
            {
                return null;
            }

            var method = request["method"]?.GetValueKind() == JsonValueKind.String ? request["method"]!.GetValue<string>() : null;
            var parameters = request["params"] as JsonObject;

            return method switch
            {
                "initialize" => Result(id, new JsonObject
                {
                    ["protocolVersion"] = parameters?["protocolVersion"]?.GetValueKind() == JsonValueKind.String
                        ? parameters["protocolVersion"]!.DeepClone()
                        : DefaultProtocolVersion,
                    ["capabilities"] = Capabilities(settingUp, offersSkills),
                    ["serverInfo"] = new JsonObject { ["name"] = "hypha", ["version"] = version },
                    ["instructions"] = settingUp
                        ? $"hypha is starting for the first time: {failure} Its SysML v2 and KerML tools, resources and prompts appear as "
                          + $"soon as it is ready; until then {ToolName} says how far it is."
                        : $"hypha could not start, so its tools are not available. Call {ToolName} for why, and tell the user: {failure}",
                }),
                "ping" => Result(id, new JsonObject()),
                "resources/list" when settingUp => Result(id, new JsonObject { ["resources"] = new JsonArray() }),
                "resources/templates/list" when settingUp => Result(id, new JsonObject { ["resourceTemplates"] = new JsonArray() }),
                "prompts/list" when settingUp => Result(id, new JsonObject { ["prompts"] = new JsonArray() }),
                "tools/list" => Result(id, new JsonObject
                {
                    ["tools"] = new JsonArray(new JsonObject
                    {
                        ["name"] = ToolName,
                        ["title"] = "hypha status",
                        ["description"] = settingUp
                            ? "Says how far the first start of the hypha SysML v2 / KerML server is. Its other tools appear once it is ready."
                            : "Says why the hypha SysML v2 / KerML server could not start, and how to fix it. Call it, and tell the user what it says.",
                        ["inputSchema"] = new JsonObject { ["type"] = "object", ["properties"] = new JsonObject() },
                        ["annotations"] = new JsonObject { ["readOnlyHint"] = true, ["openWorldHint"] = false },
                    }),
                }),
                "tools/call" when parameters?["name"]?.GetValueKind() == JsonValueKind.String
                                  && parameters["name"]!.GetValue<string>() == ToolName => Result(id, new JsonObject
                {
                    ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = settingUp ? failure : $"hypha could not start: {failure}" }),
                    ["isError"] = false,
                }),
                "tools/call" => Error(id, -32602, settingUp ? $"hypha is not ready yet; {ToolName} says how far it is." : $"Unknown tool; the only one is {ToolName}."),
                _ => Error(id, -32601, settingUp ? $"hypha is not ready yet; {ToolName} says how far it is." : $"Method not found: hypha could not start, and only {ToolName} answers."),
            };
        }

        /// <summary>What the server can do: while setting up, what <c>hypha serve</c> will be able to.</summary>
        /// <param name="settingUp">Whether <c>hypha</c> is still being set up.</param>
        /// <param name="offersSkills">Whether <c>hypha serve</c> will offer its skills.</param>
        /// <returns>The capabilities.</returns>
        private static JsonObject Capabilities(bool settingUp, bool offersSkills)
        {
            if (!settingUp)
            {
                return new JsonObject { ["tools"] = new JsonObject() };
            }

            var capabilities = new JsonObject
            {
                ["tools"] = new JsonObject { ["listChanged"] = true },
                ["resources"] = new JsonObject { ["listChanged"] = true },
                ["prompts"] = new JsonObject { ["listChanged"] = true },
            };

            if (offersSkills)
            {
                capabilities["extensions"] = new JsonObject { [SkillsExtension] = new JsonObject() };
            }

            return capabilities;
        }

        /// <summary>A successful answer.</summary>
        /// <param name="id">The request's id.</param>
        /// <param name="result">The result.</param>
        /// <returns>The answer.</returns>
        private static JsonObject Result(JsonNode id, JsonObject result) =>
            new() { ["jsonrpc"] = "2.0", ["id"] = id.DeepClone(), ["result"] = result };

        /// <summary>An error answer.</summary>
        /// <param name="id">The request's id, or <c>null</c> when it could not be read.</param>
        /// <param name="code">The JSON-RPC error code.</param>
        /// <param name="message">What went wrong.</param>
        /// <returns>The answer.</returns>
        private static JsonObject Error(JsonNode? id, int code, string message) =>
            new() { ["jsonrpc"] = "2.0", ["id"] = id?.DeepClone(), ["error"] = new JsonObject { ["code"] = code, ["message"] = message } };
    }
}
