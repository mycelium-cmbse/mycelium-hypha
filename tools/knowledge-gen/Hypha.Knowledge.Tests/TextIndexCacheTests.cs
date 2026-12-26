// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using Hypha.Knowledge.TextSearch;

    [TestFixture]
    public class TextIndexCacheTests
    {
        private readonly TextIndexCache cache = new();

        private int built;

        [SetUp]
        public void SetUp() => this.built = 0;

        [Test]
        public void An_index_is_built_once_for_as_long_as_the_document_is_the_same()
        {
            var document = new Document("index.json");

            var first = this.cache.Get(document, this.Build);

            Assert.That(this.cache.Get(document, this.Build), Is.SameAs(first));
            Assert.That(this.built, Is.EqualTo(1));
        }

        [Test]
        public void A_document_read_again_gets_an_index_of_its_own_even_when_it_says_the_same()
        {
            // Equal records: it is the instance that counts, not what it holds.
            var document = new Document("index.json");

            Assert.That(this.cache.Get(document with { }, this.Build), Is.Not.SameAs(this.cache.Get(document, this.Build)));
            Assert.That(this.built, Is.EqualTo(2));
        }

        [Test]
        public void A_build_that_fails_is_tried_again()
        {
            var document = new Document("index.json");

            Assert.Multiple(() =>
            {
                Assert.That(
                    () => this.cache.Get<object>(document, () => throw new InvalidOperationException("a page is missing")),
                    Throws.InvalidOperationException);
                Assert.That(this.cache.Get(document, this.Build), Is.Not.Null);
            });
        }

        // Every task is started before the first is waited for; the barrier opens only once all are running.
        [Test]
        [CancelAfter(20_000)]
        public void Simultaneous_first_searches_wait_for_one_build(CancellationToken cancelled)
        {
            var document = new Document("index.json");
            using var start = new Barrier(6);

            var held = Enumerable.Range(0, 6)
                .Select(_ => Task.Factory.StartNew(
                    () =>
                    {
                        start.SignalAndWait(cancelled);

                        return this.cache.Get(document, () =>
                        {
                            Thread.Sleep(50);

                            return this.Build();
                        });
                    },
                    TaskCreationOptions.LongRunning))
                .ToList()
                .Select(task => task.GetAwaiter().GetResult())
                .ToList();

            Assert.That(held.Distinct().Count(), Is.EqualTo(1));
            Assert.That(this.built, Is.EqualTo(1));
        }

        [Test]
        public void A_document_and_a_way_to_build_are_needed()
        {
            Assert.Multiple(() =>
            {
                Assert.That(() => this.cache.Get(null!, this.Build), Throws.ArgumentNullException);
                Assert.That(() => this.cache.Get<object>(new Document("x"), null!), Throws.ArgumentNullException);
            });
        }

        private object Build()
        {
            Interlocked.Increment(ref this.built);

            return new object();
        }

        private sealed record Document(string Name);
    }
}
