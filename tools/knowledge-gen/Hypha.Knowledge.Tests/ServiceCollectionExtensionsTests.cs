// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace Hypha.Knowledge.Tests
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Net.Http;
    using System.Threading.Tasks;

    using Hypha.Knowledge;
    using Hypha.Knowledge.Api;
    using Hypha.Knowledge.CrossReferences;
    using Hypha.Knowledge.Generation;
    using Hypha.Knowledge.Grammar;
    using Hypha.Knowledge.Hosting;
    using Hypha.Knowledge.Layout;
    using Hypha.Knowledge.Lookup;
    using Hypha.Knowledge.Releases;
    using Hypha.Knowledge.TextualNotation;
    using Hypha.Knowledge.Toolchain;

    using Microsoft.Extensions.DependencyInjection;

    [TestFixture]
    public class ServiceCollectionExtensionsTests
    {
        [Test]
        public void A_toolchain_cache_root_takes_uv_s_cache_and_python_with_it()
        {
            var toolchain = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "hypha-toolchain-" + Guid.NewGuid().ToString("N")));
            using var provider = new ServiceCollection()
                .AddHyphaKnowledge(options => options.ToolchainCacheRoot = toolchain)
                .BuildServiceProvider();

            var environment = provider.GetRequiredService<IUvProvisioner>().Environment;

            Assert.Multiple(() =>
            {
                Assert.That(environment[UvProvisioner.UvCacheVariable], Is.EqualTo(Path.Combine(toolchain.FullName, "uv-cache")));
                Assert.That(environment[UvProvisioner.UvPythonInstallVariable], Is.EqualTo(Path.Combine(toolchain.FullName, "python")));
            });
        }

        [Test]
        public async Task The_extractor_is_unpacked_under_the_toolchain_root_when_the_root_has_no_tools()
        {
            var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "hypha-root-" + Guid.NewGuid().ToString("N")));
            var toolchain = new DirectoryInfo(Path.Combine(root.FullName, "toolchain"));

            try
            {
                using var provider = new ServiceCollection()
                    .AddHyphaKnowledge(options =>
                    {
                        options.RepositoryRoot = root;
                        options.ToolchainCacheRoot = toolchain;
                    })
                    .BuildServiceProvider();

                var project = await provider.GetRequiredService<ISpecExtractProject>().EnsureAsync();

                Assert.That(project.FullName, Is.EqualTo(Path.Combine(toolchain.FullName, SpecExtractProject.FolderName)));
            }
            finally
            {
                root.Delete(recursive: true);
            }
        }

        [Test]
        public void Without_a_toolchain_cache_root_the_toolchain_is_kept_in_the_home_folder()
        {
            var home = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "hypha-home-" + Guid.NewGuid().ToString("N")));
            using var provider = new ServiceCollection()
                .AddHyphaKnowledge(options => options.Home = home)
                .BuildServiceProvider();

            var environment = provider.GetRequiredService<IUvProvisioner>().Environment;

            Assert.Multiple(() =>
            {
                Assert.That(environment[UvProvisioner.UvCacheVariable], Is.EqualTo(Path.Combine(home.FullName, "toolchain", "uv-cache")));
                Assert.That(environment[UvProvisioner.UvPythonInstallVariable], Is.EqualTo(Path.Combine(home.FullName, "toolchain", "python")));
                Assert.That(home.Exists, Is.False, "resolving the services creates nothing");
            });
        }

        [Test]
        public void Resolves_the_release_operation_lock_and_its_process_probe()
        {
            using var provider = new ServiceCollection()
                .AddHyphaKnowledge(options => options.RepositoryRoot = new DirectoryInfo(Path.GetTempPath()))
                .BuildServiceProvider();

            Assert.Multiple(() =>
            {
                Assert.That(provider.GetService<IReleaseOperationLock>(), Is.TypeOf<ReleaseOperationLock>());
                Assert.That(provider.GetService<IProcessProbe>(), Is.TypeOf<SystemProcessProbe>());
            });
        }

        [Test]
        public void Resolves_the_knowledge_lookup()
        {
            using var provider = new ServiceCollection()
                .AddHyphaKnowledge(options => options.RepositoryRoot = new DirectoryInfo(Path.GetTempPath()))
                .BuildServiceProvider();

            Assert.That(provider.GetService<IKnowledgeLookup>(), Is.TypeOf<KnowledgeLookup>());
        }

        [Test]
        public void Resolves_every_upstream_service()
        {
            using var provider = new ServiceCollection().AddHyphaKnowledge().BuildServiceProvider();

            Assert.Multiple(() =>
            {
                Assert.That(provider.GetService<IReleaseDiscovery>(), Is.Not.Null);
                Assert.That(provider.GetService<ICommitResolver>(), Is.Not.Null);
                Assert.That(provider.GetService<IReleaseFetcher>(), Is.Not.Null);
                Assert.That(provider.GetService<IReleaseCheck>(), Is.TypeOf<ReleaseCheck>(), "hypha check and hypha_check_releases resolve it");
            });
        }

        [Test]
        public void Resolves_the_grammar_services_by_their_interfaces()
        {
            // They are resolved rather than constructed so the CLI (#81) composes them once, and so a
            // caller can substitute one, which is also why they are not static despite holding no
            // per-call state.
            using var provider = new ServiceCollection().AddHyphaKnowledge().BuildServiceProvider();

            Assert.Multiple(() =>
            {
                Assert.That(provider.GetService<IGrammarParser>(), Is.Not.Null);
                Assert.That(provider.GetService<IGrammarLinks>(), Is.Not.Null);
                Assert.That(provider.GetService<IGrammarReference>(), Is.Not.Null);
            });
        }

        [Test]
        public void Resolves_the_textual_notation_services_by_their_interfaces()
        {
            using var provider = new ServiceCollection().AddHyphaKnowledge().BuildServiceProvider();

            Assert.Multiple(() =>
            {
                Assert.That(provider.GetService<ISurfaceForms>(), Is.Not.Null);
                Assert.That(provider.GetService<INotationRenderer>(), Is.Not.Null);
                Assert.That(provider.GetService<IModelCatalog>(), Is.Not.Null);
            });
        }

        [Test]
        public void Resolves_the_cross_reference_services_by_their_interfaces()
        {
            using var provider = new ServiceCollection().AddHyphaKnowledge().BuildServiceProvider();

            Assert.Multiple(() =>
            {
                Assert.That(provider.GetService<ICrossReferenceBuilder>(), Is.Not.Null);
                Assert.That(provider.GetService<IKnowledgeReader>(), Is.Not.Null);
            });
        }

        [Test]
        public void Resolves_the_layout_at_the_root_it_is_given()
        {
            var root = new DirectoryInfo(TestContext.CurrentContext.WorkDirectory);

            using var provider = new ServiceCollection()
                .AddHyphaKnowledge(options => options.RepositoryRoot = root)
                .BuildServiceProvider();

            Assert.That(provider.GetRequiredService<IKnowledgeLayout>().Root.FullName, Is.EqualTo(root.FullName));
        }

        [Test]
        public void A_given_root_wins_over_the_home_folder()
        {
            var root = new DirectoryInfo(TestContext.CurrentContext.WorkDirectory);
            var home = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "hypha-home-" + Guid.NewGuid().ToString("N")));

            using var provider = new ServiceCollection()
                .AddHyphaKnowledge(options =>
                {
                    options.RepositoryRoot = root;
                    options.Home = home;
                })
                .BuildServiceProvider();

            Assert.That(provider.GetRequiredService<IKnowledgeLayout>().Root.FullName, Is.EqualTo(root.FullName));
        }

        [Test]
        public void A_relative_HYPHA_HOME_with_a_root_alone_is_refused_when_the_layout_is_resolved()
        {
            var root = new DirectoryInfo(TestContext.CurrentContext.WorkDirectory);

            WithHyphaHome("relative-home", () =>
            {
                using var provider = new ServiceCollection()
                    .AddHyphaKnowledge(options => options.RepositoryRoot = root)
                    .BuildServiceProvider();

                Assert.That(
                    () => provider.GetRequiredService<IKnowledgeLayout>(),
                    Throws.InvalidOperationException.With.Message.Contains(HyphaHome.EnvironmentVariable));
            });
        }

        [Test]
        public void A_relative_HYPHA_HOME_is_not_refused_when_a_home_folder_is_given()
        {
            var root = new DirectoryInfo(TestContext.CurrentContext.WorkDirectory);
            var home = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "hypha-home-" + Guid.NewGuid().ToString("N")));

            WithHyphaHome("relative-home", () =>
            {
                using var provider = new ServiceCollection()
                    .AddHyphaKnowledge(options =>
                    {
                        options.RepositoryRoot = root;
                        options.Home = home;
                    })
                    .BuildServiceProvider();

                Assert.That(provider.GetRequiredService<IKnowledgeLayout>().Root.FullName, Is.EqualTo(root.FullName));
            });
        }

        [Test]
        public async Task Without_a_root_a_chosen_home_folder_wins_over_the_checkout_above_the_assembly()
        {
            // The tests run inside the repository, so a checkout is found above the assembly; a home
            // folder that was chosen still wins over it, and the knowledge and the lock live there.
            var home = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "hypha-home-" + Guid.NewGuid().ToString("N")));

            try
            {
                using var provider = new ServiceCollection()
                    .AddHyphaKnowledge(options => options.Home = home)
                    .BuildServiceProvider();

                Assert.That(provider.GetRequiredService<IKnowledgeLayout>().Root.FullName, Is.EqualTo(home.FullName));

                await using (await provider.GetRequiredService<IReleaseOperationLock>().AcquireAsync())
                {
                    Assert.That(File.Exists(Path.Combine(home.FullName, ReleaseOperationLock.FileName)), Is.True);
                }
            }
            finally
            {
                home.Refresh();
                if (home.Exists)
                {
                    home.Delete(recursive: true);
                }
            }
        }

        [Test]
        public void Without_a_root_or_a_chosen_home_folder_the_checkout_above_the_assembly_is_used()
        {
            if (HyphaHome.Configured() is not null)
            {
                Assert.Ignore("HYPHA_HOME is set on this machine, and it wins over the checkout.");
            }

            using var provider = new ServiceCollection().AddHyphaKnowledge().BuildServiceProvider();

            Assert.That(provider.GetRequiredService<IKnowledgeLayout>().Root.FullName, Is.EqualTo(Repository.Layout!.Root.FullName));
        }

        [Test]
        public void Configures_the_named_client_for_the_github_api()
        {
            using var provider = new ServiceCollection().AddHyphaKnowledge().BuildServiceProvider();

            var client = provider.GetRequiredService<IHttpClientFactory>()
                .CreateClient(ServiceCollectionExtensions.UpstreamClientName);

            Assert.Multiple(() =>
            {
                Assert.That(client.BaseAddress, Is.EqualTo(Upstream.DefaultApiBaseAddress));
                Assert.That(client.DefaultRequestHeaders.UserAgent.ToString(), Does.Contain("mycelium-hypha"));
                Assert.That(
                    client.DefaultRequestHeaders.Accept.Select(header => header.MediaType), Does.Contain("application/vnd.github+json"));
            });
        }

        [Test]
        public void An_explicit_token_authenticates_the_client()
        {
            using var provider = new ServiceCollection()
                .AddHyphaKnowledge(options => options.Token = "explicit")
                .BuildServiceProvider();

            var client = provider.GetRequiredService<IHttpClientFactory>()
                .CreateClient(ServiceCollectionExtensions.UpstreamClientName);

            Assert.Multiple(() =>
            {
                Assert.That(client.DefaultRequestHeaders.Authorization!.Scheme, Is.EqualTo("Bearer"));
                Assert.That(client.DefaultRequestHeaders.Authorization.Parameter, Is.EqualTo("explicit"));
            });
        }

        [Test]
        public void An_alternate_api_host_reaches_the_services()
        {
            // Sonar S1075 aside, this is what lets the fetch tests point at a stub rather than github.com.
            var host = new Uri("https://ghe.example.invalid/api/v3/");

            using var provider = new ServiceCollection()
                .AddHyphaKnowledge(options => options.ApiBaseAddress = host)
                .BuildServiceProvider();

            var client = provider.GetRequiredService<IHttpClientFactory>()
                .CreateClient(ServiceCollectionExtensions.UpstreamClientName);

            Assert.That(client.BaseAddress, Is.EqualTo(host));
        }

        [Test]
        public void The_services_are_shared_so_connections_are_reused()
        {
            // Connection reuse is the whole reason for moving off urllib; a transient fetcher would
            // hand each caller its own client and give that back.
            using var provider = new ServiceCollection().AddHyphaKnowledge().BuildServiceProvider();

            var first = provider.GetRequiredService<IReleaseFetcher>();
            var second = provider.GetRequiredService<IReleaseFetcher>();

            Assert.That(first, Is.SameAs(second));
        }

        [Test]
        public void Resolves_the_api_services_by_their_interfaces()
        {
            using var provider = new ServiceCollection().AddHyphaKnowledge().BuildServiceProvider();

            Assert.Multiple(() =>
            {
                Assert.That(provider.GetService<IApiLayout>(), Is.InstanceOf<ApiLayout>());
                Assert.That(provider.GetService<IApiDiscovery>(), Is.InstanceOf<ApiDiscovery>());
                Assert.That(provider.GetService<IDocumentDownloader>(), Is.InstanceOf<HttpDocumentDownloader>());
                Assert.That(provider.GetService<IApiInstaller>(), Is.InstanceOf<ApiInstaller>());
                Assert.That(provider.GetService<IApiRemover>(), Is.InstanceOf<ApiRemover>());
            });
        }

        [Test]
        public void The_api_layout_sits_over_the_roots_the_knowledge_layout_was_given()
        {
            // One pair of roots for both axes: --repository-root and --output mean the same thing to
            // `hypha api generate` as they do to `hypha generate`.
            var root = new DirectoryInfo(TestContext.CurrentContext.WorkDirectory);
            var output = new DirectoryInfo(Path.Combine(TestContext.CurrentContext.WorkDirectory, "elsewhere"));

            using var provider = new ServiceCollection()
                .AddHyphaKnowledge(options =>
                {
                    options.RepositoryRoot = root;
                    options.OutputRoot = output;
                })
                .BuildServiceProvider();

            var layout = provider.GetRequiredService<IApiLayout>();

            Assert.Multiple(() =>
            {
                Assert.That(
                    layout.Sources("2026-04").FullName,
                    Is.EqualTo(Path.Combine(root.FullName, "sources", "api", "2026-04")));
                Assert.That(
                    layout.Knowledge("2026-04").FullName,
                    Is.EqualTo(Path.Combine(output.FullName, "knowledge", "api", "2026-04")));
            });
        }

        [Test]
        public void The_document_client_carries_no_credentials_even_when_a_token_is_configured()
        {
            // The GitHub token is a credential for one host. The PIM model is read from another.
            using var provider = new ServiceCollection()
                .AddHyphaKnowledge(options => options.Token = "explicit")
                .BuildServiceProvider();

            var factory = provider.GetRequiredService<IHttpClientFactory>();
            var documents = factory.CreateClient(ServiceCollectionExtensions.DocumentClientName);

            Assert.Multiple(() =>
            {
                Assert.That(documents.DefaultRequestHeaders.Authorization, Is.Null);
                Assert.That(documents.DefaultRequestHeaders.Contains("Authorization"), Is.False);
                Assert.That(
                    documents.DefaultRequestHeaders.ToString(), Does.Not.Contain("explicit"),
                    "the token must not reach the document host under any header");
                Assert.That(
                    factory.CreateClient(ServiceCollectionExtensions.UpstreamClientName)
                        .DefaultRequestHeaders.Authorization!.Parameter,
                    Is.EqualTo("explicit"),
                    "the same composition still authenticates the upstream client");
            });
        }

        [Test]
        public void The_document_client_identifies_itself_and_is_not_bound_to_the_github_api()
        {
            using var provider = new ServiceCollection().AddHyphaKnowledge().BuildServiceProvider();

            var client = provider.GetRequiredService<IHttpClientFactory>()
                .CreateClient(ServiceCollectionExtensions.DocumentClientName);

            Assert.Multiple(() =>
            {
                Assert.That(client.DefaultRequestHeaders.UserAgent.ToString(), Does.Contain("mycelium-hypha"));
                Assert.That(client.BaseAddress, Is.Null);
                Assert.That(
                    client.DefaultRequestHeaders.Accept.Select(header => header.MediaType),
                    Does.Not.Contain("application/vnd.github+json"));
            });
        }

        [Test]
        public void No_api_generator_is_registered_among_the_language_generators()
        {
            // An API generator is an IKnowledgeGenerator too, so it could be registered under that
            // type by mistake, and `hypha generate` would then run it for every language release.
            using var provider = new ServiceCollection().AddHyphaKnowledge().BuildServiceProvider();

            Assert.That(
                provider.GetServices<IKnowledgeGenerator>(),
                Has.None.InstanceOf<IApiKnowledgeGenerator>());
        }

        [Test]
        public async Task The_upstream_client_records_the_rate_limit_of_every_response()
        {
            var services = new ServiceCollection().AddHyphaKnowledge();
            services
                .AddHttpClient(ServiceCollectionExtensions.UpstreamClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new RateLimited("7"));
            await using var provider = services.BuildServiceProvider();

            using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(ServiceCollectionExtensions.UpstreamClientName);
            using var response = await client.GetAsync(new Uri("repos/owner/repo/tags", UriKind.Relative));

            Assert.That(provider.GetRequiredService<GitHubRateLimit>().Remaining, Is.EqualTo(7));
        }

        [TestCase("explicit", null, null, true)]
        [TestCase(null, "from-github-token", null, true)]
        [TestCase(null, null, "from-gh-token", true)]
        [TestCase("  ", null, null, false)]
        [TestCase(null, null, null, false)]
        public void The_rate_limit_counts_as_authenticated_exactly_when_a_token_is_found(
            string? option, string? githubToken, string? ghToken, bool authenticated)
        {
            WithVariables(
                [("GITHUB_TOKEN", githubToken), ("GH_TOKEN", ghToken)],
                () =>
                {
                    using var provider = new ServiceCollection()
                        .AddHyphaKnowledge(options => options.Token = option)
                        .BuildServiceProvider();

                    Assert.That(provider.GetRequiredService<GitHubRateLimit>().Authenticated, Is.EqualTo(authenticated));
                });
        }

        // The tests in this assembly do not run in parallel, so the variables can be set for one test.
        private static void WithVariables((string Name, string? Value)[] variables, Action test)
        {
            var before = variables.Select(variable => (variable.Name, Value: Environment.GetEnvironmentVariable(variable.Name))).ToList();

            try
            {
                foreach (var (name, value) in variables)
                {
                    Environment.SetEnvironmentVariable(name, value);
                }

                test();
            }
            finally
            {
                foreach (var (name, value) in before)
                {
                    Environment.SetEnvironmentVariable(name, value);
                }
            }
        }

        private sealed class RateLimited(string remaining) : HttpMessageHandler
        {
            protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(
                System.Net.Http.HttpRequestMessage request, System.Threading.CancellationToken cancellationToken)
            {
                var response = new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent("[]") };
                response.Headers.Add(GitHubRateLimit.LimitHeader, "60");
                response.Headers.Add(GitHubRateLimit.RemainingHeader, remaining);

                return Task.FromResult(response);
            }
        }

        // The tests in this assembly do not run in parallel, so the variable can be set for one test.
        private static void WithHyphaHome(string value, Action test)
        {
            var before = Environment.GetEnvironmentVariable(HyphaHome.EnvironmentVariable);
            Environment.SetEnvironmentVariable(HyphaHome.EnvironmentVariable, value);

            try
            {
                test();
            }
            finally
            {
                Environment.SetEnvironmentVariable(HyphaHome.EnvironmentVariable, before);
            }
        }
    }
}
