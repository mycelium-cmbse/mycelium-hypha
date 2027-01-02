# Changelog

All notable changes to the Hypha VS Code extension are documented in this file. The hypha CLI it
bundles has its own changelog, in the
[mycelium-hypha repository](https://github.com/mycelium-cmbse/mycelium-hypha/blob/development/CHANGELOG.md).

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Versions with an
odd minor number are Marketplace pre-releases; an even minor number marks a release.

## [Unreleased]

### Added

- **Windows on Arm** (`refs #376`): the extension is published for `win32-arm64` too.

### Changed

- **The extension bundles the `hypha` of a tools release itself** (`fixes #376`), and no longer one built again from the same code. It is the same file the Claude plugin downloads, so an organisation that allows programs by their hash approves one file for both. Windows on Arm is the exception: the plugin runs the x64 `hypha` there and the extension the arm64 one. It comes with its SBOM and its third-party notices.

## [1.6.0] - 2026-12-26

It bundles `hypha` tools 3.0.0, for Windows x64 and for Linux x64 and arm64. Installed releases work as
they are and do not have to be generated again.

### Added

- **The example models can be searched by what they say**: the new tool `hypha_search_examples` finds the
  models a release ships by the words, operators and comments in them, so that Copilot can write a model
  after one that shows the same thing.

### Changed

- **The specification text is searched by key words, best clauses first**: `hypha_search_spec` looked for
  one exact phrase. It now ranks the clauses by the words given, and double quotes make an exact phrase.
  Its answer has a new form, with the number of clauses found and the words no clause holds.

## [1.4.0] - 2026-12-21

It bundles `hypha` tools 2.2.0, for Windows x64 and for Linux x64 and arm64. SysML v2 Part 2, the SysML v1
to v2 Transformation, can be quoted and searched, and the model-library index holds declarations it
missed, once a release is generated again.

### Added

- **Build provenance** (`refs #288`): each VSIX has an attestation that names the repository, workflow and
  commit that built it, which `gh attestation verify` checks. The README says how.

### Changed

- The extension is no longer marked as a preview, so its listing on the Visual Studio
  Marketplace and Open VSX no longer shows the Preview badge.

## [1.2.0] - 2026-11-27

It bundles `hypha` tools 2.1.0, for Windows x64 and for Linux x64 and arm64. Its specification text
now holds the annexes, such as the Systems Modeling API's conformance test cases, once regenerated.

### Added

- **A Security and approval section** (`refs #285`) in the README, linking to the security and
  deployment profile administrators can approve the extension from, and to the security policy.

### Fixed

- **Copilot can migrate the hypha server without a warning** (`fixes #284`): the server definition
  no longer sets a working directory, which Copilot cannot carry over to a workspace `.mcp.json` and
  reported as "Partially supported". `hypha serve` never read its working directory, so the server
  answers exactly as before.

## [1.0.0] - 2026-11-15

The first release that is not a pre-release. It bundles `hypha` tools 2.0.0, for Windows x64 and for
Linux x64 and arm64.

### Changed

- **The extension gives Copilot the hypha MCP server.** It registers the bundled `hypha serve` as an
  MCP server, so Copilot has every hypha tool: the metamodel, the model library, the specification
  text, textual notation, the worked examples, the Systems Modeling API and release management. It is
  the same server the Hypha plugins for other AI clients use.
- **Releases live in the shared `HYPHA_HOME` folder**, not in the extension's own storage, so a
  release installed in one Hypha client answers in every other. Releases an earlier version installed
  are copied over once; one generated in an older format is left out and has to be installed again.
- **VS Code 1.101 or later is required**, the first with the API for registering an MCP server.

### Removed

- **The two Copilot tools of the extension's own**, `#hyphaReleaseStatus` and `#hyphaLookup`: the
  server's `hypha_release_status` and `hypha_lookup` answer the same, and more.
- **The five commands** (*Show Installed Releases*, *Check Available Releases*, *Install a SysML v2
  Release*, *Change Default Release*, *Remove a Release*): ask Copilot instead, which does each
  through the server's tools.
- **The bundled copy of the specification extractor and the UML primitives**: `hypha` carries both.

## [0.1.1] (pre-release)

Bundles hypha tools `1.5.1`.

### Added
- Published for **Windows x64**, validated end to end on Windows 11: installing a release, the
  first specification generation through `uv` (with an installed Python and with a managed one),
  cancelling during extraction (no `hypha`, `uv` or `python` process is left), the lock between two
  processes, and both Copilot tools.

### Changed
- The README's troubleshooting explains paths that go past Windows' 260-character limit for long
  user names or VS Code Insiders, and how to turn on long path support.

## [0.1.0] (first pre-release)

Bundles hypha tools `1.5.0`.

### Added
- **Copilot tools**: `#hyphaReleaseStatus` reports the installed SysML v2 / KerML releases and
  which of their artifacts are present; `#hyphaLookup` resolves a metamodel or model-library name
  and answers with a release-qualified source link, the candidates when a name is ambiguous, and
  one page at a time.
- **Commands**: *Show Installed Releases*, *Check Available Releases*, *Install a SysML v2
  Release*, *Change Default Release* and *Remove a Release*. Installing asks for consent first,
  reports progress and can be cancelled; a release becomes the default only once it has been
  generated.
- Releases, generated knowledge and the toolchain live in the extension's global storage, shared
  by every workspace on the same host, and a lock file keeps two VS Code windows from changing
  releases at the same time.
- Nothing has to be installed by hand: the VSIX bundles a self-contained `hypha` CLI, which
  downloads `uv` on first use for the Python that specification extraction needs. Specification
  PDFs and extracted text are never packaged; they are downloaded and generated locally.
- Published for Linux x64 and arm64, which also covers WSL and SSH remotes. Windows and macOS
  packages build but have not yet been validated end to end.
