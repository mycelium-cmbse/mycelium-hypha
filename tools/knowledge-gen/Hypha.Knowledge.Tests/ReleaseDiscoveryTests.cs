// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;

    using Hypha.Knowledge.Releases;

    [TestFixture]
    public class ReleaseDiscoveryTests
    {
        [Test]
        public async Task A_page_that_is_not_full_is_the_last_one_asked_for()
        {
            var handler = new StubHandler(page => page == 1
                ? """[{"name":"2026-05"},{"name":"2026-04"}]"""
                : "[]");

            using var client = new HttpClient(handler);
            var tags = await new ReleaseDiscovery(client, "token").FetchTagsAsync("owner/repo");

            // Every request counts against GitHub's 60 an hour without a token, so none is spent on an empty page.
            Assert.Multiple(() =>
            {
                Assert.That(tags, Is.EqualTo(new[] { "2026-05", "2026-04" }));
                Assert.That(handler.Requests, Has.Count.EqualTo(1));
            });
        }

        [Test]
        public async Task A_full_page_is_followed_by_the_next_until_one_is_not_full()
        {
            var handler = new StubHandler(page => page switch
            {
                1 => Page(100, "a"),
                2 => Page(100, "b"),
                _ => Page(3, "c"),
            });

            using var client = new HttpClient(handler);
            var tags = await new ReleaseDiscovery(client, "token").FetchTagsAsync("owner/repo");

            Assert.Multiple(() =>
            {
                Assert.That(tags, Has.Count.EqualTo(203));
                Assert.That(handler.Requests, Has.Count.EqualTo(3));
                Assert.That(handler.Requests[2], Does.EndWith("per_page=100&page=3"));
            });
        }

        [Test]
        public async Task With_every_page_full_the_listing_stops_at_its_page_limit()
        {
            var handler = new StubHandler(page => Page(100, $"p{page}-"));

            using var client = new HttpClient(handler);
            var tags = await new ReleaseDiscovery(client, "token").FetchTagsAsync("owner/repo");

            Assert.Multiple(() =>
            {
                Assert.That(handler.Requests, Has.Count.EqualTo(20));
                Assert.That(handler.Requests[^1], Does.EndWith("per_page=100&page=20"));
                Assert.That(tags, Has.Count.EqualTo(2000));
            });
        }

        [Test]
        public async Task A_listing_that_failed_is_not_kept_and_is_asked_for_again()
        {
            var calls = 0;
            var handler = new StubHandler(_ => ++calls == 1 ? throw new HttpRequestException("rate limited") : Page(3, "a"));

            using var client = new HttpClient(handler);
            var discovery = new ReleaseDiscovery(client, "token");

            Assert.That(() => discovery.FetchTagsAsync("owner/repo"), Throws.InstanceOf<HttpRequestException>());
            var tags = await discovery.FetchTagsAsync("owner/repo");

            Assert.Multiple(() =>
            {
                Assert.That(tags, Has.Count.EqualTo(3));
                Assert.That(handler.Requests, Has.Count.EqualTo(2));
            });
        }

        [Test]
        public async Task A_full_page_followed_by_an_empty_one_ends_there()
        {
            var handler = new StubHandler(page => page == 1 ? Page(100, "a") : "[]");

            using var client = new HttpClient(handler);
            var tags = await new ReleaseDiscovery(client, "token").FetchTagsAsync("owner/repo");

            Assert.Multiple(() =>
            {
                Assert.That(tags, Has.Count.EqualTo(100));
                Assert.That(handler.Requests, Has.Count.EqualTo(2));
            });
        }

        [Test]
        public async Task Tags_read_less_than_their_lifetime_ago_are_not_asked_for_again()
        {
            var handler = new StubHandler(_ => """[{"name":"2026-05"}]""");
            var time = new SettableTime();

            using var client = new HttpClient(handler);
            var discovery = new ReleaseDiscovery(client, "token", null, null, time);

            await discovery.FetchTagsAsync("owner/repo");
            time.Advance(ReleaseDiscovery.TagLifetime - TimeSpan.FromSeconds(1));
            var again = await discovery.FetchTagsAsync("owner/repo");
            await discovery.FetchTagsAsync("owner/other");

            Assert.Multiple(() =>
            {
                Assert.That(again, Is.EqualTo(new[] { "2026-05" }));
                Assert.That(handler.Requests, Has.Count.EqualTo(2), "once per repository");
            });
        }

        [Test]
        public async Task Tags_older_than_their_lifetime_are_read_again()
        {
            var handler = new StubHandler(_ => """[{"name":"2026-05"}]""");
            var time = new SettableTime();

            using var client = new HttpClient(handler);
            var discovery = new ReleaseDiscovery(client, "token", null, null, time);

            await discovery.FetchTagsAsync("owner/repo");
            time.Advance(ReleaseDiscovery.TagLifetime);
            await discovery.FetchTagsAsync("owner/repo");

            Assert.That(handler.Requests, Has.Count.EqualTo(2));
        }

        [Test]
        public async Task Sends_the_token_as_a_bearer_credential()
        {
            var handler = new StubHandler(_ => "[]");

            using var client = new HttpClient(handler);
            await new ReleaseDiscovery(client, "secret").FetchTagsAsync("owner/repo");

            Assert.That(handler.Authorization, Is.EqualTo("Bearer secret"));
        }

        [Test]
        public async Task Is_anonymous_when_no_token_is_available()
        {
            var handler = new StubHandler(_ => "[]");

            // Environment injected, so the result does not depend on whatever the machine exports.
            using var client = new HttpClient(handler);
            await new ReleaseDiscovery(client, null, _ => null).FetchTagsAsync("owner/repo");

            Assert.That(handler.Authorization, Is.Null);
        }

        [Test]
        public async Task Falls_back_to_the_environment_when_the_token_is_blank()
        {
            var handler = new StubHandler(_ => "[]");

            using var client = new HttpClient(handler);
            await new ReleaseDiscovery(client, "   ", name => name == "GH_TOKEN" ? "from-env" : null)
                .FetchTagsAsync("owner/repo");

            Assert.That(handler.Authorization, Is.EqualTo("Bearer from-env"));
        }

        [Test]
        public async Task Available_intersects_both_upstreams()
        {
            var handler = new StubHandler((page, url) =>
            {
                if (page != 1)
                {
                    return "[]";
                }

                return url.Contains("Pilot", StringComparison.Ordinal)
                    ? """[{"name":"2026-05"},{"name":"2026-05-pre"}]"""
                    : """[{"name":"2026-05"},{"name":"2023-07.1"}]""";
            });

            using var client = new HttpClient(handler);
            var versions = await new ReleaseDiscovery(client, "token").AvailableAsync();

            // 2023-07.1 is Release-only and 2026-05-pre is not a release: only 2026-05 survives.
            Assert.That(versions, Is.EqualTo(new[] { "2026-05" }));
        }

        [Test]
        public async Task Reads_from_the_default_host_when_none_is_given()
        {
            var handler = new StubHandler(_ => "[]");

            using var client = new HttpClient(handler);
            await new ReleaseDiscovery(client, "token").FetchTagsAsync("owner/repo");

            Assert.That(handler.Requests[0], Does.StartWith(Upstream.DefaultApiBaseAddress.ToString()));
        }

        [Test]
        public async Task Reads_from_an_overridden_host()
        {
            // The host is configurable so an enterprise instance (or a stub) can be pointed at.
            var handler = new StubHandler(_ => "[]");

            using var client = new HttpClient(handler);
            await new ReleaseDiscovery(client, "token", null, new Uri("https://github.example.com/api/"))
                .FetchTagsAsync("owner/repo");

            Assert.That(handler.Requests[0], Is.EqualTo(
                "https://github.example.com/api/repos/owner/repo/tags?per_page=100&page=1"));
        }

        [Test]
        public async Task Rejects_a_missing_repository()
        {
            using var client = new HttpClient(new StubHandler(_ => "[]"));
            var discovery = new ReleaseDiscovery(client, "token");

            await Assert.ThrowsAsync<ArgumentException>(() => discovery.FetchTagsAsync("  "));
        }

        private static string Page(int count, string prefix) =>
            "[" + string.Join(",", Enumerable.Range(1, count).Select(index => $"{{\"name\":\"{prefix}{index}\"}}")) + "]";

        private sealed class SettableTime : TimeProvider
        {
            private DateTimeOffset now = new(2026, 11, 15, 12, 0, 0, TimeSpan.Zero);

            public override DateTimeOffset GetUtcNow() => this.now;

            public void Advance(TimeSpan by) => this.now += by;
        }

        private sealed class StubHandler : HttpMessageHandler
        {
            private readonly Func<int, string, string> respond;

            public StubHandler(Func<int, string> respond)
                : this((page, _) => respond(page))
            {
            }

            public StubHandler(Func<int, string, string> respond)
            {
                this.respond = respond;
            }

            public List<string> Requests { get; } = [];

            public string? Authorization { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var url = request.RequestUri!.ToString();
                this.Requests.Add(url);
                this.Authorization = request.Headers.Authorization?.ToString();

                var page = int.Parse(url.Split("page=").Last());

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(this.respond(page, url)),
                });
            }
        }
    }
}
