// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using Hypha.Knowledge.Toolchain;

    [TestFixture]
    public class UvPlatformTests
    {
        [TestCase("linux-x64", "x86_64-unknown-linux-gnu")]
        [TestCase("linux-arm64", "aarch64-unknown-linux-gnu")]
        [TestCase("linux-musl-x64", "x86_64-unknown-linux-musl")]
        [TestCase("linux-musl-arm64", "aarch64-unknown-linux-musl")]
        public void Linux_gets_the_uv_built_for_its_C_library(string runtimeIdentifier, string target)
        {
            Assert.Multiple(() =>
            {
                Assert.That(UvPlatform.TargetFor(runtimeIdentifier), Is.EqualTo(target));
                Assert.That(UvPlatform.AssetName(target), Is.EqualTo($"uv-{target}.tar.gz"));
            });
        }

        [Test]
        public void A_platform_uv_has_no_release_for_has_no_target()
        {
            Assert.That(UvPlatform.TargetFor("freebsd-x64"), Is.Null);
        }
    }
}
