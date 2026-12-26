// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;

    using Hypha.Knowledge.Query;
    using Hypha.Knowledge.Specification;

    using Moq;

    [TestFixture]
    public class SpecificationIndexCacheTests
    {
        private Mock<ISpecificationIndexBuilder> builder = null!;

        private SpecificationIndexCache cache = null!;

        [SetUp]
        public void SetUp()
        {
            this.builder = new Mock<ISpecificationIndexBuilder>();
            this.builder.Setup(mock => mock.Build(It.IsAny<SpecificationSource>())).Returns(TextIndex);
            this.cache = new SpecificationIndexCache(this.builder.Object);
        }

        [Test]
        public void An_index_is_built_once_for_as_long_as_the_specification_is_the_same()
        {
            var source = Source();

            var first = this.cache.Get(source);
            var second = this.cache.Get(source with { Regenerate = "asked for in another call" });

            Assert.That(second, Is.SameAs(first));
            this.builder.Verify(mock => mock.Build(It.IsAny<SpecificationSource>()), Times.Once);
        }

        [Test]
        public void A_specification_read_again_gets_an_index_of_its_own_even_when_it_says_the_same()
        {
            // Records with the same entries: it is the instance that counts, not what it holds.
            var source = Source();
            var again = source with { Index = source.Index with { } };

            Assert.That(this.cache.Get(again), Is.Not.SameAs(this.cache.Get(source)));
            this.builder.Verify(mock => mock.Build(It.IsAny<SpecificationSource>()), Times.Exactly(2));
        }

        [Test]
        public void A_build_that_fails_is_tried_again()
        {
            var built = TextIndex();
            this.builder.SetupSequence(mock => mock.Build(It.IsAny<SpecificationSource>()))
                .Throws(new InvalidOperationException("a page is missing"))
                .Returns(built);
            var source = Source();

            Assert.Multiple(() =>
            {
                Assert.That(() => this.cache.Get(source), Throws.InvalidOperationException);
                Assert.That(this.cache.Get(source), Is.SameAs(built));
            });
        }

        [Test]
        public void A_cache_needs_a_builder_and_a_source()
        {
            Assert.Multiple(() =>
            {
                Assert.That(() => new SpecificationIndexCache(null!), Throws.ArgumentNullException);
                Assert.That(() => this.cache.Get(null!), Throws.ArgumentNullException);
            });
        }

        private static SpecificationTextIndex TextIndex() =>
            new("2026-05", "kerml", [], new Dictionary<string, IReadOnlyList<SpecificationPosting>>());

        private static SpecificationSource Source() =>
            new(
                new FileInfo("index.json"),
                new SpecificationIndex("1.0.0", "KerML", "1.0", 0, new Dictionary<string, SpecificationClauseEntry>()),
                "kerml",
                "2026-05",
                "regenerate");
    }
}
