// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.TextSearch
{
    using System;

    /// <summary>Keeps what was built to search a generated document's texts, until the document changes.</summary>
    /// <remarks>Implementations must be safe to call from several threads at once.</remarks>
    public interface ITextIndexCache
    {
        /// <summary>Returns what is held for a document, building it when nothing is.</summary>
        /// <typeparam name="T">What is built; always the same type for the same document.</typeparam>
        /// <param name="document">
        /// The document, such as a specification's index: the same instance for as long as its file does not
        /// change.
        /// </param>
        /// <param name="build">Builds it. What it throws is thrown on, and nothing is held then.</param>
        /// <returns>What was built.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="document"/> or <paramref name="build"/> is <c>null</c>.
        /// </exception>
        T Get<T>(object document, Func<T> build)
            where T : class;
    }
}
