// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.TextSearch
{
    using System;
    using System.Runtime.CompilerServices;
    using System.Threading;

    /// <summary>
    /// Keeps what was built for as long as the document it was built from is in use: a document that is
    /// read again after its file changed is another instance, and gets an index of its own.
    /// </summary>
    public sealed class TextIndexCache : ITextIndexCache
    {
        /// <summary>What was built for each document, by the instance of the document.</summary>
        private readonly ConditionalWeakTable<object, Slot> slots = [];

        /// <summary>Returns what is held for a document, building it when nothing is.</summary>
        /// <remarks>
        /// Searches that ask for the same document at the same time wait for one build. A build that fails
        /// is not kept, so the next search tries again.
        /// </remarks>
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
        public T Get<T>(object document, Func<T> build)
            where T : class
        {
            ArgumentNullException.ThrowIfNull(document);
            ArgumentNullException.ThrowIfNull(build);

            var slot = this.slots.GetValue(document, _ => new Slot());

            lock (slot.Gate)
            {
                slot.Built ??= build();

                return (T)slot.Built;
            }
        }

        /// <summary>The place of what was built for one document.</summary>
        private sealed class Slot
        {
            /// <summary>Gets the lock held while it is built.</summary>
            public Lock Gate { get; } = new();

            /// <summary>Gets or sets what was built, or <c>null</c> until it is.</summary>
            public object? Built { get; set; }
        }
    }
}
