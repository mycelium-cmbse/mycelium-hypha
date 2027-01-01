# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this repo is

Three related parts in one repository, scoped to the **OMG SysML v2 / KerML** standards (not UML):

1. The **`hypha` Claude plugin**: `.claude-plugin/`, `skills/`, `commands/`, `bin/`, and
   the `knowledge/` base the plugin reads at runtime. Nothing per-release under `knowledge/` is
   committed (see "Committed vs git-ignored" below): a plugin install fetches and generates it on the
   user's own machine, on request.
2. The **VS Code extension** in `extensions/vscode/`: a thin package that hands GitHub Copilot the
   hypha MCP server, by registering the `hypha serve` of the CLI it bundles as an MCP server
   definition provider. It has no tools, commands or storage of its own; the server reads
   `HYPHA_HOME`, like every other client. It is published on the Visual Studio Marketplace and on Open VSX, marked as a preview
   (`mycelium-cmbse.mycelium-hypha`, for Windows x64 and Linux x64/arm64) by the manually started
   *Publish VS Code extension* workflow (`.github/workflows/publish-vscode.yml`), through both
   registries' Trusted Publishing; see `extensions/vscode/DEVELOPMENT.md`.
3. The **generation pipelines** in `tools/` that build `knowledge/` from upstream OMG sources in
   `sources/`. The pipelines are not shipped with the Claude plugin; the VS Code extension packages
   only the specification extraction project required by the standalone CLI.

The two knowledge libraries share the `Hypha.Knowledge` namespace root. `Hypha.Knowledge`
(`tools/knowledge-gen`) holds the layout and manifests, the contracts every generated artifact is
written in, reading and looking names up, and discovery, fetching, generation and install / use /
remove. `Hypha.Knowledge.Metamodel` (`tools/metamodel-gen`) generates the metamodel from XMI; it
references `Hypha.Knowledge`, never the reverse, so uml4net and Handlebars stay out of the knowledge
library. `Hypha.Mcp` (`tools/hypha-mcp`) is the MCP server that `hypha serve` hosts: read-only
tools over `Hypha.Knowledge.Query` and `Hypha.Knowledge.Lookup`, each grouping related questions
behind a `question` argument whose values are the `hypha query` verb names; `hypha_check_releases`
over `IReleaseCheck`, which `hypha check` shares; the release tools over
`IReleaseOperations` (install, use, remove, each under the release lock), which send the
installer's and the builder's `KnowledgeProgress` as MCP progress notifications; one resource
template, `hypha://{tag}/{kind}/{name}`, over the generated pages; the prompts (guided flows that name
the tools to use); and the `instructions` that explain the grounding tiers. It references `Hypha.Knowledge`, never the reverse. A generator
and the code that reads its output use the same C# types, serialized through a
source-generated `JsonSerializerContext` (one per artifact, next to its types), not a
reflection-based `JsonSerializer` call.

**uml4net computes the UML semantics; the query API only reads them.** Inheritance closures,
inherited members, the owner of a redefined or subsetted feature, opposite ends and what redefines a
member in a metaclass's context are computed by `metamodel-gen` with uml4net and written to
`metamodel.json`. `Hypha.Knowledge.Query` reads, filters and shapes those facts; it never re-derives
them (no walking ancestors to collect members, no resolving a feature by its bare name). A question
that needs a fact the JSON does not hold is a generator change first.

**The diff compares generated files, one area at a time.** `Hypha.Knowledge.Comparison` holds an
`IAreaComparer` per area (`Subject`, `Area`, `Order`, `Compare(from, to)`), registered as a collection, and
`IVersionDiffer` runs those of one subject: `language`, `transformation` or `api`. Every change, whatever
its area, is one `VersionChange`. A comparer that cannot read its data throws
`KnowledgeLookupException`, which becomes that area's `not-compared` status and its reason, so the other
areas are still compared. Library models and examples are scanned for documentation and whitespace, never
parsed, and an answer never holds specification text.

## Build & test

**.NET** (`tools/metamodel-gen`, `tools/knowledge-gen`, `tools/hypha-mcp`, `tools/hypha-cli` and `tools/hypha-launcher`, `net10.0`, NUnit), from
repo root:

```sh
dotnet build mycelium-hypha.slnx
dotnet test mycelium-hypha.slnx
dotnet test mycelium-hypha.slnx --filter "FullyQualifiedName~MetamodelClosureTests"   # one fixture/test
dotnet test mycelium-hypha.slnx --filter "TestCategory=Live"   # [Explicit]: really fetches from GitHub
```

Nothing reaches the network in a normal run. The `Live` category is `[Explicit]`, so it is opt-in and
never in CI; set `GITHUB_TOKEN` before running it (the anonymous API allows 60 requests an hour).

**Python** (`tools/spec-extract`, Python ≥ 3.12), from `tools/spec-extract/`:

```sh
uv sync --extra dev                  # .venv from uv.lock: the versions CI and hypha generate use
uv run --extra dev ruff check .
uv run --extra dev pytest
uv run --extra dev pytest tests/test_clauses.py::test_detects_clauses_and_groups_body   # one test (or: -k <expr>)
```

Without uv, `python -m venv .venv` and `pip install -e .[dev]` also work, but install the newest
versions rather than the locked ones, so ruff and pytest may differ from CI.

## The CLI generates, the tests verify

Generation is driven by **`tools/hypha-cli`** (the `hypha` command), never by the test runner. No
test writes into `knowledge/`: running `dotnet test` leaves the working tree clean, and a test that
dirties it is a bug.

```sh
dotnet run --project tools/hypha-cli/Hypha.Tools -- generate            # all artifacts, all releases
dotnet run --project tools/hypha-cli/Hypha.Tools -- generate metamodel --tag 2026-05
dotnet run --project tools/hypha-cli/Hypha.Tools -- fetch --tag 2026-05 # sources/<tag>/
```

**The orchestration lives in the library, not in the fixtures.** Each artifact is an
`IKnowledgeGenerator` (`Artifact`, `Order`, `GenerateAsync(tag)`), registered as a collection, so a
full run is a loop over `Order`: metamodel (10), grammar references (20), textual notation (30),
keywords (33), model library (35), cross-references (40, last, because it reads the index and the
generated examples). That loop is `IKnowledgeBuilder<TGenerator>` (`KnowledgeBuilder`), registered
for both collections: `IKnowledgeBuilder<IKnowledgeGenerator>` for the releases and
`IKnowledgeBuilder<IApiKnowledgeGenerator>` for the API versions. `hypha generate` and `move-window`
run through it, and so does `IReleaseOperations.InstallAsync`, the MCP server's install. The CLI does not know the artifact names, so adding
a generator adds its verb.

**Progress** is one record, `KnowledgeProgress` (`Operation`, `Step`, `Done`, `Total`, `Message`),
reported through an `IProgress<KnowledgeProgress>` by the release and API installers (per file or
document) and by the builder (per artifact). The CLI shows it as a live display when its output is a
terminal; the MCP server sends it as progress notifications.

**Concurrent writers.** Manifests and generated files are written through `ReaderSafeFile` (a temporary
file beside the target, then renamed over it), never with `File.WriteAllText`, so a reader in
another process sees the old file or the new one, never half of one. An operation that changes
releases on its own takes `IReleaseOperationLock`, waiting for it as long as
`HyphaKnowledgeOptions.ReleaseLockWait` allows (ten minutes under `hypha serve`, none otherwise):
that is `IReleaseOperations`, which the MCP release tools run through.

`hypha move-window --tag <release>` is the one verb that deliberately crosses the CLI/test split
above: a maintainer-only, source-checkout-only convenience that drives fetch → generate → the rest of
this section's steps, then shells out to `dotnet test`/`pytest` as subordinate steps (re-extracting
specification text, re-blessing the `Hypha.Knowledge.Metamodel.Tests` `Expected/` fixtures, then a final
self-consistency regeneration check) before pruning whichever locally-installed releases fall outside
`--keep`. Nothing it does is committed automatically, and nothing it prunes was ever committed either
(see `tools/hypha-cli/README.md`).

**Where the knowledge lives.** The first of: `RepositoryRoot` (`--repository-root`); the source
checkout above the working directory (the CLI only, and not `hypha serve`, whose working directory an
AI client chooses); `HyphaKnowledgeOptions.Home` or `HYPHA_HOME`, when set; the source checkout above
the running assembly; and `HyphaHome`'s default location, `hypha` in the per-user application data
folder. The home folder is the one every client shares. The managed toolchain defaults to
`toolchain/` in it. The plugin's skills reach that folder through the MCP server, which the launcher
starts without `--repository-root`. A source checkout is a folder holding `sources/`, `knowledge/`
and `mycelium-hypha.slnx` (`KnowledgeLayout.Discover`): the two folders alone may be a user's own
project.
The first time `hypha` reads an empty `HYPHA_HOME`, `IKnowledgeMigration` copies in the releases the
plugin and the VS Code extension installed in their own folders (`ILegacyInstallLocator`), once;
`hypha migrate` does it on request.

Inputs are read from `RepositoryRoot`, output is written to `OutputRoot` (`--output`), which defaults
to the same folder. That separation is what lets `KnowledgeRegenerationTests` fetch a release fresh
and regenerate it twice into independent scratch folders, comparing the two runs **byte for byte**
against *each other*: proof the generators are deterministic, not that they match a committed
baseline, since nothing per-release is committed to compare against any more (see "Committed vs
git-ignored" below). After an intended format change, regenerate and review the diff by hand; the
one real "matches a known-good baseline" check left is `Hypha.Knowledge.Metamodel.Tests`' `Expected/`
golden files, re-blessed with its `[Explicit]` `Bless_expected_files` tests.

- `spec-extract`'s `test_generate.py` writes the git-ignored `knowledge/<tag>/spec/` from
  `sources/<tag>/specs/*.pdf`. That is now all Python does here, and it is the one place the old
  "tests write it" convention survives, because that output is never committed.
- A generator whose inputs are absent returns `Skipped` with a reason, so CI stays green without the
  copyrighted/optional inputs. Inputs that are present but would yield **wrong** output throw instead:
  a missing metamodel index, a clause title reaching the cross-references, a slug collision.
- "Interesting" metaclasses are discovered via `ModelInspector`, never hardcoded.

## The Systems Modeling API is a second version axis

The **Systems Modeling API & Services** knowledge (PIM, REST/HTTP PSM, API specification text, and
the cross-reference between them) is not part of a language release. Everything about it is parallel
to the release machinery rather than folded into it:

- **Layout:** `sources/api/<version>/` and `knowledge/api/<version>/`, with its own manifest
  `knowledge/api/versions.json` and its own default (`IApiLayout`, `ApiVersionManifest`). All of it is
  git-ignored by the same root-anchored `/sources/*/` and `/knowledge/*/` patterns.
- **Version:** a tag of `Systems-Modeling/SysML-v2-API-Services` that is also a language release tag
  (`ApiCatalog`), since the specification PDF and the KerML model the PIM refers to are read from the
  language repositories at the same tag, and that is not older than `ApiCatalog.EarliestVersion`
  (`2025-02`): the PIM is one fixed OMG document of that date, so an older tag would pair it with an
  earlier PSM. API-Services has not been tagged for every release since, so the newest API version is
  normally older than the newest release.
- **Inputs:** the OpenAPI document (API-Services), the specification PDF (Release), the KerML XMI
  (Pilot-Implementation), and the PIM XMI: the one input **not** in any repository, fetched from the
  OMG document server (`HyphaKnowledgeOptions.PimAddress`) through a credential-free client.
- **Generators:** `IApiKnowledgeGenerator`, the same contract as `IKnowledgeGenerator` but registered
  as a **separate collection**: `pim` (10, in `tools/metamodel-gen`, reusing the metamodel
  generators with `ModelVocabulary.Model`), `openapi` (20), `spec` (30), `cross-references` (40). A
  generator registered under the wrong interface would run against the wrong kind of tag.
- **CLI:** `hypha api discover|fetch|generate|list|use|remove`. `generate` reuses
  `GenerateCommand.Handler` through a `GenerationScope`; `check` and `move-window` know only the
  language releases. The MCP release tools take an `axis` argument (`release` or `api`) and install,
  switch and remove an API version through `IApiOperations`, under the same release-operation lock.
- **Cross-references:** `knowledge/api/<version>/cross-references.json` carries identifiers only,
  never clause text, and every edge names the `method` that produced it; a link the specification or
  the OpenAPI document **states** (`mapping-table`, `type-constant`) is preferred over one matched on
  a name (`same-name`).

## Committed vs git-ignored (and why)

Nothing per-release is committed any more, for anything: not a rolling window of it, not one
release. Every release's inputs and generated knowledge live entirely on the user's own machine, one
uniform model instead of the licensing-driven split this used to have. See `skills/version-management/
SKILL.md` for the interactive check, install, use and remove surface (the MCP release tools) that
drives it.

- **Git-ignored, per release:** `sources/<tag>/` (fetched inputs: XMI, textual sources, specification
  PDFs) and `knowledge/<tag>/` (everything generated from them: metamodel, textual-notation,
  model-library, cross-references.json, and, when the specifications are present, spec/), plus
  `knowledge/versions.json`, the manifest recording which releases are installed locally and which one
  is the default. `.gitignore`'s `/sources/*/` and `/knowledge/*/` patterns are root-anchored so they
  only match this per-repository-root layout, not the small, deliberately-committed XMI fixture under
  `tools/metamodel-gen/Hypha.Knowledge.Metamodel.Tests/Fixtures/` (see below).
- **Committed, not per release:** `knowledge/README.md`, `knowledge/cross-references.schema.json`,
  `knowledge/model-library.schema.json`, `knowledge/keywords.schema.json`, `knowledge/grammar.schema.json`, `knowledge/examples.schema.json`, `knowledge/metamodel.schema.json`, `knowledge/api-cross-references.schema.json` (hand-authored, describe the shape rather than one release's
  content); `sources/PrimitiveTypes.xmi` (the OMG UML primitives library, shared and tag-independent);
  and the plugin's top-level `bin/`: `hypha-launch.exe` and `<rid>/hypha-launch`, the NativeAOT launcher of the MCP
  server (`tools/hypha-launcher/Hypha.Launcher`), its POSIX dispatch script `hypha-launch` and
  `hypha-launch.json`, the `hypha` version it starts (see `tools/hypha-launcher/README.md`).
  These are the only compiled binaries this repository commits; `.gitignore` excludes `bin/` at every
  other depth. Also committed, and rendered from `manifest.source.json` like the plugin's own manifest
  (`PackageManifestTests` fails when one drifts): the Agent Plugins `plugin.json` and `mcp.json`,
  `gemini-extension.json`, and `packaging/mcpb/manifest.json`, the manifest of the Claude Desktop
  bundle that `desktop-bundle.yml` packs from `bin/` when a plugin tag is pushed, and attaches when
  that release is published.
- **Committed as a test fixture, not a distributed one:** `tools/metamodel-gen/Hypha.Knowledge.Metamodel.Tests
  /Fixtures/xmi/` holds one real release's XMI (captured from `TestModel.FixtureTag`), so
  `Hypha.Knowledge.Metamodel.Tests` has something real to exercise the generators against without a network
  fetch. It lives under `tools/`, which is never shipped with the plugin (see "What this repo is"
  above), so committing it does not reintroduce a distributed knowledge floor; it only means this one
  fixture release is no longer regression-tested against every other release, which is the accepted
  consequence of dropping the committed floor entirely.
- **Git-ignored, never commit, for any release:** `sources/<tag>/specs/*.pdf` and the generated
  `knowledge/<tag>/spec/`. These are **full verbatim OMG specification text**; the OMG license forbids
  redistributing it, so it is regenerated locally only. `hypha generate`'s `spec` artifact
  (`SpecGenerator`) drives this: it fetches and caches `uv`, which resolves or fetches a matching
  Python itself and runs `tools/spec-extract` through it, so this no longer needs a maintainer source
  checkout or a pre-provisioned `.venv`, only the PDFs (`hypha fetch`, by default) and, the first time,
  network access to provision `uv`. A source checkout runs its own `tools/spec-extract`; anywhere else
  (`HYPHA_HOME`) `ISpecExtractProject` unpacks the copy embedded in `Hypha.Knowledge` into
  `toolchain/spec-extract/`, next to `uv`. The MCP server's `hypha_install_release` fetches the PDFs by
  default, and says in its answer when the specification text was skipped.
- Exact upstream sources, commits and licenses are recorded in `sources/README.md` and `NOTICE`.
  (Metamodel XMI ← `SysML-v2-Pilot-Implementation`; PDFs + textual sources ← `SysML-v2-Release`.)

## Determinism of generated artifacts

Anything generated must still be byte-stable: sort collections with `StringComparer.Ordinal`, emit LF
(`.gitattributes` pins `knowledge/** eol=lf`), and include no timestamps, machine paths, or
culture-sensitive formatting. JSON uses `System.Text.Json` with fixed options and `\r\n`→`\n`
normalization. That property is what `KnowledgeRegenerationTests` checks now (two independent runs
must match each other byte for byte; see "The CLI generates, the tests verify" above), and it is what
`Hypha.Knowledge.Metamodel.Tests`' `Expected/` golden files check against the committed XMI fixture; neither
kind of test tolerates non-deterministic output.

## Knowledge-base shape (what the skills consume)

- `knowledge/metamodel/elements/<Name>.md`: one file per metaclass / enumeration / primitive, with
  front matter, Generalizations/Specializations, **Owned features**, an **Inherited features** table giving
  the *full effective* feature set (read it directly; do not re-walk the generalization chain),
  **Operations** (signature + `bodyCondition` OCL), and Constraints (OCL). `index.md` + `index.json`
  resolve a name → element.
- `knowledge/spec/{kerml,sysml2,sysml2-transformation}/<clause>.md`: verbatim clause text + front matter
  (`clause`, `title`, `document`, `version`, `pages`, `normative`), plus `index.md` / `index.json`.
  `sysml2-transformation` (SysML v2 Part 2, the SysML v1 to v2 mapping) is optional: a release is
  complete without it, searches read it only when it is named, and no cross-reference links to it.
- `knowledge/<tag>/textual-notation/grammar-{kerml,sysml,graphical}.md`: every production grouped by
  specification clause, with the metaclass it builds, the clause it is defined in and the metamodel
  features it populates. All three are **stated by the grammar**, not matched on a name.
- `knowledge/<tag>/textual-notation/grammar.json` (+ `knowledge/grammar.schema.json`): the same
  productions with their text, for programs. The diff reads it.
- `knowledge/<tag>/textual-notation/index.md`: the release's keyword reference (read from its own
  BNF) and a link to every example; and `examples/`, one page per model the release ships (309),
  each ` ```sysml ` / ` ```kerml ` block a **byte-exact copy** of a `sources/<tag>/textual/` model,
  with front matter naming its upstream path and the metaclasses it declares; `examples/index.json`
  (+ `knowledge/examples.schema.json`) lists them by page name, which is the name a `hypha://` address
  and `hypha_lookup` `examples` take.
- `knowledge/<tag>/textual-notation/keywords.json` (+ `knowledge/keywords.schema.json`): per grammar,
  each keyword and operator with the productions that write it and the metaclasses whose syntax
  includes it, following only **bare calls** (a reference that is not an assignment's value) into
  productions that build nothing, the same metaclass or a supertype. The `sysml` table also holds
  what the KerML expressions SysML calls without defining write (`syntaxFrom: "kerml"`), followed
  only within the clauses that define them. `IKnowledgeQuery.Keyword` reads it.

- `knowledge/<tag>/cross-references.json` (+ `knowledge/cross-references.schema.json`): element →
  clause **identifier**, grammar production, the metamodel features its syntax populates, and worked
  examples. Every edge carries its provenance tier and the method that produced it. **Never contains
  clause text**: that is what would have let it be committed while `knowledge/<tag>/spec/` could not,
  back when a rolling window of releases was committed at all; the distinction no longer matters for
  what ships in git (nothing per-release does, see "Committed vs git-ignored" above), but it still
  matters for what a spec-citation answer may quote versus merely cite.

## spec-extract pipeline (layered, char-based)

Each layer is a pure function, unit-tested on synthetic data; a skip-if-absent test exercises the real
PDF: `pdf_reader` (positioned chars) → `layout` (reading-ordered lines: multi-column ordering +
running header/footer stripping) → `clauses` (heading detection via a successor-numbering rule) →
`normative` (code / note / example blocks) → `markdown` → `pipeline`.

## Conventions

- **Git workflow:** never work directly on `development` or `main`. Branch `GH<issue-number>` off
  `development`, and open the PR back into `development` (see `.github/CONTRIBUTING.md`). Ask before
  committing or pushing. Commit subject: `[Verb] <summary>; fixes #<n>`.
- **C#:** block-scoped namespaces with `using`s *inside* the namespace, one public type per file, NUnit,
  the `mycelium-hypha.slnx` solution (the XML format, not the classic `.sln`).
- **License header:** every source file (C#, Python, TypeScript and JavaScript) opens with two SPDX
  comment lines and nothing else: `SPDX-FileCopyrightText: 2026 Starion Group S.A.` and
  `SPDX-License-Identifier: Apache-2.0`, as `//` or `#` comments. The root `.editorconfig`'s
  `file_header_template` writes it into new C# files. The Handlebars templates carry it in a
  `{{!-- --}}` comment, which renders nothing. Every other file (Markdown, JSON, project and
  settings files, workflows, the committed binaries) is covered by `REUSE.toml`, which also states
  the upstream copyright and license of each committed third-party file, with each license text in
  `LICENSES/`; a new third-party file needs an entry there and in `NOTICE`. CI runs `reuse lint`, so
  a file neither covers fails the build.
- **C# dependencies and DI:** well-established NuGet packages are welcome; prefer a maintained
  library over hand-rolling infrastructure. Services are registered through
  `Microsoft.Extensions.DependencyInjection` and resolved rather than constructed, so the CLI
  (see #81) composes them in one place. Keep constructors injectable and free of hidden statics.
  Anything a caller can vary belongs on `HyphaKnowledgeOptions`, not as another optional parameter on
  `AddHyphaKnowledge`; anything a caller might want to watch goes through `ILogger`, not `Console`.
- **Python:** ruff-clean, standard-library-friendly; each file carries the SPDX license header.
- **Prose/docs, comments and XML docs** use no dashes as punctuation: neither the en dash nor the em
  dash. Rewrite the sentence with a comma, a colon, parentheses, a semicolon or a full stop instead;
  hyphens in compound words (`read-only`) are fine. This covers CHANGELOG entries, issues, PRs and
  commit messages too.
