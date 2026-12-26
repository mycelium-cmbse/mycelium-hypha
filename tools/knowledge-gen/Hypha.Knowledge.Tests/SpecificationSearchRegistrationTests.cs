// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System;
    using System.IO;

    using Hypha.Knowledge.Query;

    using Microsoft.Extensions.DependencyInjection;

    using Moq;

    [TestFixture]
    public class SpecificationSearchRegistrationTests
    {
        [TestCase(typeof(ISpecificationTokenizer), typeof(SpecificationTokenizer))]
        [TestCase(typeof(ISpecificationQueryParser), typeof(SpecificationQueryParser))]
        [TestCase(typeof(ISpecificationIndexBuilder), typeof(SpecificationIndexBuilder))]
        [TestCase(typeof(ISpecificationIndexCache), typeof(SpecificationIndexCache))]
        [TestCase(typeof(ISpecificationRanker), typeof(SpecificationRanker))]
        [TestCase(typeof(ISpecificationExcerpter), typeof(SpecificationExcerpter))]
        [TestCase(typeof(ISpecificationSearch), typeof(SpecificationSearch))]
        public void Each_part_of_the_search_is_registered_once_for_the_whole_process(Type service, Type implementation)
        {
            using var provider = new ServiceCollection()
                .AddHyphaKnowledge(options => options.RepositoryRoot = new DirectoryInfo(Path.GetTempPath()))
                .BuildServiceProvider();
            var first = provider.GetRequiredService(service);

            Assert.Multiple(() =>
            {
                Assert.That(first, Is.TypeOf(implementation));
                Assert.That(provider.GetRequiredService(service), Is.SameAs(first));
            });
        }

        [Test]
        public void A_search_needs_every_collaborator_and_its_sources()
        {
            var parser = Mock.Of<ISpecificationQueryParser>();
            var indexes = Mock.Of<ISpecificationIndexCache>();
            var ranker = Mock.Of<ISpecificationRanker>();
            var excerpter = Mock.Of<ISpecificationExcerpter>();

            Assert.Multiple(() =>
            {
                Assert.That(() => new SpecificationSearch(null!, indexes, ranker, excerpter), Throws.ArgumentNullException);
                Assert.That(() => new SpecificationSearch(parser, null!, ranker, excerpter), Throws.ArgumentNullException);
                Assert.That(() => new SpecificationSearch(parser, indexes, null!, excerpter), Throws.ArgumentNullException);
                Assert.That(() => new SpecificationSearch(parser, indexes, ranker, null!), Throws.ArgumentNullException);
                Assert.That(() => new SpecificationSearch(parser, indexes, ranker, excerpter).Search("text", null!, 1), Throws.ArgumentNullException);
            });
        }
    }
}
