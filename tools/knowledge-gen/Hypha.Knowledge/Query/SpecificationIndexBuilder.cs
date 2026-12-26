// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Query
{
    using System;
    using System.Linq;

    using Hypha.Knowledge.CrossReferences;
    using Hypha.Knowledge.Grammar;
    using Hypha.Knowledge.TextSearch;

    /// <summary>Reads the clauses of a specification into an index of its text.</summary>
    public sealed class SpecificationIndexBuilder : ISpecificationIndexBuilder
    {
        /// <summary>Reads the clauses.</summary>
        private readonly ISpecificationReader reader;

        /// <summary>Puts the clauses into an index.</summary>
        private readonly ITextIndexBuilder builder;

        /// <summary>Initializes a new instance of the <see cref="SpecificationIndexBuilder"/> class.</summary>
        /// <param name="reader">Reads the clauses.</param>
        /// <param name="builder">Puts the clauses into an index.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="reader"/> or <paramref name="builder"/> is <c>null</c>.
        /// </exception>
        public SpecificationIndexBuilder(ISpecificationReader reader, ITextIndexBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(reader);
            ArgumentNullException.ThrowIfNull(builder);

            this.reader = reader;
            this.builder = builder;
        }

        /// <summary>Reads every clause of a specification.</summary>
        /// <param name="source">The specification.</param>
        /// <returns>The index of its text, the clauses in the order of their numbers.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is <c>null</c>.</exception>
        /// <exception cref="Lookup.KnowledgeLookupException">
        /// A page is missing or outside its folder; the first one in the order of the clause numbers.
        /// </exception>
        public TextIndex Build(SpecificationSource source)
        {
            ArgumentNullException.ThrowIfNull(source);

            return this.builder.Build(
                source.Release,
                source.Document,
                [.. source.Index.Entries.Keys.Order(ClauseNumberComparer.Instance)],
                number =>
                {
                    // Never null: the number is one of this index's own.
                    var clause = this.reader.Read(
                        source.Catalog,
                        source.Index,
                        source.Document,
                        number,
                        source.Release,
                        $"release {source.Release}",
                        source.Regenerate,
                        file => new Grounding(Provenance.Normative, source.Release, file.FullName)).Value!;

                    return new TitledText(clause.Title, clause.Text);
                });
        }
    }
}
