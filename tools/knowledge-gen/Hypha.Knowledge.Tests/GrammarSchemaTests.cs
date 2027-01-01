// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;

    using Hypha.Knowledge.Grammar;

    // knowledge/grammar.schema.json is hand-written; this keeps it and the generated document in step.
    [TestFixture]
    public class GrammarSchemaTests
    {
        private JsonDocument schema = null!;
        private JsonDocument produced = null!;
        private string rendered = null!;

        [SetUp]
        public void SetUp()
        {
            this.schema = JsonDocument.Parse(File.ReadAllText(Repository.Layout!.GrammarSchema.FullName, Encoding.UTF8));
            this.rendered = GrammarFile.Render(new GrammarDocument(
                GrammarDocument.CurrentSchemaVersion,
                "2026-05",
                new SortedDictionary<string, IReadOnlyList<GrammarProduction>>(StringComparer.Ordinal)
                {
                    [GrammarDocument.Sysml] = [new("Usage", null, null, "Usage =\n    Name")],
                }));
            this.produced = JsonDocument.Parse(this.rendered);
        }

        [TearDown]
        public void TearDown()
        {
            this.schema?.Dispose();
            this.produced?.Dispose();
        }

        [Test]
        public void The_document_and_a_production_have_exactly_the_required_keys()
        {
            var production = this.produced.RootElement.GetProperty("grammars").GetProperty("sysml")[0];

            Assert.Multiple(() =>
            {
                Assert.That(Keys(this.produced.RootElement), Is.EqualTo(Required(this.schema.RootElement)));
                Assert.That(Keys(production), Is.EqualTo(Required(this.schema.RootElement.GetProperty("$defs").GetProperty("production"))));
                Assert.That(production.GetProperty("clause").ValueKind, Is.EqualTo(JsonValueKind.Null));
            });
        }

        [Test]
        public void The_grammar_names_are_the_ones_the_schema_allows() =>
            Assert.That(
                this.schema.RootElement.GetProperty("properties").GetProperty("grammars").GetProperty("propertyNames").GetProperty("enum")
                    .EnumerateArray().Select(item => item.GetString()),
                Is.EquivalentTo(new[] { GrammarDocument.Graphical, GrammarDocument.Kerml, GrammarDocument.Sysml }));

        [Test]
        public void The_file_is_written_with_line_feeds_only() => Assert.That(this.rendered, Does.Not.Contain("\r").And.EndWith("}\n"));

        private static IEnumerable<string> Keys(JsonElement element) =>
            element.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal);

        private static IEnumerable<string> Required(JsonElement element) =>
            element.GetProperty("required").EnumerateArray().Select(item => item.GetString()!).Order(StringComparer.Ordinal);
    }
}
