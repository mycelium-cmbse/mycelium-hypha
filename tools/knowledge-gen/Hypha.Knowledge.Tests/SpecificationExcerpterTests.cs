// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System.Linq;

    using Hypha.Knowledge.Query;
    using Hypha.Knowledge.TextSearch;

    [TestFixture]
    public class SpecificationExcerpterTests
    {
        private static readonly string Filler = string.Join(' ', Enumerable.Repeat("filler", 80));

        private readonly TextTokenizer tokenizer = new();

        [Test]
        public void A_short_text_is_given_whole()
        {
            Assert.That(this.Excerpt("A Feature is typed by a Type.", "type"), Is.EqualTo("A Feature is typed by a Type."));
        }

        [Test]
        public void The_text_around_the_first_phrase_is_given()
        {
            var excerpt = this.Excerpt($"typed {Filler} it is TYPED by them {Filler}", "typed \"is typed by\"");

            Assert.Multiple(() =>
            {
                Assert.That(excerpt, Does.StartWith("...filler ").And.EndWith(" filler..."));
                Assert.That(excerpt, Does.Contain("it is TYPED by them"));
                Assert.That(excerpt.Length, Is.LessThan(280));
            });
        }

        [Test]
        public void The_stretch_that_holds_the_most_of_the_words_is_given()
        {
            var excerpt = this.Excerpt($"A feature, a feature. {Filler} The chain of a feature redefines. {Filler}", "feature chain");

            Assert.Multiple(() =>
            {
                Assert.That(excerpt, Does.Contain("The chain of a feature redefines."));
                Assert.That(excerpt, Does.StartWith("...filler ").And.EndWith(" filler..."));
            });
        }

        [Test]
        public void A_text_that_holds_none_of_it_is_given_from_its_start()
        {
            // The clause was found by its title alone.
            Assert.That(this.Excerpt($"Start {Filler}", "wibble"), Does.StartWith("Start filler").And.EndWith("filler..."));
        }

        [Test]
        public void An_excerpter_needs_a_tokenizer_a_text_and_a_query()
        {
            var excerpter = new SpecificationExcerpter(this.tokenizer);

            Assert.Multiple(() =>
            {
                Assert.That(() => new SpecificationExcerpter(null!), Throws.ArgumentNullException);
                Assert.That(() => excerpter.Of(null!, new TextQuery([], [], [])), Throws.ArgumentNullException);
                Assert.That(() => excerpter.Of("text", null!), Throws.ArgumentNullException);
            });
        }

        private string Excerpt(string text, string asked) =>
            new SpecificationExcerpter(this.tokenizer).Of(text, new TextQueryParser(this.tokenizer).Parse(asked));
    }
}
