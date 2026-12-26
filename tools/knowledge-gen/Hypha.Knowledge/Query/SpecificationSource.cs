// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System.IO;

    using Hypha.Knowledge.Specification;

    /// <summary>One specification of a release, as a search reads it.</summary>
    /// <param name="Catalog">The specification's <c>index.json</c>, which locates the pages.</param>
    /// <param name="Index">
    /// The index, as <see cref="ISpecificationReader.ReadIndex"/> returned it: the same instance until the
    /// file changes.
    /// </param>
    /// <param name="Document">The specification, as the knowledge keys it, such as <c>kerml</c>.</param>
    /// <param name="Release">The release.</param>
    /// <param name="Regenerate">The command that regenerates the specification text, for the messages.</param>
    public sealed record SpecificationSource(FileInfo Catalog, SpecificationIndex Index, string Document, string Release, string Regenerate);
}
