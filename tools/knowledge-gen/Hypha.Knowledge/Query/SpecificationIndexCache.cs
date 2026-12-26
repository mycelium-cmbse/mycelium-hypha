// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System;
    using System.Runtime.CompilerServices;
    using System.Threading;

    using Hypha.Knowledge.Specification;

    /// <summary>
    /// Keeps the text index of each specification for as long as its <c>index.json</c> stays the same.
    /// </summary>
    /// <remarks>
    /// <see cref="IDocumentCache"/> returns the same <see cref="SpecificationIndex"/> until the file changes,
    /// so the text index is kept with that instance: a regenerated specification gets a new one, and the old
    /// one is collected with the index it was built from. This relies on <c>spec-extract</c> writing
    /// <c>index.json</c> after the pages it lists.
    /// </remarks>
    public sealed class SpecificationIndexCache : ISpecificationIndexCache
    {
        /// <summary>Builds the text indexes.</summary>
        private readonly ISpecificationIndexBuilder builder;

        /// <summary>The text index of each specification, by the instance of its index.</summary>
        private readonly ConditionalWeakTable<SpecificationIndex, Slot> slots = [];

        /// <summary>Initializes a new instance of the <see cref="SpecificationIndexCache"/> class.</summary>
        /// <param name="builder">Builds the text indexes.</param>
        /// <exception cref="ArgumentNullException"><paramref name="builder"/> is <c>null</c>.</exception>
        public SpecificationIndexCache(ISpecificationIndexBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);

            this.builder = builder;
        }

        /// <summary>Returns the text index of a specification, building it when it is not held.</summary>
        /// <remarks>
        /// Searches that ask for the same specification at the same time wait for one build. A build that
        /// fails is not kept, so the next search tries again.
        /// </remarks>
        /// <param name="source">The specification.</param>
        /// <returns>The index of its text.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is <c>null</c>.</exception>
        /// <exception cref="Lookup.KnowledgeLookupException">A page is missing or outside its folder.</exception>
        public SpecificationTextIndex Get(SpecificationSource source)
        {
            ArgumentNullException.ThrowIfNull(source);

            var slot = this.slots.GetValue(source.Index, _ => new Slot());

            lock (slot.Gate)
            {
                return slot.Index ??= this.builder.Build(source);
            }
        }

        /// <summary>The place of one specification's text index.</summary>
        private sealed class Slot
        {
            /// <summary>Gets the lock held while the index is built.</summary>
            public Lock Gate { get; } = new();

            /// <summary>Gets or sets the index, or <c>null</c> until it is built.</summary>
            public SpecificationTextIndex? Index { get; set; }
        }
    }
}
