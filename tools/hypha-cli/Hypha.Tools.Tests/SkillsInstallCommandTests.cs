// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Tools.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;

    using Hypha.Mcp.Skills;
    using Hypha.Tools.Commands;

    [TestFixture]
    public class SkillsInstallCommandTests
    {
        private DirectoryInfo workspace = null!;
        private string folder = null!;

        [SetUp]
        public void SetUp()
        {
            this.workspace = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"hypha-skills-{Guid.NewGuid():N}"));
            this.folder = Path.Combine(this.workspace.FullName, ".agents", "skills");
        }

        [TearDown]
        public void TearDown() => this.workspace.Delete(recursive: true);

        [Test]
        public void Every_skill_is_written_into_a_folder_of_its_own()
        {
            using var console = new RecordedConsole(width: 1000);
            var result = this.Install();

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.Zero);
                Assert.That(console.Output, Does.Contain(this.folder).And.Contain("spec-citation"));
                Assert.That(Directory.GetDirectories(this.folder).Select(Path.GetFileName), Is.EquivalentTo(HyphaSkills.All.Select(skill => skill.Name)));

                foreach (var skill in HyphaSkills.All)
                {
                    Assert.That(File.ReadAllText(this.Skill(skill.Name)), Does.StartWith(skill.Text + "<!-- Written by hypha skills install"), skill.Name);
                }
            });
        }

        [Test]
        public void Installing_again_updates_hypha_s_own_skills_and_leaves_the_others_alone()
        {
            this.Install([new HyphaSkill("spec-citation", "an older version\n")]);
            Directory.CreateDirectory(Path.Combine(this.folder, "other"));
            File.WriteAllText(this.Skill("other"), "someone else's");

            var result = this.Install();

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.Zero);
                Assert.That(File.ReadAllText(this.Skill("spec-citation")), Does.StartWith(HyphaSkills.All.Single(skill => skill.Name == "spec-citation").Text));
                Assert.That(File.ReadAllText(this.Skill("other")), Is.EqualTo("someone else's"));
            });
        }

        [Test]
        public void Another_package_s_skill_of_the_same_name_is_kept_and_nothing_is_written()
        {
            Directory.CreateDirectory(Path.Combine(this.folder, "metamodel-lookup"));
            File.WriteAllText(this.Skill("metamodel-lookup"), "Look up the structure of a UML metaclass.");

            using var console = new RecordedConsole(width: 1000);
            var result = this.Install();

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.EqualTo(1));
                Assert.That(console.Output, Does.Contain(this.Skill("metamodel-lookup")).And.Contain("Nothing was written"));
                Assert.That(File.ReadAllText(this.Skill("metamodel-lookup")), Is.EqualTo("Look up the structure of a UML metaclass."));
                Assert.That(Directory.GetDirectories(this.folder), Has.Length.EqualTo(1));
            });
        }

        [Test]
        public void A_user_s_own_skill_that_names_hypha_s_tools_is_kept()
        {
            Directory.CreateDirectory(Path.Combine(this.folder, "spec-citation"));
            File.WriteAllText(this.Skill("spec-citation"), "My own way to cite: call hypha_spec first.");

            using var console = new RecordedConsole(width: 1000);
            var result = this.Install();

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.EqualTo(1));
                Assert.That(console.Output, Does.Contain(this.Skill("spec-citation")).And.Contain("Nothing was written"));
                Assert.That(File.ReadAllText(this.Skill("spec-citation")), Is.EqualTo("My own way to cite: call hypha_spec first."));
                Assert.That(Directory.GetDirectories(this.folder), Has.Length.EqualTo(1));
            });
        }

        [TestCase("changed", TestName = "Changed in its text")]
        [TestCase("added", TestName = "With a line after the marker")]
        public void A_skill_of_hypha_the_user_changed_is_kept(string change)
        {
            this.Install();
            var skill = this.Skill("spec-citation");
            var changed = change == "added" ? File.ReadAllText(skill) + "And be brief.\n" : "Be brief.\n" + File.ReadAllText(skill);
            File.WriteAllText(skill, changed);

            using var console = new RecordedConsole(width: 1000);
            var result = this.Install();

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.EqualTo(1));
                Assert.That(console.Output, Does.Contain("was changed since"));
                Assert.That(File.ReadAllText(skill), Is.EqualTo(changed));
            });
        }

        [Test]
        public void Other_line_endings_are_no_change()
        {
            this.Install();
            var skill = this.Skill("spec-citation");
            File.WriteAllText(skill, File.ReadAllText(skill).Replace("\n", "\r\n", StringComparison.Ordinal));

            Assert.That(this.Install(), Is.Zero);
        }

        [Test]
        public void A_folder_that_cannot_be_written_is_a_sentence_and_not_a_crash()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(this.folder)!);
            File.WriteAllText(this.folder, "a file where the folder should be");

            using var console = new RecordedConsole(width: 1000);
            var result = this.Install();

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.EqualTo(1));
                Assert.That(console.Output, Does.Contain("The skills could not be written"));
            });
        }

        [Test]
        public void The_folder_has_to_be_named()
        {
            Assert.That(Program.BuildRootCommand().Parse(["skills", "install"]).Errors.Select(error => error.Message), Has.Some.Contains("--to"));
        }

        private int Install(IReadOnlyList<HyphaSkill>? skills = null) =>
            new SkillsInstallCommand.Handler(skills ?? HyphaSkills.All).Invoke(Program.BuildRootCommand().Parse(["skills", "install", "--to", this.folder]));

        private string Skill(string name) => Path.Combine(this.folder, name, HyphaSkill.FileName);
    }
}
