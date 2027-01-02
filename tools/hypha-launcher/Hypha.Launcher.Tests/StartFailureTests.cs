// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Launcher.Tests
{
    using System.ComponentModel;

    [TestFixture]
    public class StartFailureTests
    {
        private const string Remedy = "Reinstall the package.";

        [TestCase(5)]
        [TestCase(225)]
        [TestCase(1260)]
        [TestCase(4551)]
        public void A_start_that_Windows_refuses_names_security_policy_and_the_documentation(int error)
        {
            var failure = StartFailure.Describe(@"C:\hypha.exe was downloaded but", new Win32Exception(error, "Access is denied."), Remedy, onWindows: true);

            Assert.Multiple(() =>
            {
                Assert.That(failure, Does.StartWith(@"C:\hypha.exe was downloaded but could not be started (Access is denied.)."));
                Assert.That(failure, Does.Contain("security policy").And.Contain("IT department").And.Contain(ContainerEngine.Variable).And.Contain(StartFailure.Documentation));
                Assert.That(failure, Does.Not.Contain(Remedy));
            });
        }

        [TestCase(193, true, TestName = "Not a Windows program")]
        [TestCase(2, true, TestName = "No such file")]
        [TestCase(5, false, TestName = "The same number means something else on Linux")]
        public void Any_other_failure_gives_the_usual_remedy(int error, bool onWindows)
        {
            var failure = StartFailure.Describe("/opt/hypha", new Win32Exception(error, "why"), Remedy, onWindows);

            Assert.That(failure, Is.EqualTo($"/opt/hypha could not be started (why). {Remedy}"));
        }

        [Test]
        public void The_documentation_it_names_is_in_the_repository()
        {
            const string branch = "/blob/development/";
            var path = StartFailure.Documentation[(StartFailure.Documentation.IndexOf(branch, StringComparison.Ordinal) + branch.Length)..];

            var folder = new DirectoryInfo(AppContext.BaseDirectory);
            while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "mycelium-hypha.slnx")))
            {
                folder = folder.Parent;
            }

            Assert.That(File.Exists(Path.Combine(folder!.FullName, path)), Is.True, path);
        }
    }
}
