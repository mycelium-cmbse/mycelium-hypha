# Security and deployment profile: next version (unreleased)

This is the draft profile of the next version: it describes the code on `development`, which has not been published. It is for whoever prepares that release, and for an administrator who wants to know what the next version will change. To approve a published version, use that version's profile in the [index](README.md) instead.

A test (`SecurityProfileTests`) compares this draft with the code, so a change to the tools, their annotations, the prompts, the resource template, the network hosts, the environment variables or the `uv` pin fails the build until this file says so. When a version is published, this file is copied to `vscode-<version>.md`, its package hashes are added, and that copy is not rewritten again (see the [index](README.md) and `RELEASING.md`).

Each answer is marked:

- **Verified (code):** read in the source at the commit or tag named.
- **Verified (package):** checked in the published package.
- **Verified (upstream):** checked in the upstream repository or release named.
- **Not verified:** stated by the design or by a third party's documentation, and not checked for this version.
- **Not applicable** or **Not available:** said plainly, rather than implied.

To report a vulnerability, see the [security policy](../../.github/SECURITY.md).

**Profile for:** the next VS Code extension version, not yet published, and the hypha tools as they are on `development`, of which a published version bundles a release; section 11 covers the launcher the Claude plugin and the other clients start. **Verified (code)** marks in this draft refer to `development`; nothing here is **Verified (package)** until the release. Last reviewed 2027-01-01.

**Tested environments:** the repository's CI installs each built VSIX into VS Code and starts its bundled server, on Windows and Linux runners. Remote SSH, WSL and dev containers are not tested. The behaviour this profile states for those setups comes from the code, not from a test.

## 1. Identity and exact release

| Item | Value |
|---|---|
| MCP server name | `hypha` |
| VS Code extension | `mycelium-cmbse.mycelium-hypha`, publisher `mycelium-cmbse` |
| MCP server definition provider ID | `mycelium-hypha.server` |
| Owner | Starion Group S.A., through the repository [mycelium-cmbse/mycelium-hypha](https://github.com/mycelium-cmbse/mycelium-hypha) |
| Support | GitHub issues on that repository; vulnerabilities through the [security policy](../../.github/SECURITY.md). Best effort, no stated response time. |
| Status | Not published. |
| Intended scope | One user's machine, or the remote host of one user's VS Code session. Not a shared or network service. |
| Extension version | to be set at release |
| Extension source | `development`; the commit is named at release |
| Bundled CLI | the executable of a published `hypha` tools release; the version and tag are named at release |
| Platforms | `win32-x64`, `win32-arm64`, `linux-x64`, `linux-arm64` |

The publish workflow tags the commit a version was published from `code-v<version>`; at release this table names the version, that commit and its tag, and which tools version every package's `out/cli/target.json` names.

### Package hashes

Added at release: the SHA-256 of each VSIX and of its bundled executable, per platform, taken from every registry the version is published to, after it is published. The next version is meant to be published by the repository's workflow to both the Visual Studio Marketplace and Open VSX, so that both registries hold the same build; the release records whether they do.

The bundled executable is a single file that holds hypha's code and the .NET runtime, so its hash covers those. The templates it writes the metamodel pages with are separate files, in `out/cli/Templates/`; the hash of the VSIX covers them, the hash of the executable does not. The executable is the one in the tools release's archive for that platform. The launcher of section 11 downloads the same archive, so both have the same hash, except on Windows on Arm: the launcher runs the x64 `hypha` there and the extension the arm64 one, which are two files with two hashes.

## 2. Launch and deployment definition

**Verified (code)**, `extensions/vscode/src/extension.ts` on `development`:

| Item | Next version |
|---|---|
| Command | `<extension folder>/out/cli/hypha` (`hypha.exe` on Windows) |
| Arguments | `serve` |
| Environment | none of its own: it inherits the extension host's environment |
| Working directory | none of its own: the editor chooses it, and `hypha serve` does not read it |
| Provider ID / server name | `mycelium-hypha.server` / `hypha` |

**Which host runs it:** the extension runs on the workspace extension host. Locally, that is the user's machine. Under Remote SSH, WSL or a dev container, it is the remote host, the WSL distribution or the container: the server runs there and keeps its data there, and nothing of it runs on the local workstation. The extension does not run in VS Code for the Web.

**Resolved paths.** `<extension folder>` is where VS Code installs extensions on the host that runs them, so the command changes with the user, the version, the platform and the host. With VS Code's default extension folders, the command and the data folder (section 5) resolve to the following, `<version>` being the extension version:

| Setup | Package | Command | Data folder (`HYPHA_HOME` unset) |
|---|---|---|---|
| Windows, local | `win32-x64` | `%USERPROFILE%\.vscode\extensions\mycelium-cmbse.mycelium-hypha-<version>-win32-x64\out\cli\hypha.exe` | `%LOCALAPPDATA%\hypha` |
| Windows on Arm, local | `win32-arm64` | as for Windows, with `win32-arm64` in the folder name | as for Windows |
| Linux, local | `linux-x64` | `~/.vscode/extensions/mycelium-cmbse.mycelium-hypha-<version>-linux-x64/out/cli/hypha` | `~/.local/share/hypha` |
| Remote SSH to a Linux x64 host | `linux-x64`, on the remote host | `~/.vscode-server/extensions/mycelium-cmbse.mycelium-hypha-<version>-linux-x64/out/cli/hypha`, on the remote host | `~/.local/share/hypha` on the remote host |
| WSL | `linux-x64` (or `linux-arm64`), in the distribution | `~/.vscode-server/extensions/mycelium-cmbse.mycelium-hypha-<version>-linux-x64/out/cli/hypha`, in the distribution | `~/.local/share/hypha` in the distribution |
| Linux arm64, local or remote | `linux-arm64` | as for Linux x64, with `linux-arm64` in the folder name | as for Linux x64 |

The extension folders are **Not verified**: they are VS Code's defaults, and change with VS Code Insiders (`.vscode-insiders`, `.vscode-server-insiders`), with `--extensions-dir`, or with `$XDG_DATA_HOME` for the data folder. The data folders are **Verified (code)**.

## 3. Transport and listening services

- **Transport:** stdio. The extension registers a `McpStdioServerDefinition`, and `hypha serve` hosts the server with the MCP SDK's stdio transport only. **Verified (code).**
- **Listeners:** none. The code registers no HTTP transport and opens no socket to listen on; the only child process, `uv` (section 9), is run to completion and does not listen either, as far as hypha uses it. **Verified (code)** for hypha; **Not verified** for `uv`'s internals.

## 4. Capabilities and side effects

**Tools** (18). The columns *Read-only*, *Destructive* and *Open world* are the MCP annotations the server declares for each tool (`readOnlyHint`, `destructiveHint`, `openWorldHint`); a client may use them to decide what to confirm. **Verified (code).**

| Tool | Read-only | Destructive | Open world | Reads | Changes state | Network |
|---|---|---|---|---|---|---|
| `hypha_release_status` | yes | no | no | installed knowledge | no (but see the start, below) | no |
| `hypha_check_releases` | yes | no | yes | | no | GitHub API (section 6) |
| `hypha_install_release` | no | no | yes | | writes a release into `HYPHA_HOME`; runs `uv` for the specification text | GitHub, and OMG for an API version |
| `hypha_use_release` | no | no | no | | changes the default release in the manifest | no |
| `hypha_remove_release` | no | yes | no | | **deletes** an installed release's files | no |
| `hypha_metaclass`, `hypha_feature`, `hypha_typed_by`, `hypha_package`, `hypha_syntax`, `hypha_spec`, `hypha_search`, `hypha_search_spec`, `hypha_search_examples`, `hypha_resolve`, `hypha_lookup`, `hypha_diff`, `hypha_api` | yes | no | no | installed knowledge | no (but see the start, below) | no |

- **The server writes on start, once:** when `hypha serve` starts on a `HYPHA_HOME` that has no release installed and no earlier copy recorded, it looks for releases that earlier client versions installed in their own folders (section 5). If it finds some, it copies them in, beside answering the client, under the release lock, and records that in the marker file `.migrated-from-clients`, so it never copies again. If it finds none, it writes nothing. This happens whatever the client asks first, so `HYPHA_HOME` can change even when only read-only tools are used. **Verified (code)**: `Program.cs` starts `IKnowledgeMigration.MigrateOnceAsync` for every verb, `serve` included.
- **Prompts** (6): `overview`, `explain_metaclass`, `cite_specification`, `validate_notation`, `api_lookup`, `compare_releases`. They return text that names tools to call; they do nothing themselves.
- **Resources:** one template, `hypha://{tag}/{kind}/{name}`, which returns a generated Markdown page.
- **Skills** (6): `api-lookup`, `metamodel-lookup`, `model-library-lookup`, `spec-citation`, `sysml-validation`, `version-management`. Each is one Markdown file built into the executable, offered to a client that reads skills from a server (the MCP Skills extension) and listed as a resource. They tell the model which tools to call, and hold no scripts.
- **Without the skills:** `HYPHA_SKILLS` set to `off` leaves them out. The launcher sets it for a package that carries the skills itself.
- **Safeguards:** the three tools that change state run one at a time under a release lock (the file `.release-operation.lock` in `HYPHA_HOME`, with `.release-operation.lock.guard`, which the running process holds open) shared by every hypha process that uses the same `HYPHA_HOME`. The server asks for no confirmation of its own; confirmation is what the MCP client does with the tool annotations (Copilot asks before running a tool unless the user allowed it). **Not verified:** how a given client uses the annotations.

## 5. Filesystem access and data lifecycle

**Verified (code)** unless marked.

- **`HYPHA_HOME`:** every file hypha writes is under one folder: the `HYPHA_HOME` environment variable when set (it must be an absolute path), otherwise `hypha` in the per-user data folder: `%LOCALAPPDATA%\hypha` on Windows, `$XDG_DATA_HOME/hypha` or `~/.local/share/hypha` on Linux, `~/Library/Application Support/hypha` on macOS.
- **What it holds:** `sources/<tag>/` (downloaded inputs: model files, textual sources, specification PDFs), `knowledge/<tag>/` (the generated knowledge, Markdown and JSON), the manifests that say what is installed, the marker and lock files of section 4, and `toolchain/` (`uv`, the Python it installs, its package cache, and the specification extractor hypha unpacks there).
- **Search indexes:** the text searches (`hypha_search_spec`, `hypha_search_examples`) build their index from the installed knowledge and keep it in the server's memory; they write no file.
- **Read elsewhere:** once, when the server starts on an empty `HYPHA_HOME` (section 4), it copies in releases that earlier versions of the clients installed in their own folders: the extension's global storage (`<VS Code config folder>/User/globalStorage/mycelium-cmbse.mycelium-hypha/`) and the Claude plugin's folder under `~/.claude`. It only reads there.
- **Workspace:** no tool takes a file path, and the server reads no workspace file. This is how the application behaves, **not an enforced restriction**: the process runs as the user and has the user's file permissions.
- **Logs:** written to standard error, which the MCP client shows or keeps; hypha keeps no log file.
- **Retention and removal:** a release stays until `hypha_remove_release` (or `hypha remove`) deletes it. **Uninstalling the extension does not delete `HYPHA_HOME`**; delete the folder by hand to remove everything. **Not verified:** what VS Code itself deletes on uninstall beyond the extension folder.

## 6. External network access

All requests are HTTPS `GET`s, made by `hypha_install_release` and `hypha_check_releases` only. Every other tool works from the installed knowledge and needs no network. **Verified (code)** for the hosts hypha requests; redirects are followed as GitHub serves them.

| Destination | Purpose | When |
|---|---|---|
| `api.github.com` | list release tags, resolve commits, list a release's files, read the `uv` release | check, install |
| `raw.githubusercontent.com` | download the files of `Systems-Modeling/SysML-v2-Release`, `Systems-Modeling/SysML-v2-Pilot-Implementation` and `Systems-Modeling/SysML-v2-API-Services` at a tag, including the specification PDFs | install |
| `github.com` and GitHub's download hosts | the `uv` release archive and its `.sha256`, from `astral-sh/uv` | the first install that extracts specification text |
| `www.omg.org` | the Systems Modeling API PIM model (`/spec/SystemsModelingAPI/20250201/Systems-Modeling-API.xmi`) | installing an API version only |
| Python downloads and the Python package index | fetched by `uv`, not by hypha: a managed Python and the extractor's packages | the first specification extraction |

- **Specification PDFs:** in `SysML-v2-Release` at tag `2026-05`, the PDFs are ordinary files, not Git LFS objects, so `raw.githubusercontent.com` serves them itself. **Verified (upstream).** An older or newer tag may differ.
- **Required or optional:** the network is needed to install or check releases, never to answer from an installed one. An offline install fails, or leaves out the specification text, and says so.
- **`uv`'s own traffic:** which hosts `uv` uses for Python and packages is `uv`'s behaviour, by default GitHub (for Python builds) and the Python Package Index. **Not verified** for this version.
- **Proxies:** hypha uses .NET's default HTTP handler, which follows the system proxy settings and the `HTTPS_PROXY` / `NO_PROXY` variables. **Not verified** against a proxy.

## 7. Authentication and credentials

**Verified (code).**

- **Required:** no. Anonymous GitHub API access works, within GitHub's limit of 60 requests an hour.
- **Supported:** `GITHUB_TOKEN`, or `GH_TOKEN` when `GITHUB_TOKEN` is unset or empty, read from the environment the server inherits. The extension sets neither.
- **Where it is sent:** as a `Bearer` authorization header on hypha's GitHub requests (`api.github.com`, `raw.githubusercontent.com`, and the `uv` download from `github.com`). It is not sent to `www.omg.org`, which hypha downloads from with a separate client that carries no credential. **Not verified:** whether the header is dropped on a redirect to another GitHub host (.NET's handler normally drops it).
- **Storage and logging:** hypha stores no credential, writes the token to no file and does not use VS Code's secret storage; no log statement in its code includes it.

## 8. Data leaving the execution host

- **Telemetry:** none. Neither the extension nor the server collects or sends usage data, diagnostics or crash reports. **Verified (code).**
- **Server traffic:** only the requests in section 6. Their URLs name upstream repositories, tags and files; none of them carries a prompt, workspace content, a user's model or generated knowledge. **Verified (code).**
- **Tool answers:** every tool answer goes back to the MCP client over stdio, and from there to the language model the client uses. That transfer is the client's, under the client's own terms, and it carries what the tool returned: knowledge generated from the public OMG sources, including specification text.
- **Workstation and remote host:** under Remote SSH or WSL, the server's network traffic leaves the remote host, not the workstation.

## 9. Child processes and managed toolchain

**Verified (code)** unless marked.

- **`uv` 0.12.10**, pinned in the code. Downloaded from the `astral-sh/uv` GitHub release for the platform, checked against the SHA-256 in the release's `.sha256` asset, and cached under `HYPHA_HOME/toolchain/uv/0.12.10/`. That check proves the archive is intact; since the checksum comes from the same release, it does not prove who made it.
- **Command line:** `uv run --project <HYPHA_HOME>/toolchain/spec-extract python -m spec_extract --repo-root <folder> --tag <tag> --out-root <folder>`, with `UV_CACHE_DIR` and `UV_PYTHON_INSTALL_DIR` pointing into `HYPHA_HOME/toolchain/`. It runs once per installed release, to turn the specification PDFs into text, and exits.
- **Python and packages:** `uv` installs a Python that satisfies the extractor's `requires-python` (3.12 or later) and the packages its `uv.lock` pins, with their hashes. **Not verified:** that `uv` refuses a package whose hash does not match, in this mode.
- **The extractor** is embedded in hypha and unpacked into `HYPHA_HOME/toolchain/spec-extract/`.
- No other process is started by the server.

## 10. Supply chain, maintenance and licensing

- **Distribution:** the Visual Studio Marketplace and Open VSX, both published by the repository's *Publish VS Code extension* workflow through each registry's Trusted Publishing, with no stored token. **Verified (code)** for the workflow; whether the release was published that way to both is recorded in section 1 at release.
- **Updates:** through the editor's extension updates. hypha does not update itself.
- **Signing:** **Not available.** Neither the packages nor the executable are signed by the publisher (no Authenticode or other code signature). The Marketplace's own signing of packages is the Marketplace's, and **Not verified** here.
- **Build provenance:** each VSIX, each tools release archive and the `.nupkg` attached to the tools release, each launcher binary in `bin/` and the Claude Desktop bundle get a SLSA build provenance attestation from the workflow that builds them, signed through Sigstore. It names the repository, workflow, commit and run that built the file. Check one with `gh attestation verify <file> --repo mycelium-cmbse/mycelium-hypha`. The VSIX's attestation covers everything in it, the bundled CLI included; the publish workflow takes the CLI from the tools release's archive, after verifying that archive's own attestation. The `.nupkg` on nuget.org also carries nuget.org's repository signature, so it is not the attested file: check the one attached to the release. **Verified (code)** for the workflows; whether this version's files verify is recorded in section 1 at release.
- **SBOM:** the VSIX carries the SPDX 2.2 SBOM of the bundled CLI, from the tools release's archive, under `out/cli/_manifest/spdx_2.2/`. It has none of its own; the extension ships no npm package. The tools release archives and the `Hypha.Tools` .NET tool package carry an SPDX 2.2 SBOM under `_manifest/spdx_2.2/`, and the tools release attaches `hypha-tools-<version>.cdx.json`, a CycloneDX SBOM of `Hypha.Tools`' NuGet dependencies, attested for each archive and the `.nupkg`. The plugin release attaches `hypha-launch-<version>.cdx.json`, the launchers' CycloneDX SBOM, attested for the Claude Desktop bundle; the launchers reference no NuGet package, so it lists no component. Check an attestation with `gh attestation verify <file> --repo mycelium-cmbse/mycelium-hypha --predicate-type https://cyclonedx.org/bom`. The bundled CLI is the tools release's executable, so both SBOMs of the tools describe it. **Verified (code)** for the workflows.
- **Dependency and vulnerability scanning:** dependencies are kept current by Dependabot. No scan results are published. The .NET runtime each package carries is named in section 1 at release; check it against the runtime's own security advisories.
- **Vulnerability reporting:** the [security policy](../../.github/SECURITY.md), through GitHub's private vulnerability reporting.
- **Licenses:** hypha is Apache-2.0. Each package carries `LICENSE.txt` and a `NOTICE` with the third-party notices. The OMG content hypha downloads stays under OMG's own terms and is never redistributed by hypha.

## 11. Other clients: the launcher

The Claude plugin, the Agent Plugins manifest (Copilot, Cursor, Codex), the Gemini CLI extension, the Claude Desktop bundle and the clients in `docs/other-clients.md` start the **same** `hypha serve`, with the same tools, files, network destinations and child processes as sections 3 to 9. What differs is how `hypha` reaches the machine: the VS Code extension bundles it, while these clients start a small **launcher** that downloads it. This section describes the launcher on `development`, whose `bin/hypha-launch.json` names tools **3.0.0**; a tools release changes that version, and the plugin version that ships it is named here at release. **Verified (code)** on `development` unless marked.

| | VS Code extension, next version | Launcher (the plugin and the other clients) |
|---|---|---|
| Command | `<extension folder>/out/cli/hypha serve` | `${CLAUDE_PLUGIN_ROOT}/bin/hypha-launch` (Claude Code), `./bin/hypha-launch` (Agent Plugins `mcp.json`), or the path the client's configuration names; no arguments |
| `hypha` executable | in the VSIX | downloaded once from the GitHub release `tools-v<version>`, then cached |
| Which `hypha` | the one in the package | the version `bin/hypha-launch.json` names (`3.0.0`), or the executable `HYPHA_BIN` names when that is set |
| Integrity check | the registry's package | the archive's SHA-256 against the one `bin/hypha-launch.json` pins for the platform, in the package's reviewed and tagged commit (`manifest.source.json` is the source, `hyphaSha256`). A mismatch, or no pinned hash, is refused |
| Extra network access | none | on first start only: `api.github.com` (`repos/mycelium-cmbse/mycelium-hypha/releases/tags/tools-v<version>`) and the release asset from `github.com` and GitHub's download hosts |
| Credentials | as section 7 | as section 7: the launcher also reads `GITHUB_TOKEN`, then `GH_TOKEN`, for its GitHub requests |
| Files | as section 5 | as section 5, plus the cached `hypha` under `HYPHA_HOME/bin/<version>/<rid>/` |
| Working directory | the editor's choice; `hypha serve` does not read it | the client's choice; `hypha serve` does not read it |

- **The launcher** is a NativeAOT executable committed in the plugin's `bin/`, built by the *Launcher binaries* workflow. It starts `hypha serve` as a child process and passes every message through unchanged, both ways, so the client talks to the same server.
- **The launcher answers on its own while it downloads.** A client gives a server little time to answer `initialize`, and the first download can take longer. So on first start the launcher answers `initialize` itself, downloads `hypha` meanwhile, then starts `hypha serve`, replays the `initialize` to it, and tells the client that the tools, resources and prompts changed. Until then, and for good when the download fails, the client sees a server that offers one read-only tool, `hypha_status`, which only says why there is no `hypha` yet. **Verified (code)**: `BootstrapServer` and `FallbackServer`.
- **Pinned hashes:** the package pins the SHA-256 of each archive of its `hypha` version, so the trust anchor is the package's commit. A cached copy counts only when the hash recorded beside it is the pinned one; a package that pins none for the platform starts no `hypha`. **Verified (code)**: `LaunchManifest`, `Launch.Locate` and `CliProvisioner`.
- **No self-update:** the launcher downloads only the version `bin/hypha-launch.json` names. A newer `hypha` arrives with a newer plugin version.
- **Offline:** once `hypha` is cached, the launcher starts it without the network.

**The container image.** `ghcr.io/mycelium-cmbse/mycelium-hypha:<tools version>` runs the same `hypha serve` without the launcher (`docs/container.md`). **Verified (code)**, `packaging/container/Containerfile` and the *Container image* workflow on `development`:

- **Contents:** Microsoft's .NET `runtime` image for Alpine, pinned by digest, with Alpine's package updates at build time, and `hypha`'s own assemblies, built from the tools' tag. It has a shell and a package manager, as the base image has.
- **Rights:** it runs as the base image's user without root rights (uid 1654). `HYPHA_HOME` is `/data`, a volume; the workflow tests it with a read-only root file system, no capabilities and `no-new-privileges`.
- **Network:** as section 6, from inside the container; it listens on nothing.
- **Provenance:** the image has a SLSA build provenance attestation: `gh attestation verify oci://ghcr.io/mycelium-cmbse/mycelium-hypha:<version> --repo mycelium-cmbse/mycelium-hypha`. It has no SBOM of its own; the CycloneDX SBOM of the tools release lists the same NuGet packages.
- **Updates:** a weekly workflow (*Container base images*) proposes newer .NET and Alpine base images, the day after Microsoft's security releases, and tests the image built from them; a maintainer merges the proposal and makes a new tools release. A published version is never changed and there is no `latest` tag: the workflow refuses a version that has an image. The registry itself does not enforce this; the digest and its attestation do.

**The launcher starts that image when the user asks for it**, for a machine whose security policy blocks `hypha.exe`. **Verified (code)**: `ContainerEngine` and `Launch.LocateImage`.

- **Off by default.** It is turned on by the setting **Run mycelium-hypha in a container** of the Claude plugin and the Claude Desktop bundle, or by the environment variable `HYPHA_CONTAINER` (`on`, `podman` or `docker`). The launcher never turns to a container itself, also not when `hypha.exe` is blocked: it then only says that this exists. To prevent its use, do not allow Podman or Docker on the machine.
- **Which image:** the one `bin/hypha-launch.json` names by its digest, in the package's reviewed and tagged commit. A name without a digest is refused. `development` names none yet, so the setting only gives a message.
- **Child processes:** the `podman` or `docker` found on the `PATH` by its full path, never one in the working directory: `image inspect`, `pull` when the image is not there, and `run -i --rm --read-only --tmpfs /tmp:exec --cap-drop=all --security-opt=no-new-privileges -v mycelium-hypha:/data`. It mounts no folder of the machine.
- **Extra network access:** `ghcr.io` and GitHub's download hosts behind it, by the container engine, once per image. The launcher itself then requests nothing, and no archive is downloaded.
- **Credentials:** `GITHUB_TOKEN`, `GH_TOKEN`, `HTTPS_PROXY`, `HTTP_PROXY`, `NO_PROXY` and `HYPHA_SKILLS` are passed on into the container when they are set, by name, so their values are not on the command line.
- **Files:** the releases are in the volume `mycelium-hypha`, not in `HYPHA_HOME`; the launcher writes nothing.

**Hashes, added at release:** the SHA-256 of each launcher binary in `bin/` at the plugin's release tag, and of each tools archive the launcher downloads, as that tools release's notes record them, checked by downloading each archive. Each archive carries an SPDX 2.2 SBOM under `_manifest/spdx_2.2/`.

The launcher's check does not have the limit of section 9: the hash is pinned in the package, not in the release, so an archive replaced in the release after the package was tagged is refused, and a change to a pinned hash shows in the package's git history. It does not protect against write access to the repository for a new install, nor against a build that was compromised: the pinned hash is then that of the bad file. Who built the archive is what its build provenance (section 10) records, but the launcher does not check that; `gh attestation verify` does, by hand, for the archive and for each launcher binary. The hashes are pinned from GitHub's own digests of the release's archives, after checking each archive's build provenance (`RELEASING.md`). A `hypha` named by `HYPHA_BIN` is not checked.

## Approval integration

- **Stable identifiers:** the extension ID `mycelium-cmbse.mycelium-hypha`, the provider ID `mycelium-hypha.server` and the server name `hypha` stay the same across versions and platforms. The executable's path does not: it contains the version and the platform (section 2).
- **How an allowlist matches:** whether VS Code or GitHub Copilot match an MCP policy on the extension ID, the provider ID, the server name or the executable path is decided by them. **Not verified** for this extension: check the current VS Code and Copilot policy documentation, and test the rule.
- **No tested guidance:** no enterprise deployment of hypha has been tested yet. Reports of what an approval needed are welcome as issues.

## How this profile is kept

This draft changes with `development`. A change to the tools, prompts or resources, the launch definition, the network destinations, what is written or deleted, the child processes or the toolchain pins, or how packages are built and published, updates this file in the same pull request. `SecurityProfileTests` fails when this file and the code disagree on:

- the tools, and each tool's *Read-only*, *Destructive* and *Open world* annotations (section 4);
- the prompts and the resource template (section 4);
- the hosts hypha requests and the upstream repositories it reads (section 6);
- the environment variables it reads: `HYPHA_HOME` (section 5), `GITHUB_TOKEN` and `GH_TOKEN` (section 7), and those it sets for `uv` (section 9);
- the `uv` version it pins (section 9).

The rest of this file is kept by review. When a version is published, `RELEASING.md` copies this file to `vscode-<version>.md`, fills in what is marked "at release", and adds the version to the [index](README.md).
