# Developing Hypha for VS Code

For installation and everyday use, see [Hypha for VS Code](README.md).

The extension is a thin package around the hypha MCP server. It has no tools and no commands of its
own: at activation it registers one MCP server definition provider
(`vscode.lm.registerMcpServerDefinitionProvider`, declared as `mycelium-hypha.server` under
`contributes.mcpServerDefinitionProviders`), which hands the editor the bundled `hypha`, started as
`hypha serve`. Everything Copilot can ask, and installing, switching and removing releases, goes
through the server's tools, as in every other client (`tools/hypha-cli/README.md` lists them).

## Shared runtime and data

Each platform-specific VSIX includes a self-contained Hypha CLI: in a published one the executable of
a hypha tools release, in any other one built from this checkout. End users do not need .NET, Python, a source checkout, a separate Agent Plugin, or a CLI on `PATH`.
Supported targets are Windows x64/arm64, Linux x64/arm64 and macOS x64/arm64; web hosts are
unsupported.
The extension runs on the workspace extension host, including WSL/SSH, in trusted, non-virtual
workspaces.

The server is started without `--repository-root` and without an environment of its own, so it
reads `HYPHA_HOME`: the per-user `hypha` data folder every client shares, or the folder the
variable names. Nothing is kept in `ExtensionContext.globalStorageUri` any more; releases an earlier
version of the extension installed there are copied into `HYPHA_HOME` once by hypha itself
(`IKnowledgeMigration`), unless they are in an older generated format.

The definition sets no working directory, so the editor chooses one. `hypha serve` never reads it,
not even to look for a source checkout, and a definition with `cwd` is one Copilot cannot migrate
to a workspace `.mcp.json`. A maintainer's caveat: under **F5** the development host's
server runs the CLI built into this checkout (`out/cli/`), so unless `HYPHA_HOME` is set it answers
from the checkout's own `knowledge/`, the checkout above the running program.

The package holds the executable and the license notices, and **no specification PDFs, extracted
normative text or per-release knowledge**. It no longer carries the specification extractor or the
UML primitives either: hypha embeds both and unpacks them into `HYPHA_HOME` when it needs them.

The minimum VS Code is 1.101, the first with the MCP server definition provider API. Activation is
`onStartupFinished`, which `vsce` requires to be stated now that no command or tool implies one.

## Build and package

From this directory, with Node.js 22 (as CI uses) and the .NET 10 SDK:

```sh
npm ci
npm test
npm run build:cli                  # current host; required before F5 installation tests
npm run package -- linux-x64       # produces hypha-linux-x64.vsix
npm run package -- linux-x64 --pre-release   # the same, marked as a Marketplace pre-release
```

Other package targets are `linux-arm64`, `win32-x64`, `win32-arm64`, `darwin-x64` and `darwin-arm64`.
Set `DOTNET` to an absolute SDK executable if `dotnet` is not on `PATH`.
The package command builds the CLI from this checkout, marked as a development build (`0.0.0-dev`), and the extension. Set `HYPHA_CLI_VERSION` to a published hypha tools release (for example `3.0.0`) to bundle that release's executable instead, as the publish workflow does. That needs the GitHub CLI, signed in, and on Linux `unzip`, but not the .NET SDK.

The repository CI runs `npm test`, packages the extension and smoke-tests the installed VSIX on
every target, each on a runner of its own platform: Linux x64, Windows x64, Windows on Arm
(`windows-11-arm`), and macOS on Apple silicon (`macos-latest`) and on Intel (`macos-15-intel`).
Every target but Linux is tested against VS Code stable and against 1.101.0, the oldest supported
release; on Windows those are also the two archive layouts `scripts/test-host.mjs` has to find VS
Code's `cli.js` in. Linux arm64 is packaged by the publish workflow only.
These test the CLI of the checkout, which is many files; the single file a tools release has is tested by the *Release* workflow. CI also packages Linux x64 with the release the plugin names, as the publish workflow would, checks that the executable is the released one, runs the smoke test on that package too, and starts the single file for Windows on Arm.
Development-only packaging dependencies currently have six moderate npm audit advisories, all in
the dependency tree of `@vscode/vsce` (also through `ovsx`); `npm audit --omit=dev` is clean and no Node dependencies ship
in the VSIX.

## Publish to the Marketplace and Open VSX

The extension is published under the `mycelium-cmbse` publisher by the **Publish VS Code
extension** workflow (`.github/workflows/publish-vscode.yml`), started by hand from the Actions tab.
It uses Marketplace **Trusted Publishing**: GitHub Actions proves its identity through OIDC
(`vsce publish --oidc`, vsce 4.1.0 or later), so no Marketplace token is stored anywhere.

- The publisher's Trusted Publishing policy names the repository owner `mycelium-cmbse`, the
  repository `mycelium-hypha`, the workflow `publish-vscode.yml` and the environment
  `vscode-marketplace`. Renaming the workflow file or the environment breaks publishing until the
  policy is updated.
- The `vscode-marketplace` GitHub environment is where approval is enforced: give it required
  reviewers, so a run waits for a maintainer before anything is published.
- The run takes the published hypha tools release to bundle (`cli-version`), the targets (default `win32-x64 win32-arm64 linux-x64 linux-arm64`), whether to publish a pre-release (default yes), and where to: the Marketplace (default yes), Open VSX (default no), or both, from the same VSIXs. Publish a new version for every supported target: users of a target left out stay on the previous version.
- It bundles the executable of that release, not one built from the commit: it downloads `hypha-<cli-version>-<platform>.zip` from the `tools-v<cli-version>` release, verifies its build provenance and unpacks it into `out/cli/`. It stops when the release, an archive or its provenance is missing. So the extension has the same executable as the plugin's launcher downloads (except on Windows on Arm, where the launcher runs the x64 one), and a change in `tools/` after that release does not reach it. Package a Linux or macOS target with a release on Linux or macOS: unpacking on Windows loses the execute permission, so the packaging refuses it there. Tools 3.0.0 and earlier have no archive for Windows on Arm, so that target needs a later release.
- **Open VSX** (open-vsx.org) is where VSCodium, Cursor and other VS Code-compatible editors install
  from. The run publishes there with `ovsx publish --trusted-publishing`, Open VSX's Trusted
  Publishing, so no Open VSX token is stored either. The namespace `mycelium-cmbse` is verified,
  and its trusted publisher (under **Settings → Trusted Publishers** on open-vsx.org) names the
  repository owner `mycelium-cmbse`, the repository `mycelium-hypha`, the workflow filename
  `publish-vscode.yml` and the environment `vscode-marketplace`, the same names the Marketplace
  policy has. Open VSX registers a trusted publisher only for an extension it already has, so the
  first version, 1.0.0, was published by hand with a one-time access token (`ovsx publish`
  reading `OVSX_PAT`), from VSIXs built at the commit that published it to the Marketplace.
  A version Open VSX already has is refused, as on the Marketplace: to add Open VSX to a version
  already on the Marketplace, run with only Open VSX chosen, on the version's tag.
- Once a registry has taken the version, the run tags its commit `code-v<version>`, for a pre-release
  too. The tag cannot be moved or deleted. All packages of one version come from that commit: a run
  for a version that is tagged on another commit is refused before anything is published.
- To add a target or a registry to a published version, start the run on its tag: under **Run
  workflow**, choose `code-v<version>` instead of `development`, and give only that target or
  registry. The run finds the tag on its own commit and leaves it.
- If the version is published but its tag is missing, choose **Re-run failed jobs** on the run: only
  the job *Tag the published version* runs again. When that cannot help, tag the commit the run was
  started on by hand:

  ```sh
  git tag -a code-vX.Y.Z -m "VS Code extension X.Y.Z" <commit>
  git push origin refs/tags/code-vX.Y.Z
  ```
- The extension version comes from `package.json`. The Marketplace accepts only
  `major.minor.patch`, never the same version twice, and by convention an odd minor for
  pre-releases and an even minor for releases.

For development, open this folder and press **F5** after compiling and building the CLI.
For packaged validation, use **Extensions: Install from VSIX…** in the intended host. In a WSL window,
ensure Hypha is installed in WSL, not only on Windows. Do not run both the packaged extension and an
F5 copy in the same host when comparing results.

## Validate

The automated installed-package smoke test uses isolated user-data and extensions directories, a
scratch `HYPHA_HOME` and an unrelated workspace:

```sh
npm run test:host
```

It downloads desktop VS Code and needs that application's normal system libraries and a display
(`xvfb-run -a npm run test:host` on headless Linux). It checks that the installed package activates
and registers its provider, that the bundled CLI is there and no copy of the extractor is, and then
starts the bundled `hypha serve` itself, over stdio, to check that it offers hypha's tools and
answers `hypha_release_status`. The editor only starts a registered MCP server once a chat needs
it, which the test host cannot trigger, so the test drives the same executable, arguments and
transport directly. It never touches the personal VS Code profile or the per-user `HYPHA_HOME`.
The installer ignores the launching terminal's VS Code remote CLI hook so that, even from a WSL
VS Code terminal, the VSIX is installed into the isolated extensions directory.

For interactive validation, which is the part the automated test cannot cover:

1. Install the VSIX, open Copilot Chat in Agent mode and check under **Configure Tools** that the
   **hypha** server and its tools are listed. **MCP: List Servers** shows the server and its log.
2. Ask which releases are installed and which are offered. Nothing should be downloaded.
3. Ask Copilot to install a release, and decline the confirmation first: nothing should be fetched.
   Ask again and confirm. Progress is reported while it runs.
4. Try a metamodel question, a model-library lookup and a specification quotation, and check that
   each answer names its release and grounding.
5. Open an unrelated folder on the same host and confirm the same release answers. If another Hypha
   client is installed on the machine, confirm it sees the release too.
