// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System;
    using System.IO;
    using System.Text.Json;
    using System.Text.Json.Serialization.Metadata;

    using Hypha.Knowledge.Query;

    [TestFixture]
    public class DocumentCacheTests
    {
        private static readonly JsonTypeInfo<string[]> Contract =
            (JsonTypeInfo<string[]>)JsonSerializerOptions.Default.GetTypeInfo(typeof(string[]));

        private readonly DocumentCache cache = new();

        private FileInfo file = null!;

        [SetUp]
        public void SetUp()
        {
            this.file = new FileInfo(Path.Combine(Path.GetTempPath(), $"hypha-cache-{Guid.NewGuid():N}.json"));
            File.WriteAllText(this.file.FullName, "[\"one\"]");
        }

        [TearDown]
        public void TearDown() => this.file.Delete();

        [Test]
        public void Two_reads_of_the_same_file_at_once_get_the_same_document()
        {
            // The second read runs between the first one's parsing and its keeping of the document, which
            // is where two threads would cross.
            string[]? inner = null;

            var outer = this.Get(_ =>
            {
                inner ??= this.Get(_ => true);

                return true;
            });

            Assert.Multiple(() =>
            {
                Assert.That(outer, Is.SameAs(inner));
                Assert.That(this.Get(_ => true), Is.SameAs(inner));
            });
        }

        [Test]
        public void A_file_rewritten_while_it_is_read_is_read_again_afterwards()
        {
            var rewritten = false;

            this.Get(_ =>
            {
                if (!rewritten)
                {
                    rewritten = true;
                    File.WriteAllText(this.file.FullName, "[\"one\", \"two\"]");
                    this.Get(_ => true);
                }

                return true;
            });

            Assert.That(this.Get(_ => true), Is.EqualTo(new[] { "one", "two" }));
        }

        // A new FileInfo each time, as the queries make one.
        private string[] Get(Func<string[], bool> isWhole) =>
            this.cache.Get(new FileInfo(this.file.FullName), Contract, isWhole, "missing", "regenerate");
    }
}
