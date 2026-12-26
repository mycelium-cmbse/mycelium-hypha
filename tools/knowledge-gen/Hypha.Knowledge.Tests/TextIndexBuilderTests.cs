// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System;
    using System.Linq;

    using Hypha.Knowledge.TextSearch;

    [TestFixture]
    public class TextIndexBuilderTests
    {
        private readonly TextIndexBuilder builder = new(new TextTokenizer());

        [Test]
        public void The_texts_keep_the_order_of_their_keys_and_a_title_counts_three_times()
        {
            var index = this.builder.Build("2026-05", "models", ["b", "a"], key => new TitledText($"Title {key}{key}", "one\n  title"));

            Assert.Multiple(() =>
            {
                Assert.That((index.Release, index.Name), Is.EqualTo(("2026-05", "models")));
                Assert.That(index.Entries.Select(entry => entry.Key), Is.EqualTo(new[] { "b", "a" }));
                Assert.That(index.Entries[0], Is.EqualTo(new TextEntry("b", "Title bb", "one title", 8)));
                Assert.That(index.Postings["title"], Is.EqualTo(new[] { new TextPosting(0, 4), new TextPosting(1, 4) }));
                Assert.That(index.Postings["aa"], Is.EqualTo(new[] { new TextPosting(1, 3) }));
            });
        }

        [Test]
        public void The_first_failure_in_the_order_of_the_keys_is_thrown()
        {
            var keys = Enumerable.Range(0, 100).Select(at => $"{at}").ToList();

            Assert.That(
                () => this.builder.Build("r", "n", keys, key => int.Parse(key) < 30 ? new TitledText("t", "x") : throw new InvalidOperationException(key)),
                Throws.InvalidOperationException.With.Message.EqualTo("30"));
        }

        [Test]
        public void Every_argument_is_needed()
        {
            static TitledText Read(string key) => new(key, key);

            Assert.Multiple(() =>
            {
                Assert.That(() => new TextIndexBuilder(null!), Throws.ArgumentNullException);
                Assert.That(() => this.builder.Build(null!, "n", [], Read), Throws.ArgumentNullException);
                Assert.That(() => this.builder.Build("r", null!, [], Read), Throws.ArgumentNullException);
                Assert.That(() => this.builder.Build("r", "n", null!, Read), Throws.ArgumentNullException);
                Assert.That(() => this.builder.Build("r", "n", [], null!), Throws.ArgumentNullException);
            });
        }
    }
}
