// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System.IO;

    using Hypha.Knowledge.TextualNotation;

    /// <summary>The example models of a release, as a search reads them.</summary>
    /// <param name="Folder">The folder of the pages.</param>
    /// <param name="Document">
    /// The index of the pages, as the <see cref="IDocumentCache"/> returned it: the same instance until the
    /// file changes.
    /// </param>
    /// <param name="Release">The release.</param>
    /// <param name="Regenerate">The command that regenerates the pages, for the messages.</param>
    public sealed record ExampleSource(DirectoryInfo Folder, ExampleDocument Document, string Release, string Regenerate);
}
