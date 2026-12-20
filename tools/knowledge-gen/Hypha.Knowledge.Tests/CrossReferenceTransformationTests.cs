// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading.Tasks;

    using Hypha.Knowledge.CrossReferences;
    using Hypha.Knowledge.Generation;
    using Hypha.Knowledge.Grammar;
    using Hypha.Knowledge.Layout;

    using Microsoft.Extensions.Logging.Abstractions;

    using Moq;

    // The SysML v1 to v2 Transformation titles its clauses after the metaclasses it maps, so linking it on
    // a title would tie nearly every element to a mapping rule rather than to what the language says.
    [TestFixture]
    public class CrossReferenceTransformationTests
    {
        private const string Tag = "2026-05";

        private DirectoryInfo scratch = null!;

        [SetUp]
        public void SetUp() =>
            this.scratch = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"hypha-xref-transformation-{Guid.NewGuid():N}"));

        [TearDown]
        public void TearDown() => this.scratch.Delete(recursive: true);

        [Test]
        public async Task The_cross_references_never_read_the_transformation()
        {
            var present = new FileInfo(Path.Combine(this.scratch.FullName, "present.json"));
            File.WriteAllText(present.FullName, "{}");
            var absent = new FileInfo(Path.Combine(this.scratch.FullName, "absent.json"));

            // Every specification is there, the Transformation included.
            var layout = new Mock<IKnowledgeLayout>();
            layout.Setup(l => l.MetamodelIndex(Tag)).Returns(present);
            layout.Setup(l => l.Bnf(Tag)).Returns(this.scratch);
            layout.Setup(l => l.Grammar(Tag, It.IsAny<string>())).Returns(absent);
            layout.Setup(l => l.SpecificationCatalog(Tag, It.IsAny<string>())).Returns(present);
            layout.Setup(l => l.CommittedCrossReferences(Tag)).Returns(absent);
            layout.Setup(l => l.Examples(Tag)).Returns(this.scratch);

            var reader = new Mock<IKnowledgeReader>();
            reader.Setup(r => r.ReadElements(present)).Returns(([], "https://www.omg.org/spec/SysML/20250201"));
            reader
                .Setup(r => r.ReadClauseTitles(present))
                .Returns((new Dictionary<string, string> { ["7.8.2"] = "PartUsage" }, new SpecificationDocument("SysML", "2.0")));
            reader.Setup(r => r.ReadExamples(this.scratch, It.IsAny<string>())).Returns(new Dictionary<string, IReadOnlyList<string>>());

            CrossReferenceInputs? inputs = null;
            var builder = new Mock<ICrossReferenceBuilder>();
            builder
                .Setup(b => b.Build(It.IsAny<CrossReferenceInputs>()))
                .Callback((CrossReferenceInputs built) => inputs = built)
                .Throws(new OperationCanceledException("inputs gathered"));

            var generator = new CrossReferenceGenerator(
                layout.Object, Mock.Of<IGrammarParser>(), Mock.Of<IGrammarLinks>(), reader.Object, builder.Object,
                NullLogger<CrossReferenceGenerator>.Instance);

            await Assert.ThatAsync(() => generator.GenerateAsync(Tag), Throws.TypeOf<OperationCanceledException>());

            Assert.Multiple(() =>
            {
                Assert.That(inputs!.Documents.Keys, Is.EquivalentTo(new[] { "kerml", "sysml2" }));
                Assert.That(inputs.ClauseTitles.Keys, Is.EquivalentTo(new[] { "kerml", "sysml2" }));
                Assert.That(inputs.GrammarDocuments.Values, Has.None.EqualTo(ReleaseStatus.TransformationDocument));
            });
            layout.Verify(l => l.SpecificationCatalog(Tag, ReleaseStatus.TransformationDocument), Times.Never);
        }
    }
}
