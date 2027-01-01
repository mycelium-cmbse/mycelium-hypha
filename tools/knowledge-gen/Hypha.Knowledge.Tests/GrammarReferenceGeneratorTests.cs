// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading.Tasks;

    using Hypha.Knowledge.Generation;
    using Hypha.Knowledge.Grammar;
    using Hypha.Knowledge.Layout;

    using Microsoft.Extensions.Logging.Abstractions;

    [TestFixture]
    public class GrammarReferenceGeneratorTests
    {
        private const string Tag = "2026-05";

        private DirectoryInfo root = null!;
        private KnowledgeLayout layout = null!;

        [SetUp]
        public void SetUp()
        {
            this.root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"hypha-grammar-{Guid.NewGuid():N}"));
            this.layout = new KnowledgeLayout(this.root);
        }

        [TearDown]
        public void TearDown() => this.root.Delete(recursive: true);

        [Test]
        public async Task Every_grammar_is_written_to_the_machine_readable_file_in_declaration_order()
        {
            this.Write("KerML-textual-bnf.kebnf", "// Clause 8.2.1 Features\n\nType =\n    'type'\n\nFeature : Feature =\n    'feature'\n");
            this.Write("SysML-textual-bnf.kebnf", "// Clause 8.2.2 Parts\n\nPartUsage : PartUsage =\n    'part'\n");
            this.Write("SysML-graphical-bnf.kgbnf", "// Clause 8.2.3 Graphical\n\nnode =\n    a\n\nnode =|\n    b\n");

            var result = await this.Generator().GenerateAsync(Tag);
            using var document = JsonDocument.Parse(await File.ReadAllTextAsync(this.layout.GrammarIndex(Tag).FullName));
            var grammars = document.RootElement.GetProperty("grammars");

            string[] Of(string grammar) =>
            [
                .. grammars.GetProperty(grammar).EnumerateArray()
                    .Select(production => $"{production.GetProperty("name")}|{production.GetProperty("clause")}|{production.GetProperty("produces")}"),
            ];

            Assert.Multiple(() =>
            {
                Assert.That(
                    result.Written.Select(file => file.Name),
                    Is.EqualTo(new[] { "grammar-kerml.md", "grammar-sysml.md", "grammar-graphical.md", "grammar.json" }));
                Assert.That(grammars.EnumerateObject().Select(grammar => grammar.Name), Is.EqualTo(new[] { "graphical", "kerml", "sysml" }));
                Assert.That(Of("kerml"), Is.EqualTo(new[] { "Type|8.2.1|", "Feature|8.2.1|Feature" }));
                Assert.That(Of("sysml"), Is.EqualTo(new[] { "PartUsage|8.2.2|PartUsage" }));
                Assert.That(Of("graphical"), Is.EqualTo(new[] { "node|8.2.3|", "node|8.2.3|" }));
                Assert.That(grammars.GetProperty("graphical")[1].GetProperty("text").GetString(), Is.EqualTo("node =|\n    b"));
            });
        }

        [Test]
        public async Task A_release_without_grammars_is_skipped_and_writes_no_file()
        {
            this.layout.Bnf(Tag).Create();

            var result = await this.Generator().GenerateAsync(Tag);

            Assert.Multiple(() =>
            {
                Assert.That(result.Outcome, Is.EqualTo(GenerationOutcome.Skipped));
                Assert.That(this.layout.GrammarIndex(Tag).Exists, Is.False);
            });
        }

        private GrammarReferenceGenerator Generator() =>
            new(this.layout, new GrammarParser(), new GrammarReference(), NullLogger<GrammarReferenceGenerator>.Instance);

        private void Write(string file, string text)
        {
            var target = this.layout.Grammar(Tag, file);
            target.Directory!.Create();
            File.WriteAllText(target.FullName, text);
        }
    }
}
