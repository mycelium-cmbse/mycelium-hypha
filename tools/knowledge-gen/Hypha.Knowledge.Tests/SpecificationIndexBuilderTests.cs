// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System.Linq;

    using Hypha.Knowledge.Query;
    using Hypha.Knowledge.TextSearch;

    [TestFixture]
    public class SpecificationIndexBuilderTests
    {
        private QueryFixture fixture = null!;

        private SpecificationReader reader = null!;

        [SetUp]
        public void SetUp()
        {
            this.fixture = new QueryFixture();
            this.reader = new SpecificationReader(this.fixture.Documents);
        }

        [TearDown]
        public void TearDown() => this.fixture.Dispose();

        [Test]
        public void An_index_holds_the_clauses_in_order_and_who_holds_each_term()
        {
            var index = this.Build();

            Assert.Multiple(() =>
            {
                Assert.That(index.Release, Is.EqualTo(QueryFixture.Tag));
                Assert.That(index.Name, Is.EqualTo("sysml2"));
                Assert.That(index.Entries.Select(clause => clause.Key), Is.EqualTo(new[] { "1", "8.3.6.3" }));
                Assert.That(index.Entries[1].Title, Is.EqualTo("PartUsage"));
                Assert.That(index.Entries[1].Text, Is.EqualTo("# 8.3.6.3 The text of clause 8.3.6.3 of SysML."));
                Assert.That(index.Postings["clause"], Is.EqualTo(new[] { new TextPosting(0, 1), new TextPosting(1, 1) }));
                Assert.That(index.Postings["8.3.6.3"], Is.EqualTo(new[] { new TextPosting(1, 2) }));
            });
        }

        [Test]
        public void A_word_of_the_title_counts_three_times_and_so_does_the_length()
        {
            var index = this.Build();

            Assert.Multiple(() =>
            {
                Assert.That(index.Postings["usage"], Is.EqualTo(new[] { new TextPosting(1, 3) }));
                Assert.That(
                    index.Entries[1].Length,
                    Is.EqualTo(index.Postings.Values.SelectMany(posting => posting).Where(posting => posting.Entry == 1).Sum(posting => posting.Count)));
            });
        }

        [Test]
        public void A_builder_needs_its_collaborators_and_a_source()
        {
            var builder = new TextIndexBuilder(new TextTokenizer());

            Assert.Multiple(() =>
            {
                Assert.That(() => new SpecificationIndexBuilder(null!, builder), Throws.ArgumentNullException);
                Assert.That(() => new SpecificationIndexBuilder(this.reader, null!), Throws.ArgumentNullException);
                Assert.That(() => new SpecificationIndexBuilder(this.reader, builder).Build(null!), Throws.ArgumentNullException);
            });
        }

        private TextIndex Build()
        {
            var catalog = this.fixture.Layout.SpecificationCatalog(QueryFixture.Tag, "sysml2");

            return new SpecificationIndexBuilder(this.reader, new TextIndexBuilder(new TextTokenizer())).Build(new SpecificationSource(
                catalog, this.reader.ReadIndex(catalog, "regenerate")!, "sysml2", QueryFixture.Tag, "regenerate"));
        }
    }
}
