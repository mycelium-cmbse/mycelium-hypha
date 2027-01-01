// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// What a diff found in one area of its subject, such as the grammar or the model library. A property
    /// that is <c>null</c> is left out of the JSON, which keeps a long list of changes short.
    /// </summary>
    /// <param name="Area">The area's name.</param>
    /// <param name="Status">
    /// <see cref="Unchanged"/>, <see cref="Changed"/>, <see cref="NotCompared"/> or, when one element was
    /// asked for and neither version has it in this area, <see cref="NotFound"/>.
    /// </param>
    /// <param name="Source">
    /// The generated file or folder compared, relative to the folder of each side:
    /// <c>metamodel/metamodel.json</c>, for example.
    /// </param>
    /// <param name="Reason">Why the area was not compared and how to fix it; <c>null</c> otherwise.</param>
    /// <param name="Note">What the comparison leaves out, when it leaves out something; <c>null</c> otherwise.</param>
    /// <param name="Counts">The number of changes of each kind, for an area that <see cref="Changed"/>; <c>null</c> otherwise.</param>
    /// <param name="Changes">
    /// The changes, when an area or an element was asked for; <c>null</c> in a summary, which has only the
    /// <paramref name="Counts"/>, and for an area that was not compared.
    /// </param>
    /// <param name="NextOffset">
    /// The offset to ask for the changes that did not fit within the limit; <c>null</c> when none are left.
    /// The <paramref name="Counts"/> are of all changes.
    /// </param>
    public sealed record DiffArea(
        string Area,
        string Status,
        string Source,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Reason = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Note = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyDictionary<string, int>? Counts = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<VersionChange>? Changes = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? NextOffset = null)
    {
        /// <summary>The <see cref="Status"/> of an area that was compared and holds no change.</summary>
        public const string Unchanged = "unchanged";

        /// <summary>The <see cref="Status"/> of an area that holds changes.</summary>
        public const string Changed = "changed";

        /// <summary>The <see cref="Status"/> of an area that could not be compared, which does not mean that nothing changed.</summary>
        public const string NotCompared = "not-compared";

        /// <summary>The <see cref="Status"/> of an area in which neither version has the element asked for.</summary>
        public const string NotFound = "not-found";
    }
}
