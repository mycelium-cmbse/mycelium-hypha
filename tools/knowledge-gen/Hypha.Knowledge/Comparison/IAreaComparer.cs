// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Comparison
{
    using System;

    using Hypha.Knowledge.Lookup;

    /// <summary>
    /// Compares one area of a subject, such as the grammar of the language, between two versions.
    /// </summary>
    /// <remarks>
    /// Registered as a collection: a diff runs the comparers of its subject by <see cref="Order"/>, so an
    /// area is added by registering its comparer. Implementations read generated files only, and must be
    /// safe to call from several threads at once.
    /// </remarks>
    public interface IAreaComparer
    {
        /// <summary>Gets the subject the area belongs to: one of <see cref="DiffSubjects.All"/>.</summary>
        string Subject { get; }

        /// <summary>Gets the area's name, unique within its subject.</summary>
        string Area { get; }

        /// <summary>Gets the area's place in the answer, lowest first.</summary>
        int Order { get; }

        /// <summary>Gets the generated file or folder compared, relative to a version's knowledge folder, with <c>/</c> separators.</summary>
        string Source { get; }

        /// <summary>Compares the area between two installed versions.</summary>
        /// <param name="from">The older version.</param>
        /// <param name="to">The newer version.</param>
        /// <returns>The changes.</returns>
        /// <exception cref="ArgumentException"><paramref name="from"/> or <paramref name="to"/> is <c>null</c>, empty or white space.</exception>
        /// <exception cref="KnowledgeLookupException">
        /// The area cannot be compared: a version has not generated it, its documents are invalid, or the
        /// two were written in different schema versions. The message says why and how to fix it.
        /// </exception>
        AreaComparison Compare(string from, string to);
    }
}
