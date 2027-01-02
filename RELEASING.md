# Releasing

Three things ship from this repository, on **independent version lines**:

| What | Tag | Released by |
| --- | --- | --- |
| the `hypha` **tools** (the CLI, and `hypha serve`, the MCP server) | `tools-vX.Y.Z` | [the Release workflow](#releasing-the-tools) |
| the `hypha` **plugin** (skills, the MCP server launcher, the client manifests) | `vX.Y.Z` | [the steps below](#releasing-the-plugin) |
| the **VS Code extension** | `code-vX.Y.Z` | the *Publish VS Code extension* workflow; see `extensions/vscode/DEVELOPMENT.md` |

The version lines are independent, but the releases are not: **the plugin depends on the tools.** Its launcher (`bin/hypha-launch`) starts no server of its own. On a client's first start it downloads the `hypha` that `bin/hypha-launch.json` names (`hyphaVersion`), from the GitHub release `tools-v<hyphaVersion>`, and hands the client over to `hypha serve`. The VS Code extension bundles that same `hypha`, taken from the archives of a `tools-v*` release. So:

- **The tools come first.** A plugin release, or an extension, that names a tools version must not be published before that tools release is: a client would find nothing to download, and start with only `hypha_status` saying why.
- A tools release on its own reaches no plugin user until a plugin release names it; `dotnet tool` users get it straight away.

## The order of a release

1. **The tools**, as a full release (`tools-vX.Y.Z`): run the Release workflow, which publishes the release itself. Check that the six archives and the SBOM are attached and that the release body still holds the `| asset | SHA256 |` table: the launchers of plugin 3.1.0 and earlier read it, and later ones check the hashes the plugin pins instead. Check that one archive's build provenance verifies: `gh attestation verify hypha-X.Y.Z-linux-x64.zip --repo mycelium-cmbse/mycelium-hypha`, and its SBOM, with `--predicate-type https://cyclonedx.org/bom` added. The same run then publishes [the container image](#the-container-image); check that too. Then start the **First start** workflow with that version: on every platform the plugin ships a launcher for, it makes the launcher's first start against the published release, as a client does, then an install and a query.
2. **The plugin** (`vX.Y.Z`), naming that tools version: set `hyphaVersion`, `hyphaSha256` and `hyphaImage` in `manifest.source.json` to it, its archives' hashes and its container image, with the plugin's own `version`, and follow [the steps](#steps). Run **Launcher binaries** first if `Hypha.Launcher` changed, so the committed launchers are current, or if a committed launcher has no build provenance yet: `gh attestation verify bin/linux-x64/hypha-launch --repo mycelium-cmbse/mycelium-hypha` fails for one built before the workflow attested them.
3. **The VS Code extension**, with the same tools release: start *Publish VS Code extension* with that version. It puts the release's own executables in the packages, after verifying the build provenance of their archives. Once published, the workflow tags that commit `code-vX.Y.Z`; a run that adds a target or a registry to that version later is started on this tag. It attests each VSIX before publishing; check one with `gh attestation verify hypha-<target>.vsix --repo mycelium-cmbse/mycelium-hypha`.
4. **The security and deployment profile**, once the extension is published to every registry it goes to (see `docs/security-profile/README.md`). Before the release, review the draft, `docs/security-profile/unreleased.md`, section by section against what the release changes: `SecurityProfileTests` keeps its tools, annotations, prompts, resource template, hosts, environment variables and `uv` pin in step with the code, but not the rest. After publishing, on a branch:
   - If the draft differs from the newest published profile, copy it to `vscode-<version>.md`. In the copy, rewrite the opening and "How this profile is kept" to say it is fixed to that version (as `vscode-1.0.0.md` does), and fill in everything marked "at release": the extension version and the commit it was published from, the tools version and tag every package's `out/cli/target.json` names, the .NET runtime each package carries, the SHA-256 of each VSIX and bundled executable per registry and platform, whether each VSIX passes `gh attestation verify`, whether each bundled executable is the one in the tools release's archive, and, in section 11, the plugin version with the hashes of its launcher binaries and of the tools archives.
   - Otherwise, point the new version at the published profile that still describes it.
   - Add the version's row to the index. Leave the draft in place for the next version.

The first release of `hypha serve` (#197) was this order with tools 2.0.0 and plugin 3.0.0, after the pre-release below had been verified, and nothing before it but that pre-release.

## A pre-release to verify first

Before a tools release that clients will download for the first time, verify a pre-release in every client (Step 9, #201, holds the list of checks):

1. Run the Release workflow with a pre-release version, such as `2.0.0-beta.1`. The workflow marks the GitHub release as a pre-release, and publishes it: the launcher asks GitHub for the release by its tag, which a draft would not answer to.
2. The workflow pushes the package to nuget.org as well, as a pre-release: `dotnet tool install` and `dotnet tool update` pass it by unless asked for it (`--prerelease`). It stays there; nuget.org can unlist a version but never delete it.
3. Name it in a checkout of the plugin: set `hyphaVersion` in `manifest.source.json` to `2.0.0-beta.1`, `hyphaSha256` to its archives' hashes and `hyphaImage` to its container image (step 2 below says how), and bless the manifests, on a branch. Load the plugin, and the client configurations, from that checkout, so each client's first start downloads the pre-release. Do not tag a plugin release for it.
4. Start the **First start** workflow with `2.0.0-beta.1`. It covers the platforms and the POSIX dispatch without a client; the clients themselves are checked by hand, each from that checkout.
5. Once verified, release the same code as the full version (`2.0.0`) in [the order above](#the-order-of-a-release).

## Releasing the plugin

The plugin is published from this repository through `.claude-plugin/marketplace.json`. The plugin entry pins its **source to a git tag** (`source.ref`), so users install a known, reproducible commit rather than the tip of `development`.

How Claude Code resolves a release:

- **Marketplace catalog** (`marketplace.json`) is read from the repo's default branch (`development`) when a user runs `/plugin marketplace add mycelium-cmbse/mycelium-hypha`.
- **Plugin content** is fetched from the tag named in the `hypha` entry's `source.ref`.
- The `version` field in `.claude-plugin/plugin.json` gates updates: existing users are only prompted to update when it changes (not on every `development` commit).

A release therefore means: **bump the version, point the source at a new tag, and create that tag.**

## Steps

1. Get `development` into a releasable state (all intended PRs merged, `dotnet test` / `pytest` green), and publish the tools release the plugin will name, if it is a new one.
2. On a branch off `development`:
   - `manifest.source.json`: bump `version` to `X.Y.Z`, and set `hyphaVersion` to the tools release the launcher should download and `hyphaSha256` to the SHA-256 of each of that release's archives, by platform. It is the one place each is written; never edit a manifest by hand. Once the tools release is published, take the hashes from GitHub, and check each archive's build provenance before pinning its hash: the launcher trusts what is pinned here.
     ```sh
     gh api repos/mycelium-cmbse/mycelium-hypha/releases/tags/tools-vA.B.C \
       --jq '.assets[] | select(.name | endswith(".zip")) | "\(.name) \(.digest)"'
     gh release download tools-vA.B.C --repo mycelium-cmbse/mycelium-hypha --pattern '*.zip'
     for archive in hypha-A.B.C-*.zip; do gh attestation verify "$archive" --repo mycelium-cmbse/mycelium-hypha; done
     sha256sum hypha-A.B.C-*.zip   # the same as GitHub's digests
     ```
   - In the same file, set `hyphaImage` to that release's container image by its digest, `ghcr.io/mycelium-cmbse/mycelium-hypha@sha256:...`: the launcher starts exactly that image when a user turns on **Run mycelium-hypha in a container**. `dotnet test` fails for a tools version after 3.0.0 without one. Check its build provenance first; the command names the digest it checked:
     ```sh
     gh attestation verify oci://ghcr.io/mycelium-cmbse/mycelium-hypha:A.B.C --repo mycelium-cmbse/mycelium-hypha
     ```
   - Write the manifests from it: `dotnet test mycelium-hypha.slnx --filter "FullyQualifiedName~PackageManifestTests.Bless_the_manifests"`. That sets `version` in `.claude-plugin/plugin.json`, `plugin.json` and `gemini-extension.json`, the `hypha` entry's `source.ref` in `.claude-plugin/marketplace.json` to `vX.Y.Z`, and `bin/hypha-launch.json`, with the hashes and the image. `dotnet test` fails while a manifest differs from the source.
   - Check the pinned hashes and the pinned image against what is published: `python .github/scripts/check_pinned_hashes.py`. The pull request and the **Claude Desktop bundle** workflow run it too, and fail on a difference.
   - `CHANGELOG.md`: move the `[Unreleased]` items under a new `## [X.Y.Z] - <YYYY-MM-DD>` heading and leave a fresh empty `[Unreleased]`.
   - `CITATION.cff`: set both `version` fields to `X.Y.Z` and both `date-released` fields to the release date. `dotnet test` fails while a `version` differs from `manifest.source.json`.
   - Open a PR into `development` and merge it.
3. Tag the merged commit and push the tag (the actual publish):
   ```sh
   git tag -a vX.Y.Z -m "hypha vX.Y.Z" <merge-commit>
   git push origin vX.Y.Z
   ```
   Tag **after** the PR merges, so the tagged tree already carries the bumped `version`.
4. Users receive it via `/plugin marketplace update` → `/reload-plugins` (prompted because `version` changed).
5. Pushing the tag starts the **Claude Desktop bundle** workflow (`desktop-bundle.yml`), which publishes the release. It packs `hypha-X.Y.Z.mcpb` from the tagged tree (`packaging/mcpb/manifest.json`, the launchers in `bin/` and an icon), generates `hypha-launch-X.Y.Z.cdx.json`, the CycloneDX SBOM of the launchers, attests the bundle's build provenance and its SBOM, and publishes the GitHub release `vX.Y.Z` with both attached, marked latest. Its notes name the tools version and hold the version's section of `CHANGELOG.md` (`.github/scripts/plugin_release_notes.py`), so write that section for the people who update. It refuses a tag whose version the manifest does not carry, so bless the manifests (step 2) before tagging, and a tag that has a release already. The launchers in the bundle are the committed ones: run **Launcher binaries** first if `Hypha.Launcher` changed since they were built.
6. Check that the release is there with both assets, since the README sends Claude Desktop users to it, and that `gh attestation verify hypha-X.Y.Z.mcpb --repo mycelium-cmbse/mycelium-hypha` accepts the bundle, with and without `--predicate-type https://cyclonedx.org/bom`. If the run failed before publishing, start it again by hand on the tag, not on a branch, since the attestation names the commit the run is on: `gh workflow run desktop-bundle.yml --ref vX.Y.Z -f tag=vX.Y.Z`.

## Conventions

- `version` (no `v`) in `manifest.source.json`, and so in every manifest, always equals the tag minus its leading `v` (`version: "1.0.0"` ↔ tag `v1.0.0` ↔ `source.ref: "v1.0.0"`).
- `hyphaVersion` in `manifest.source.json` is the tools release the launcher downloads (`bin/hypha-launch.json`), on its own version line: bump it, and bless, when a new `tools-v*` release should reach plugin users, and only once that release is published.
- Use [Semantic Versioning](https://semver.org/) and [Keep a Changelog](https://keepachangelog.com/).
- Never point `source.ref` at a tag that does not yet exist on the remote.

## Releasing the tools

The CLI ships three ways from one codebase: a `dotnet tool` package for anyone with the .NET 10 SDK, and a **self-contained** executable per platform for anyone without a toolchain, which is also what the plugin's launcher downloads, and [a container image](#the-container-image).

Run the **Release** workflow (`workflow_dispatch`) with a SemVer version. It builds and tests the solution, packs `Hypha.Tools`, publishes `win-x64` / `win-arm64` / `linux-x64` / `linux-arm64` / `osx-x64` / `osx-arm64` self-contained single files, generates `THIRD-PARTY-NOTICES.txt` for the bundled dependency closure and `hypha-tools-X.Y.Z.cdx.json`, the CycloneDX SBOM of `Hypha.Tools`' NuGet dependencies, attests the build provenance and the SBOM of each archive and the `.nupkg`, pushes the package to nuget.org, tags `tools-vX.Y.Z` and publishes the release with the archives, the package, the SBOM and the notices attached and their SHA-256 in the body. Releases are immutable, so nothing can be added to it afterwards, and it is not marked latest: the plugin's release is. Each archive and the `.nupkg` also carry an SPDX 2.2 SBOM under `_manifest/`.

- The push to nuget.org uses **trusted publishing**: `NuGet/login` exchanges the run's GitHub OIDC token for an API key that lasts an hour, so no key is stored. It needs a trusted publishing policy on nuget.org for `mycelium-cmbse/mycelium-hypha` and `release.yml`, and the `NUGET_USER` secret, the nuget.org profile name of the policy's owner (not an email address). It runs only after every check, since nuget.org never deletes a version, and the tag and the release only after it.
- A pre-release version (`1.2.3-beta.1`) is pushed to NuGet too, where it is marked as one, and the GitHub release is marked as a pre-release; see [A pre-release to verify first](#a-pre-release-to-verify-first).
- The workflow runs the full test suite first.
- It then **runs the published binary**: the `linux-x64` build fetches release 2026-05 (without the specification PDFs) and generates its knowledge. A single-file bundle can fail in ways the in-process tests cannot see (its assemblies have no location on disk), so the artifact that ships has to prove it still fetches and generates.
- The self-contained builds are published **without ReadyToRun**. Measured on Windows x64 in November 2026 (`hypha serve`, eleven runs each, the builds alternating), ReadyToRun answered the first query 230 ms sooner (674 ms from start instead of 903 ms; `initialize` 512 ms instead of 549 ms, the first `hypha_metaclass` 161 ms instead of 344 ms), but made the executable 133 MB instead of 89 MB and the very first start of a fresh download 1.3 s slower. A quarter of a second per start does not pay for half again the download.

### The container image

The last job of the Release workflow calls **Container image** (`container-image.yml`). It builds `packaging/container/Containerfile` from the release's tag, on an x64 and on an arm64 runner, installs release 2026-05 in each image, the specification text included, and only then publishes the two as `ghcr.io/mycelium-cmbse/mycelium-hypha:X.Y.Z` with their build provenance. A published version never changes: every change, a newer base image included, is a new tools release with a tag of its own, the workflow refuses a version that has an image already, and there is no `latest`.

- **Check it:** `gh attestation verify oci://ghcr.io/mycelium-cmbse/mycelium-hypha:X.Y.Z --repo mycelium-cmbse/mycelium-hypha`.
- **The first time only:** GitHub creates the package as private. Make it public in the package's settings, or nobody can pull it; GitHub does not allow making it private again.
- **When only this job fails**, the release itself is out. Start **Container image** by hand with the version. It builds from the version's tag, so when the cause is in the tagged files, release a new version.
- **A security fix in .NET or Alpine** is a new patch version of the tools. Every Wednesday, the day after Microsoft's security releases, **Container base images** (`container-base-images.yml`) looks for newer base images, opens a pull request that updates the `Containerfile`, and reports there whether the image built from it passes its test. Start it by hand for a fix that cannot wait. Merge the pull request, then release the tools as above.
- **That workflow needs a setting:** *Settings > Actions > General > Allow GitHub Actions to create and approve pull requests*. Without it the run fails after it has pushed its branch; the next run after the setting is on opens the pull request. A base image pull request that is closed is not proposed again.
