// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Launcher
{
    using System;
    using System.ComponentModel;
    using System.Diagnostics;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Ends a started <c>hypha serve</c> that does not answer in time. A container engine can accept a container
    /// and then never run it, and the client would wait for it without learning why.
    /// </summary>
    internal sealed class AnswerWatch : IAsyncDisposable
    {
        /// <summary>It has neither answered nor been given up.</summary>
        private const int Waiting = 0;

        /// <summary>It has answered.</summary>
        private const int HasAnsweredState = 1;

        /// <summary>It has been given up.</summary>
        private const int GivenUpState = 2;

        /// <summary>The started process.</summary>
        private readonly Process process;

        /// <summary>How long it may take; <c>null</c> for as long as it likes.</summary>
        private readonly TimeSpan? patience;

        /// <summary>Ends the wait.</summary>
        private readonly CancellationTokenSource stop = new();

        /// <summary>The wait, or <c>null</c> when it has not begun.</summary>
        private Task? watching;

        /// <summary>One of the three states above; the first change from <see cref="Waiting"/> is final.</summary>
        private int state = Waiting;

        /// <summary>Initializes a new instance of the <see cref="AnswerWatch"/> class.</summary>
        /// <param name="process">The started process.</param>
        /// <param name="patience">How long it may take to answer; <c>null</c> for as long as it likes.</param>
        /// <exception cref="ArgumentNullException"><paramref name="process"/> is <c>null</c>.</exception>
        public AnswerWatch(Process process, TimeSpan? patience)
        {
            ArgumentNullException.ThrowIfNull(process);

            this.process = process;
            this.patience = patience;
        }

        /// <summary>Gets a value indicating whether it has answered.</summary>
        public bool HasAnswered => Volatile.Read(ref this.state) == HasAnsweredState;

        /// <summary>Gets a value indicating whether it took too long and was ended.</summary>
        public bool GaveUp => Volatile.Read(ref this.state) == GivenUpState;

        /// <summary>Starts the clock, when something to answer has been sent; later calls change nothing.</summary>
        public void Begin()
        {
            if (this.patience is { } limit && !this.HasAnswered)
            {
                this.watching ??= this.WatchAsync(limit);
            }
        }

        /// <summary>Notes that it answered, which stops the clock.</summary>
        /// <returns><c>false</c> when it was given up already, so that its answer comes too late.</returns>
        public bool Answered()
        {
            if (Interlocked.CompareExchange(ref this.state, HasAnsweredState, Waiting) == Waiting)
            {
                this.stop.Cancel();
            }

            return this.HasAnswered;
        }

        /// <summary>Stops the clock.</summary>
        /// <returns>A task that completes once the process is no longer used.</returns>
        public async ValueTask DisposeAsync()
        {
            await this.stop.CancelAsync();
            if (this.watching is not null)
            {
                await this.watching;
            }

            this.stop.Dispose();
        }

        /// <summary>Waits, and ends the process when it has not answered by then.</summary>
        /// <param name="limit">How long to wait.</param>
        /// <returns>A task that completes once it has answered or was ended; it never throws.</returns>
        private async Task WatchAsync(TimeSpan limit)
        {
            await Task.Delay(limit, this.stop.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

            if (!this.stop.IsCancellationRequested && Interlocked.CompareExchange(ref this.state, GivenUpState, Waiting) == Waiting)
            {
                // Its output closes with it, which is how the session's readers learn of it.
                try
                {
                    this.process.Kill(entireProcessTree: true);
                }
                catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or AggregateException)
                {
                    // It was ending already, or a part of it was.
                }
            }
        }
    }
}
