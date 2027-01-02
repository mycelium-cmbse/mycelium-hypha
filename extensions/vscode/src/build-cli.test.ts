// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import { existsSync } from "node:fs";
import { copyFile, mkdir, mkdtemp, readFile, realpath, rm, writeFile } from "node:fs/promises";
import os from "node:os";
import path from "node:path";
import test from "node:test";

// The stand-ins for gh and dotnet are shell scripts, which Windows does not start by their bare name.
const options = { skip: process.platform === "win32" ? "needs a shell script as gh" : false };
const target = `${process.platform}-${process.arch}`;
const rid = target.replace("darwin", "osx");

interface Release {
  /** The release has no archive for the target. */
  missing?: boolean;
  /** The archive's provenance does not verify. */
  unverified?: boolean;
  /** The version the released executable reports. */
  reports?: string;
}

/**
 * Packages a released hypha 3.0.0 with a copy of the build script, which writes beside itself, and a
 * gh that serves the release described.
 */
async function build(release: Release) {
  const root = await realpath(await mkdtemp(path.join(os.tmpdir(), "hypha-build-cli-")));
  try {
    const programs = path.join(root, "programs");
    const log = path.join(root, "calls.log");
    const archive = path.join(root, "release.zip");
    await mkdir(path.join(root, "scripts"));
    await mkdir(programs);
    await copyFile(path.join(__dirname, "../scripts/build-cli.mjs"), path.join(root, "scripts/build-cli.mjs"));
    await writeFile(path.join(root, "hypha"), `#!/bin/sh\necho "${release.reports ?? "3.0.0"}+0123abc"\n`, { mode: 0o755 });
    const zipped = spawnSync("zip", ["-q", archive, "hypha"], { cwd: root, encoding: "utf8" });
    assert.equal(zipped.status, 0, zipped.error?.message ?? zipped.stderr);

    await writeFile(path.join(programs, "gh"), [
      "#!/bin/sh",
      `echo "gh $*" >> "${log}"`,
      'case "$1" in',
      `  attestation) exit ${release.unverified ? 1 : 0} ;;`,
      "esac",
      release.missing ? "exit 1" : "",
      'while [ "$#" -gt 1 ]; do',
      '  case "$1" in',
      '    --pattern) name="$2" ;;',
      '    --dir) directory="$2" ;;',
      "  esac",
      "  shift",
      "done",
      `cp "${archive}" "$directory/$name"`,
      ""
    ].join("\n"), { mode: 0o755 });
    await writeFile(path.join(programs, "dotnet"), `#!/bin/sh\necho "dotnet $*" >> "${log}"\n`, { mode: 0o755 });

    const result = spawnSync(process.execPath, [path.join(root, "scripts/build-cli.mjs"), target], {
      encoding: "utf8",
      env: {
        ...process.env,
        PATH: `${programs}${path.delimiter}${process.env.PATH}`,
        DOTNET: path.join(programs, "dotnet"),
        HYPHA_CLI_VERSION: "3.0.0"
      }
    });
    const cli = path.join(root, "out/cli");
    return {
      status: result.status,
      output: result.stdout + result.stderr,
      calls: await readFile(log, "utf8"),
      executable: existsSync(path.join(cli, "hypha")),
      described: existsSync(path.join(cli, "target.json"))
    };
  } finally {
    await rm(root, { recursive: true, force: true });
  }
}

test("a released hypha is downloaded, verified and unpacked, and nothing is built", options, async () => {
  const { status, output, calls, executable, described } = await build({});
  assert.equal(status, 0, output);
  assert.ok(executable && described);
  assert.match(calls, new RegExp(`^gh release download tools-v3\\.0\\.0 .*--pattern hypha-3\\.0\\.0-${rid}\\.zip`));
  assert.doesNotMatch(calls, /^dotnet/m);
});

test("the provenance has to come from the Release workflow of this repository", options, async () => {
  const { calls } = await build({});
  const verify = calls.split("\n").find(call => call.startsWith("gh attestation verify")) ?? "";
  assert.match(verify, /--repo mycelium-cmbse\/mycelium-hypha( |$)/);
  assert.match(verify, /--signer-workflow mycelium-cmbse\/mycelium-hypha\/\.github\/workflows\/release\.yml( |$)/);
});

test("a release without an archive for the target stops the packaging", options, async () => {
  const { status, output, calls, executable, described } = await build({ missing: true });
  assert.notEqual(status, 0);
  assert.match(output, new RegExp(`tools-v3\\.0\\.0 has no hypha-3\\.0\\.0-${rid}\\.zip`));
  assert.ok(!executable && !described);
  assert.doesNotMatch(calls, /^dotnet/m, "no hypha is built in its place");
});

test("an archive whose provenance does not verify is not unpacked", options, async () => {
  const { status, output, calls, executable, described } = await build({ unverified: true });
  assert.notEqual(status, 0);
  assert.match(output, /build provenance of .* could not be verified/);
  assert.ok(!executable && !described);
  assert.doesNotMatch(calls, /^dotnet/m, "no hypha is built in its place");
});

test("an executable that reports another version is refused", options, async () => {
  const { status, output, described } = await build({ reports: "9.9.9" });
  assert.notEqual(status, 0);
  assert.match(output, /does not report version 3\.0\.0/);
  assert.ok(!described);
});
