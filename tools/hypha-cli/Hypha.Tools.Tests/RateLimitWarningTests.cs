// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Tools.Tests
{
    using System;
    using System.IO;
    using System.Threading.Tasks;

    using Hypha.Knowledge.Releases;

    // After a verb, a user without a token who has few GitHub requests left is warned, as the MCP answers'
    // notice warns them, rather than only once the limit is used up.
    [TestFixture]
    public class RateLimitWarningTests
    {
        // 2026-11-15 14:05:00 UTC.
        private const string Reset = "1794751500";

        private TextWriter previousError = null!;

        private StringWriter error = null!;

        [SetUp]
        public void SetUp()
        {
            this.previousError = Console.Error;
            this.error = new StringWriter();
            Console.SetError(this.error);
        }

        [TearDown]
        public void TearDown()
        {
            Console.SetError(this.previousError);
            this.error.Dispose();
        }

        [Test]
        public async Task On_a_terminal_few_requests_left_are_a_warning_of_its_own()
        {
            using var console = new RecordedConsole(width: 400);

            await Program.WarnOfRateLimitAsync(Program.BuildRootCommand().Parse("check"), Limit("9"));

            Assert.Multiple(() =>
            {
                Assert.That(console.Output, Does.Contain("Only 9 of GitHub's 60").And.Contain("until 14:05 UTC").And.Contain("GITHUB_TOKEN"));
                Assert.That(this.error.ToString(), Is.Empty);
            });
        }

        [Test]
        public async Task With_json_the_warning_goes_to_standard_error_and_leaves_the_document_alone()
        {
            using var console = new RecordedConsole(width: 400);

            await Program.WarnOfRateLimitAsync(Program.BuildRootCommand().Parse("check --json"), Limit("9"));

            Assert.Multiple(() =>
            {
                Assert.That(console.Output, Is.Empty);
                Assert.That(this.error.ToString(), Does.Contain("Only 9 of GitHub's 60"));
            });
        }

        [Test]
        public async Task Under_serve_the_warning_is_left_to_the_answers()
        {
            using var console = new RecordedConsole(width: 400);

            await Program.WarnOfRateLimitAsync(Program.BuildRootCommand().Parse("serve"), Limit("9"));

            Assert.Multiple(() =>
            {
                Assert.That(console.Output, Is.Empty);
                Assert.That(this.error.ToString(), Is.Empty);
            });
        }

        [Test]
        public async Task With_enough_requests_left_a_token_or_no_tracking_there_is_no_warning()
        {
            using var console = new RecordedConsole(width: 400);
            var withToken = new GitHubRateLimit(authenticated: true);
            withToken.Record("5000", "3", Reset);

            await Program.WarnOfRateLimitAsync(Program.BuildRootCommand().Parse("check"), Limit("55"));
            await Program.WarnOfRateLimitAsync(Program.BuildRootCommand().Parse("check"), withToken);
            await Program.WarnOfRateLimitAsync(Program.BuildRootCommand().Parse("check"), null);

            Assert.Multiple(() =>
            {
                Assert.That(console.Output, Is.Empty);
                Assert.That(this.error.ToString(), Is.Empty);
            });
        }

        private static GitHubRateLimit Limit(string remaining)
        {
            var limit = new GitHubRateLimit(authenticated: false);
            limit.Record("60", remaining, Reset);

            return limit;
        }
    }
}
