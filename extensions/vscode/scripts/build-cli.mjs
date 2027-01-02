// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

import { spawnSync } from "node:child_process";
import { access, constants, mkdir, mkdtemp, rm, writeFile } from "node:fs/promises";
import os from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const targets = {
  "linux-x64": "linux-x64",
  "linux-arm64": "linux-arm64",
  "win32-x64": "win-x64",
  "win32-arm64": "win-arm64",
  "darwin-x64": "osx-x64",
  "darwin-arm64": "osx-arm64"
};
const target = process.argv[2] ?? `${process.platform}-${process.arch}`;
const rid = targets[target];
if (!rid) {
  throw new Error(`Unsupported extension target: ${target}`);
}
// A VSIX meant for publication sets HYPHA_CLI_VERSION to a hypha tools release, and bundles that
// release's own executable. Any other build compiles this checkout, and is marked as a development
// build rather than taking the project's placeholder version.
const release = process.env.HYPHA_CLI_VERSION;
const version = release || "0.0.0-dev";
if (!/^\d+\.\d+\.\d+(-[\dA-Za-z.-]+)?$/.test(version)) {
  throw new Error(`HYPHA_CLI_VERSION '${version}' is not SemVer.`);
}
if (release && process.platform === "win32" && !rid.startsWith("win-")) {
  // Windows has no execute permission, so the packaged program could not be started.
  throw new Error(`Package ${target} with a released hypha on Linux or macOS: unpacking on Windows loses the execute permission.`);
}
const destination = path.join(root, "out", "cli");
const executable = path.join(destination, rid.startsWith("win-") ? "hypha.exe" : "hypha");
await rm(destination, { recursive: true, force: true });
await mkdir(destination, { recursive: true });
if (release) {
  await unpackRelease();
} else {
  run("CLI publish failed", process.env.DOTNET ?? "dotnet", [
    "publish", path.resolve(root, "../../tools/hypha-cli/Hypha.Tools"),
    "-c", "Release", "-r", rid, "--self-contained", "true",
    "-o", destination, "-p:PublishTrimmed=false", `-p:Version=${version}`
  ]);
}
if (target === `${process.platform}-${process.arch}`) {
  const answer = spawnSync(executable, ["--version"], { encoding: "utf8" });
  if (answer.error || answer.status !== 0 || answer.stdout.trim().split("+")[0] !== version) {
    throw answer.error ?? new Error(`The bundled CLI does not report version ${version}: ${answer.stdout}${answer.stderr}`);
  }
}
await writeFile(path.join(destination, "target.json"), JSON.stringify({ target, rid, version }) + "\n");

/**
 * Downloads the release's archive for the target, checks that this repository's Release workflow
 * built it, and unpacks it. Nothing of an archive that does not verify reaches the package.
 */
async function unpackRelease() {
  const repository = "mycelium-cmbse/mycelium-hypha";
  const temporary = await mkdtemp(path.join(os.tmpdir(), "hypha-release-"));
  try {
    const name = `hypha-${version}-${rid}.zip`;
    const archive = path.join(temporary, name);
    run(`The release tools-v${version} has no ${name}, or it could not be downloaded`, "gh", [
      "release", "download", `tools-v${version}`, "--repo", repository, "--pattern", name, "--dir", temporary
    ]);
    run(`The build provenance of ${name} could not be verified`, "gh", [
      "attestation", "verify", archive, "--repo", repository,
      "--signer-workflow", `${repository}/.github/workflows/release.yml`
    ]);
    // The tar of Windows reads zip files; it is named in full because another one, which does not, may
    // come first on the PATH. Elsewhere unzip keeps the execute permission the archive records.
    if (process.platform === "win32") {
      run(`${name} could not be unpacked`, path.join(process.env.SystemRoot, "System32", "tar.exe"), ["-xf", archive, "-C", destination]);
    } else {
      run(`${name} could not be unpacked`, "unzip", ["-q", archive, "-d", destination]);
      await access(executable, constants.X_OK);
    }
  } finally {
    await rm(temporary, { recursive: true, force: true });
  }
}

/** Runs a program to its end, and stops the build when it fails. */
function run(failure, program, args) {
  const result = spawnSync(program, args, { stdio: "inherit" });
  if (result.error || result.status !== 0) {
    throw new Error(`${failure} (${result.error?.message ?? `exit code ${result.status}`}).`, { cause: result.error });
  }
}
