// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Tools.Tests
{
    using System;
    using System.IO;
    using System.Linq;

    using Hypha.Knowledge.Api;
    using Hypha.Knowledge.Layout;
    using Hypha.Knowledge.Query;
    using Hypha.Knowledge.Releases;
    using Hypha.Knowledge.TextSearch;

    internal sealed class TemporaryKnowledge : IDisposable
    {
        public TemporaryKnowledge()
        {
            this.Root = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "hypha-cli-tests-" + Guid.NewGuid().ToString("N")));
            this.Root.Create();
            this.Layout = new KnowledgeLayout(this.Root);
        }

        public DirectoryInfo Root { get; }

        public KnowledgeLayout Layout { get; }

        // A query over this folder, built as AddHyphaKnowledge builds it: one document cache shared by
        // the query and its specification reader.
        public KnowledgeQuery Query
        {
            get
            {
                var documents = new DocumentCache();
                var specifications = new SpecificationReader(documents);
                var tokenizer = new TextTokenizer();

                return new KnowledgeQuery(
                    this.Layout,
                    new ApiLayout(this.Layout),
                    documents,
                    specifications,
                    new SpecificationSearch(
                        new TextQueryParser(tokenizer),
                        new SpecificationIndexBuilder(specifications, new TextIndexBuilder(tokenizer)),
                        new TextIndexCache(),
                        new TextRanker(new PhraseFinder()),
                        new SpecificationExcerpter(tokenizer)),
                    new ExampleSearch(
                        new TextQueryParser(tokenizer),
                        new ExampleIndexBuilder(new ExampleReader(documents), new TextIndexBuilder(tokenizer)),
                        new TextIndexCache(),
                        new TextRanker(new PhraseFinder()),
                        new ExampleExcerpter(tokenizer, new PhraseFinder())),
                    new MetamodelDiffer(),
                    new CrossReferenceDiffer());
            }
        }

        public TemporaryKnowledge Install(params string[] tags)
        {
            var versions = tags.Select(tag => new InstalledVersion(
                tag, new UpstreamReference(Upstream.ReleaseRepository, "abc"), new UpstreamReference(Upstream.PilotRepository, "def")));

            VersionManifestFile.Write(VersionManifest.Build(tags[0], versions), this.Layout.VersionManifest.FullName);

            return this;
        }

        public TemporaryKnowledge Write(string tag, string relative, string content)
        {
            var path = Path.Combine(this.Layout.Knowledge(tag).FullName, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);

            return this;
        }

        public void Dispose()
        {
            this.Root.Refresh();
            if (this.Root.Exists)
            {
                this.Root.Delete(recursive: true);
            }
        }
    }
}
