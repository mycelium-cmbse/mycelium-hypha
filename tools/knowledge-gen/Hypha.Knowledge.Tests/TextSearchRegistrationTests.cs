// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System;
    using System.IO;

    using Hypha.Knowledge.Query;
    using Hypha.Knowledge.TextSearch;

    using Microsoft.Extensions.DependencyInjection;

    using Moq;

    [TestFixture]
    public class TextSearchRegistrationTests
    {
        [TestCase(typeof(ITextTokenizer), typeof(TextTokenizer))]
        [TestCase(typeof(ITextQueryParser), typeof(TextQueryParser))]
        [TestCase(typeof(ISpecificationIndexBuilder), typeof(SpecificationIndexBuilder))]
        [TestCase(typeof(ITextIndexBuilder), typeof(TextIndexBuilder))]
        [TestCase(typeof(IPhraseFinder), typeof(PhraseFinder))]
        [TestCase(typeof(ITextIndexCache), typeof(TextIndexCache))]
        [TestCase(typeof(ITextRanker), typeof(TextRanker))]
        [TestCase(typeof(ISpecificationExcerpter), typeof(SpecificationExcerpter))]
        [TestCase(typeof(ISpecificationSearch), typeof(SpecificationSearch))]
        [TestCase(typeof(IExampleReader), typeof(ExampleReader))]
        [TestCase(typeof(IExampleIndexBuilder), typeof(ExampleIndexBuilder))]
        [TestCase(typeof(IExampleExcerpter), typeof(ExampleExcerpter))]
        [TestCase(typeof(IExampleSearch), typeof(ExampleSearch))]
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
            var parser = Mock.Of<ITextQueryParser>();
            var builder = Mock.Of<ISpecificationIndexBuilder>();
            var indexes = Mock.Of<ITextIndexCache>();
            var ranker = Mock.Of<ITextRanker>();
            var excerpter = Mock.Of<ISpecificationExcerpter>();

            Assert.Multiple(() =>
            {
                Assert.That(() => new SpecificationSearch(null!, builder, indexes, ranker, excerpter), Throws.ArgumentNullException);
                Assert.That(() => new SpecificationSearch(parser, null!, indexes, ranker, excerpter), Throws.ArgumentNullException);
                Assert.That(() => new SpecificationSearch(parser, builder, null!, ranker, excerpter), Throws.ArgumentNullException);
                Assert.That(() => new SpecificationSearch(parser, builder, indexes, null!, excerpter), Throws.ArgumentNullException);
                Assert.That(() => new SpecificationSearch(parser, builder, indexes, ranker, null!), Throws.ArgumentNullException);
                Assert.That(() => new SpecificationSearch(parser, builder, indexes, ranker, excerpter).Search("text", null!, 1), Throws.ArgumentNullException);
            });
        }
    }
}
