// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Launcher
{
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Diagnostics;
    using System.IO;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Serves the client while the first start downloads <c>hypha</c>, then hands the session over to
    /// <c>hypha serve</c>, so the client neither waits for the download nor has to reconnect.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A client gives a server a limited time to answer <c>initialize</c>, and a first download of <c>hypha</c>
    /// can take longer. So this answers at once, as <see cref="FallbackServer"/> does while setting up, and
    /// downloads meanwhile. Once <c>hypha</c> is there it starts <c>hypha serve</c>, replays the client's
    /// <c>initialize</c> to it (under an id of its own, whose answer the client never sees), tells the
    /// client that the tools, resources and prompts changed, and from then on passes every line through
    /// unchanged, both ways.
    /// </para>
    /// <para>
    /// A <c>hypha</c> that is ready within <see cref="BootstrapOptions.Grace"/> of the client's first message
    /// takes the whole session, so that the client gets its own <c>initialize</c> answer. Otherwise the launcher's
    /// answer announces the skills too, when <c>hypha serve</c> will offer them. The protocol has no message that
    /// says that the skills changed, so a request about them is held until <c>hypha serve</c> can answer it.
    /// </para>
    /// <para>
    /// When the download fails, or the started <c>hypha serve</c> ends before it has answered anything, it goes
    /// on answering as <see cref="FallbackServer"/> does when there is no <c>hypha</c>, with the reason. That
    /// second case is mostly a container engine that starts but refuses the container. A container that does not
    /// answer within <see cref="BootstrapOptions.ContainerPatience"/> is ended, and counts as one that ended
    /// itself. The session's <c>instructions</c> stay the ones given at
    /// <c>initialize</c>; a client that reads them anew reconnects and gets the real server's.
    /// </para>
    /// </remarks>
    internal static class BootstrapServer
    {
        /// <summary>The id the replayed <c>initialize</c> goes to <c>hypha serve</c> under; its answer is dropped.</summary>
        public const string ReplayId = "hypha-launch-initialize";

        /// <summary>What the methods of the protocol's skills extension start with.</summary>
        private const string SkillsMethods = "skills/";

        /// <summary>How long a <c>hypha serve</c> that has closed its output may take to end.</summary>
        private static readonly TimeSpan EndTimeout = TimeSpan.FromSeconds(10);

        /// <summary>Serves until the client closes standard input.</summary>
        /// <param name="input">The client's messages, one per line.</param>
        /// <param name="output">Where the answers go, one per line.</param>
        /// <param name="download">The download of <c>hypha</c>, already running, or finished when there is nothing to download; it never throws.</param>
        /// <param name="start">Starts <c>hypha serve</c> with its standard input, output and error redirected.</param>
        /// <param name="options">How it serves the client until <c>hypha</c> is there.</param>
        /// <param name="cancellationToken">Stops the server.</param>
        /// <returns><c>hypha serve</c>'s exit code once it has taken over, otherwise 0.</returns>
        /// <exception cref="ArgumentNullException">Any argument is <c>null</c>.</exception>
        public static async Task<int> RunAsync(
            TextReader input,
            TextWriter output,
            Task<LaunchTarget> download,
            Func<LaunchTarget, Process> start,
            BootstrapOptions options,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(output);
            ArgumentNullException.ThrowIfNull(download);
            ArgumentNullException.ThrowIfNull(start);
            ArgumentNullException.ThrowIfNull(options);

            var version = options.Version;
            var status = options.Status;
            var settingUp = true;
            string? initialize = null;
            var initialized = false;
            Task<LaunchTarget>? pending = download;
            var held = new List<string>();
            var read = NextLine(input, cancellationToken);

            if (options.Grace > TimeSpan.Zero && await Task.WhenAny(read, pending) == read)
            {
                await Task.WhenAny(pending, Task.Delay(options.Grace, cancellationToken));
            }

            while (true)
            {
                // A hypha that is there already takes the session before the launcher answers anything itself.
                if (pending is null || (!pending.IsCompleted && await Task.WhenAny(read, pending) == read))
                {
                    if (await read is not { } line)
                    {
                        return 0;
                    }

                    var method = Method(line);
                    switch (method)
                    {
                        case "initialize":
                            initialize = line;
                            break;
                        case "notifications/initialized":
                            initialized = true;
                            break;
                    }

                    if (settingUp && options.OffersSkills && method?.StartsWith(SkillsMethods, StringComparison.Ordinal) == true)
                    {
                        held.Add(line);
                    }
                    else if (FallbackServer.Answer(line, status, version, settingUp, options.OffersSkills) is { } answer)
                    {
                        await Send(output, answer, cancellationToken);
                    }

                    read = NextLine(input, cancellationToken);
                    continue;
                }

                var target = await pending;
                pending = null;
                IReadOnlyList<string> unanswered = held;

                if (target.Executable is not null)
                {
                    var (serve, failure) = Start(start, target);
                    if (serve is not null)
                    {
                        var opening = new Opening(initialize, initialized, held);
                        var session = await HandOverAsync(
                            serve, input, output, read, opening, target.IsContainer ? options.ContainerPatience : null, cancellationToken);
                        if (session.Refusal is null)
                        {
                            return session.ExitCode ?? 0;
                        }

                        (read, unanswered) = (session.Read, [.. held, .. session.Unanswered]);
                        failure = DescribeEnd(target, version, session);
                    }

                    target = LaunchTarget.Missing(failure!, version);
                }

                // No hypha after all: the reason, from now on, and the lists asked for again so the client
                // sees hypha_status as the one tool that is left.
                status = target.Failure ?? "the download failed";
                settingUp = false;
                await Console.Error.WriteLineAsync($"hypha-launch: {status}");

                if (initialize is not null)
                {
                    await Send(output, Notification("notifications/tools/list_changed"), cancellationToken);
                }

                foreach (var line in unanswered)
                {
                    if (FallbackServer.Answer(line, status, version) is { } answer)
                    {
                        await Send(output, answer, cancellationToken);
                    }
                }
            }
        }

        /// <summary>Starts <c>hypha serve</c>, or says why it could not be started.</summary>
        /// <param name="start">Starts it.</param>
        /// <param name="target">The downloaded <c>hypha</c>.</param>
        /// <returns>The process, or <c>null</c> and why.</returns>
        private static (Process? Serve, string? Failure) Start(Func<LaunchTarget, Process> start, LaunchTarget target)
        {
            try
            {
                return (start(target), null);
            }
            catch (Win32Exception exception) when (target.IsContainer)
            {
                return (null, $"{target.Executable!.FullName} could not be started ({exception.Message}). "
                              + "Check that it runs in a terminal, or turn the container setting off.");
            }
            catch (Win32Exception exception)
            {
                return (null, StartFailure.Describe(
                    $"{target.Executable!.FullName} was downloaded but",
                    exception,
                    $"Install hypha {Launch.MinimumVersion} or later yourself and set {Launch.BinVariable} to it.",
                    OperatingSystem.IsWindows()));
            }
        }

        /// <summary>Says why a <c>hypha serve</c> that ended before it answered anything did so.</summary>
        /// <param name="target">What was started.</param>
        /// <param name="version">The <c>hypha</c> version.</param>
        /// <param name="session">How it ended.</param>
        /// <returns>The description.</returns>
        private static string DescribeEnd(LaunchTarget target, string version, Session session)
        {
            var ended = session.ExitCode is null ? "did not start properly" : "ended as it started";
            var what = target.IsContainer
                ? $"the container of hypha {version} {ended}, with {Path.GetFileNameWithoutExtension(target.Executable!.Name)}"
                : $"hypha {version} {ended}";

            var remedy = target.IsContainer
                ? "Check that the container engine is running and can start a container, then restart this server in the client. "
                  + "To run hypha without a container, turn the setting off."
                : $"Restart this server in the client, or install hypha {Launch.MinimumVersion} or later yourself and set {Launch.BinVariable} to it.";

            return session.ExitCode is { } exitCode
                ? $"{what} (exit code {exitCode}): {session.Refusal!.TrimEnd('.')}. {remedy}"
                : $"{what}: {session.Refusal}. {remedy}";
        }

        /// <summary>The method a line names, or <c>null</c> when it names none or is not a message.</summary>
        /// <param name="line">The line.</param>
        /// <returns>The method, or <c>null</c>.</returns>
        private static string? Method(string line)
        {
            try
            {
                return JsonNode.Parse(line) is JsonObject message && message["method"]?.GetValueKind() == JsonValueKind.String
                    ? message["method"]!.GetValue<string>()
                    : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>
        /// Hands the session over to <c>hypha serve</c>: replays <c>initialize</c>, tells the client what changed,
        /// then passes every line through until the client leaves or <c>hypha serve</c> ends.
        /// </summary>
        /// <param name="serve">The started <c>hypha serve</c>.</param>
        /// <param name="input">The client's messages.</param>
        /// <param name="output">Where the answers go.</param>
        /// <param name="read">The client line being read, which goes to <c>hypha serve</c> once it arrives.</param>
        /// <param name="opening">What the client sent before <c>hypha serve</c> was there.</param>
        /// <param name="patience">How long it may take to answer; <c>null</c> for as long as it likes.</param>
        /// <param name="cancellationToken">Stops the server.</param>
        /// <returns>How the session ended.</returns>
        private static async Task<Session> HandOverAsync(
            Process serve,
            TextReader input,
            TextWriter output,
            Task<string?> read,
            Opening opening,
            TimeSpan? patience,
            CancellationToken cancellationToken)
        {
            using (serve)
            {
                await using var watch = new AnswerWatch(serve, patience);
                var toServe = serve.StandardInput;
                var unanswered = new List<string>();
                string? lastError = null;

                // What it writes to standard error still reaches the client's log, and its last line says why it
                // ended when it ends at once.
                serve.ErrorDataReceived += (_, error) =>
                {
                    if (error.Data is not null)
                    {
                        Console.Error.WriteLine(error.Data);
                        lastError = string.IsNullOrWhiteSpace(error.Data) ? lastError : error.Data.Trim();
                    }
                };
                serve.BeginErrorReadLine();

                if (!await ReplayAsync(serve, output, opening, watch, cancellationToken))
                {
                    return await EndedAsync();
                }

                var pump = PumpAsync(serve.StandardOutput, output, watch.Answered, cancellationToken);

                while (!pump.IsCompleted && await Task.WhenAny(read, pump) == read)
                {
                    watch.Begin();
                    if (await read is not { } line)
                    {
                        Close(toServe);
                        await serve.WaitForExitAsync(cancellationToken);
                        await pump;

                        return new Session(serve.ExitCode, null, read, []);
                    }

                    if (!watch.HasAnswered)
                    {
                        unanswered.Add(line);
                    }

                    read = NextLine(input, cancellationToken);
                    if (!await TrySend(toServe, line, cancellationToken))
                    {
                        await pump;
                    }
                }

                await pump;

                return await EndedAsync();

                // hypha serve closed its output, so it is ending: on its own when it has answered before.
                async Task<Session> EndedAsync()
                {
                    await EndAsync(serve, cancellationToken);

                    if (watch.GaveUp)
                    {
                        return new Session(null, $"it did not answer within {patience!.Value.TotalSeconds:0} seconds", read, unanswered);
                    }

                    return new Session(serve.ExitCode, watch.HasAnswered ? null : lastError ?? "it gave no reason", read, unanswered);
                }
            }
        }

        /// <summary>
        /// Sends <c>hypha serve</c> what the client sent before it was there, and tells the client that the lists
        /// changed. Nothing happens when the client has not sent its <c>initialize</c> yet.
        /// </summary>
        /// <param name="serve">The started <c>hypha serve</c>.</param>
        /// <param name="output">The client.</param>
        /// <param name="opening">What the client sent.</param>
        /// <param name="watch">Is told when <c>hypha serve</c> has something to answer, and when it has answered.</param>
        /// <param name="cancellationToken">Stops the server.</param>
        /// <returns><c>false</c> when it ended before it answered.</returns>
        private static async Task<bool> ReplayAsync(
            Process serve,
            TextWriter output,
            Opening opening,
            AnswerWatch watch,
            CancellationToken cancellationToken)
        {
            if (opening.Initialize is null || JsonNode.Parse(opening.Initialize) is not JsonObject replay)
            {
                return true;
            }

            var toServe = serve.StandardInput;
            watch.Begin();
            replay["id"] = ReplayId;
            await TrySend(toServe, replay.ToJsonString(), cancellationToken);

            // Its answer, and anything before it, are for the launcher, not the client.
            string? line;
            do
            {
                line = await serve.StandardOutput.ReadLineAsync(cancellationToken);
            }
            while (line is not null && !IsAnswerTo(line, ReplayId));

            if (line is null || !watch.Answered())
            {
                return false;
            }

            if (opening.Initialized)
            {
                await TrySend(toServe, Notification("notifications/initialized").ToJsonString(), cancellationToken);
            }

            foreach (var request in opening.Held)
            {
                await TrySend(toServe, request, cancellationToken);
            }

            foreach (var changed in new[] { "notifications/tools/list_changed", "notifications/resources/list_changed", "notifications/prompts/list_changed" })
            {
                await Send(output, Notification(changed), cancellationToken);
            }

            return true;
        }

        /// <summary>Waits for a <c>hypha serve</c> that has closed its output, and ends it when it does not end itself.</summary>
        /// <param name="serve">The <c>hypha serve</c>.</param>
        /// <param name="cancellationToken">Stops the server.</param>
        /// <returns>A task that completes once it has ended.</returns>
        private static async Task EndAsync(Process serve, CancellationToken cancellationToken)
        {
            using var patience = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            patience.CancelAfter(EndTimeout);

            try
            {
                await serve.WaitForExitAsync(patience.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                serve.Kill(entireProcessTree: true);
                await serve.WaitForExitAsync(cancellationToken);
            }
        }

        /// <summary>Sends <c>hypha serve</c> a line, unless it has ended.</summary>
        /// <param name="toServe">Its standard input.</param>
        /// <param name="line">The line.</param>
        /// <param name="cancellationToken">Cancels the flush.</param>
        /// <returns><c>false</c> when it no longer reads.</returns>
        private static async Task<bool> TrySend(StreamWriter toServe, string line, CancellationToken cancellationToken)
        {
            try
            {
                await toServe.WriteAsync(line + "\n");
                await toServe.FlushAsync(cancellationToken);

                return true;
            }
            catch (IOException)
            {
                return false;
            }
        }

        /// <summary>Closes <c>hypha serve</c>'s standard input, which ends it, unless it has ended already.</summary>
        /// <param name="toServe">Its standard input.</param>
        private static void Close(StreamWriter toServe)
        {
            try
            {
                toServe.Close();
            }
            catch (IOException)
            {
                // It ended first.
            }
        }

        /// <summary>Whether a line is the answer to the request with an id.</summary>
        /// <param name="line">The line.</param>
        /// <param name="id">The id.</param>
        /// <returns><c>true</c> when it is.</returns>
        private static bool IsAnswerTo(string line, string id)
        {
            try
            {
                return JsonNode.Parse(line) is JsonObject message
                       && message["id"]?.GetValueKind() == JsonValueKind.String
                       && message["id"]!.GetValue<string>() == id;
            }
            catch (JsonException)
            {
                return false;
            }
        }

        /// <summary>Passes every line <c>hypha serve</c> writes on to the client, until it closes its output.</summary>
        /// <param name="fromServe">What <c>hypha serve</c> writes.</param>
        /// <param name="output">The client.</param>
        /// <param name="answered">Called before each line is passed on; a line for which it returns <c>false</c> is dropped.</param>
        /// <param name="cancellationToken">Stops the copy.</param>
        /// <returns>A task that completes once <c>hypha serve</c> has closed its output.</returns>
        private static async Task PumpAsync(TextReader fromServe, TextWriter output, Func<bool> answered, CancellationToken cancellationToken)
        {
            while (await fromServe.ReadLineAsync(cancellationToken) is { } line)
            {
                if (!answered())
                {
                    continue;
                }

                await output.WriteAsync(line + "\n");
                await output.FlushAsync(cancellationToken);
            }
        }

        /// <summary>A notification.</summary>
        /// <param name="method">Its method.</param>
        /// <returns>The notification.</returns>
        private static JsonObject Notification(string method) => new() { ["jsonrpc"] = "2.0", ["method"] = method };

        /// <summary>Starts reading the client's next line.</summary>
        /// <param name="input">The client's messages, one per line.</param>
        /// <param name="cancellationToken">Stops the read.</param>
        /// <returns>
        /// The line, or <c>null</c> once the client closes standard input. A <see cref="Task{TResult}"/>,
        /// not the reader's <see cref="ValueTask{TResult}"/>, because it is raced against the download
        /// and awaited again once it has won.
        /// </returns>
        private static Task<string?> NextLine(TextReader input, CancellationToken cancellationToken) =>
            input.ReadLineAsync(cancellationToken).AsTask();

        /// <summary>Writes one message, as a line, and flushes it.</summary>
        /// <param name="output">Where it goes.</param>
        /// <param name="message">The message.</param>
        /// <param name="cancellationToken">Cancels the flush.</param>
        /// <returns>A task that completes once it is written.</returns>
        private static async Task Send(TextWriter output, JsonObject message, CancellationToken cancellationToken)
        {
            await output.WriteAsync(message.ToJsonString() + "\n");
            await output.FlushAsync(cancellationToken);
        }

        /// <summary>What the client sent before <c>hypha serve</c> was there.</summary>
        /// <param name="Initialize">Its <c>initialize</c>, or <c>null</c> when it has not sent it yet.</param>
        /// <param name="Initialized">Whether it has sent <c>notifications/initialized</c>.</param>
        /// <param name="Held">The requests only <c>hypha serve</c> can answer, in order.</param>
        private sealed record Opening(string? Initialize, bool Initialized, IReadOnlyList<string> Held);

        /// <summary>How a session with <c>hypha serve</c> ended.</summary>
        /// <param name="ExitCode">Its exit code, or <c>null</c> when it was ended because it did not answer.</param>
        /// <param name="Refusal">Why it ended, when it did so before it answered anything; otherwise <c>null</c>.</param>
        /// <param name="Read">The client line being read.</param>
        /// <param name="Unanswered">The client's lines it was sent and never answered, when there is a <paramref name="Refusal"/>.</param>
        private sealed record Session(int? ExitCode, string? Refusal, Task<string?> Read, IReadOnlyList<string> Unanswered);
    }
}
