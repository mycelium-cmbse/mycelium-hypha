// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Launcher
{
    using System;

    /// <summary>How <see cref="BootstrapServer"/> serves the client until <c>hypha</c> is there.</summary>
    /// <param name="Version">The <c>hypha</c> version being set up.</param>
    /// <param name="Status">What <c>hypha_status</c> says meanwhile.</param>
    internal sealed record BootstrapOptions(string Version, string Status)
    {
        /// <summary>
        /// Gets how long the client's first message may wait for <c>hypha</c> before the launcher answers it
        /// itself. A <c>hypha</c> that is ready by then gets the whole session, its own <c>initialize</c> included.
        /// </summary>
        public TimeSpan Grace { get; init; } = TimeSpan.Zero;

        /// <summary>Gets how long a container may take to answer before it counts as stalled.</summary>
        /// <remarks>Together with <see cref="Grace"/> it stays below the thirty seconds after which a client gives up on a server.</remarks>
        public TimeSpan ContainerPatience { get; init; } = TimeSpan.FromSeconds(20);

        /// <summary>Gets a value indicating whether <c>hypha serve</c> will offer its skills to the client.</summary>
        public bool OffersSkills { get; init; }
    }
}
