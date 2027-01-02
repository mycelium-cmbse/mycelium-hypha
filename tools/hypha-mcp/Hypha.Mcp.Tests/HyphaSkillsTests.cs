// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Mcp.Tests
{
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;

    using Hypha.Knowledge.Layout;
    using Hypha.Mcp.Skills;

    using Microsoft.Extensions.DependencyInjection;

    using ModelContextProtocol.Server;

    [TestFixture]
    public class HyphaSkillsTests
    {
        [Test]
        public void Hypha_carries_every_skill_of_the_repository_as_it_is_there()
        {
            var folders = new DirectoryInfo(Path.Combine(KnowledgeLayout.Discover()!.Root.FullName, "skills")).GetDirectories();

            Assert.Multiple(() =>
            {
                Assert.That(HyphaSkills.All.Select(skill => skill.Name), Is.EquivalentTo(folders.Select(folder => folder.Name)).And.Ordered);

                foreach (var folder in folders)
                {
                    // A skill with a second file needs more than its SKILL.md embedded, served and installed.
                    Assert.That(folder.EnumerateFiles("*", SearchOption.AllDirectories).Select(file => file.Name), Is.EqualTo(new[] { HyphaSkill.FileName }), folder.Name);

                    var written = File.ReadAllText(Path.Combine(folder.FullName, HyphaSkill.FileName)).ReplaceLineEndings("\n");
                    Assert.That(HyphaSkills.All.SingleOrDefault(skill => skill.Name == folder.Name)?.Text, Is.EqualTo(written), folder.Name);
                }
            });
        }

        [TestCase(null, true)]
        [TestCase("", true)]
        [TestCase("on", true)]
        [TestCase("off", false)]
        [TestCase(" OFF ", false)]
        public void The_server_offers_its_skills_unless_they_are_turned_off(string? value, bool served)
        {
            Assert.That(HyphaSkills.AreServed(name => name == "HYPHA_SKILLS" ? value : null), Is.EqualTo(served));
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task The_server_has_the_skills_as_resources_only_when_it_offers_them(bool served)
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddHyphaMcp(served);
            await using var provider = services.BuildServiceProvider();

            var addresses = provider.GetServices<McpServerResource>()
                .Where(resource => !resource.IsTemplated)
                .Select(resource => resource.ProtocolResourceTemplate.UriTemplate);

            Assert.That(addresses, Is.EquivalentTo(served ? HyphaSkills.All.Select(skill => $"skill://{skill.Name}/SKILL.md") : []));
        }
    }
}
