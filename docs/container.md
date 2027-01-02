# Hypha in a container

The container image `ghcr.io/mycelium-cmbse/mycelium-hypha` holds the `hypha` command and its MCP server, ready to run with Podman or Docker, on x64 and arm64. Nothing is installed on the machine itself, and the only thing left to download is the SysML v2 release you ask for.

Use it when you prefer a container, or when Windows security blocks `hypha.exe` (see [below](#when-windows-blocks-hyphaexe)). The image is published with each release of the hypha tools, from the first one after 3.0.0.

The examples use `podman`; with Docker, write `docker` instead. Replace `X.Y.Z` with the newest tools version, the `tools-vX.Y.Z` in the [releases](https://github.com/mycelium-cmbse/mycelium-hypha/releases).

## Start it from an MCP client

Most clients, such as Claude Desktop and Cline, take this configuration:

```json
{
  "mcpServers": {
    "hypha": {
      "command": "podman",
      "args": [
        "run", "-i", "--rm",
        "--read-only", "--tmpfs", "/tmp:exec", "--cap-drop=all", "--security-opt=no-new-privileges",
        "-v", "mycelium-hypha:/data",
        "ghcr.io/mycelium-cmbse/mycelium-hypha:X.Y.Z", "serve"
      ]
    }
  }
}
```

- **Claude Code:** `claude mcp add --scope user hypha -- podman run -i --rm --read-only --tmpfs /tmp:exec --cap-drop=all --security-opt=no-new-privileges -v mycelium-hypha:/data ghcr.io/mycelium-cmbse/mycelium-hypha:X.Y.Z serve`
- **VS Code:** run **MCP: Open User Configuration** and add the same `hypha` entry under `servers`, which VS Code uses in place of `mcpServers`. Disable the Hypha extension, which starts a `hypha` of its own.

On Windows and macOS the Podman machine or Docker Desktop has to be running before the client starts the server (`podman machine start`). Run `podman pull ghcr.io/mycelium-cmbse/mycelium-hypha:X.Y.Z` once beforehand: a client may give up waiting while the image downloads.

With the Claude plugin or the Claude Desktop bundle none of this is needed: they have [a setting](#the-plugins-setting) that starts the container.

Then ask, for example, "what SysML v2 releases are available?", and have the client install one. That takes a few minutes, once.

## The skills

The skills tell the client how to answer each kind of question with the server's tools. They are in the image, and the server offers them:

- **A client that reads skills from an MCP server**, such as Claude Code from version 2.1.331, has them without any further step.
- **Any other client** reads skills from a folder; [Hypha in other MCP clients](other-clients.md#2-configure-the-client) names it for each one. Let the image write them there. The folder has to exist first. In PowerShell on Windows:

  ```powershell
  New-Item -ItemType Directory -Force "$HOME\.agents\skills"
  podman run --rm -v "$HOME\.agents\skills:/skills" ghcr.io/mycelium-cmbse/mycelium-hypha:X.Y.Z skills install --to /skills
  ```

  On Linux, give the container your own rights to that folder: add `--user root` with Podman, which is your own user outside the container, or `--user "$(id -u):$(id -g)"` with Docker.

  Run it again after an update. It replaces the skills it wrote before, and refuses to write anything when the folder holds another skill of the same name, or one of these that was changed since.
- **Without skills** the server has every tool all the same, and its own instructions tell the client how to use them.

To leave the skills out of the server, add `-e HYPHA_SKILLS=off` before the image's name.

## Where the releases are

The installed releases are in the volume `mycelium-hypha`, which the container sees as `/data`. They stay there when the container ends and when you move to another version of the image. They are separate from the `hypha` data folder that clients without a container share.

The command line works on the same volume:

```sh
podman run --rm --read-only --tmpfs /tmp:exec --cap-drop=all --security-opt=no-new-privileges -v mycelium-hypha:/data ghcr.io/mycelium-cmbse/mycelium-hypha:X.Y.Z list
```

## Settings

- **GitHub token:** GitHub limits anonymous requests to 60 an hour. Add `-e GITHUB_TOKEN` before the image's name to pass on the variable of that name from your machine.
- **Proxy:** pass on `-e HTTPS_PROXY` in the same way.
- **A proxy that inspects TLS:** the container does not know your organisation's root certificate. Build an image of your own that does, with the certificate beside this `Containerfile`, and use its name:

  ```dockerfile
  FROM ghcr.io/mycelium-cmbse/mycelium-hypha:X.Y.Z
  USER root
  COPY company-root.pem /tmp/
  RUN cat /tmp/company-root.pem >> /etc/ssl/certs/ca-certificates.crt
  ENV SSL_CERT_FILE=/etc/ssl/certs/ca-certificates.crt
  USER $APP_UID
  ```

- **Locked down:** the commands on this page make the container itself read-only (`--read-only`, with `/tmp` in memory) and take every extra right from it (`--cap-drop=all`, `--security-opt=no-new-privileges`). `hypha` also runs as a user without root rights. Only the volume keeps what it writes.

## Check, update, remove

- **Check where it was built:** `gh attestation verify oci://ghcr.io/mycelium-cmbse/mycelium-hypha:X.Y.Z --repo mycelium-cmbse/mycelium-hypha`
- **Update:** change the version in the client's configuration. A published version never changes: a security fix of .NET or Alpine comes as a new version too, and there is no `latest`. To have your own machine hold you to one exact image, name it by its digest (`ghcr.io/mycelium-cmbse/mycelium-hypha@sha256:...`).
- **Remove:** take the server out of the client's configuration, then `podman volume rm mycelium-hypha`, which deletes the installed releases, and `podman rmi ghcr.io/mycelium-cmbse/mycelium-hypha:X.Y.Z`.

## When Windows blocks hypha.exe

On a managed Windows machine, the hypha plugin may report that `hypha.exe` was downloaded but could not be started, with "Access is denied". Microsoft Defender has a rule that blocks programs that are new or that few people use ("Block executable files from running unless they meet a prevalence, age, or trusted list criterion", `01443614-cd74-433a-b99e-2ecdc07bfc25`), and every hypha release is such a program. Another copy of the same file is blocked as well.

1. **Ask your IT department to allow `hypha.exe`.** This is the direct fix. The [security and deployment profile](security-profile/README.md) describes what hypha starts, reads, writes and downloads, with the hashes of its files.
2. **Or run it in a container.** The rule applies to Windows programs, not to what runs inside a Linux container. It is still a program that your organisation's policy blocks on the machine itself, so check first that the policy allows this.

Hypha never switches to a container on its own.

### The plugin's setting

The Claude plugin and the Claude Desktop bundle have a setting, **Run mycelium-hypha in a container**, which is off. Turn it on, and their launcher starts the container image in place of `hypha.exe`, with the skills and everything else as before:

1. Install Podman or Docker, and start it.
2. Turn the setting on. In Claude Code: `/plugin`, the **Installed** tab, this plugin, **Configure options**. In Claude Desktop: the settings of the `mycelium-hypha` extension.
3. Restart the client. The first start pulls the image, which can take a few minutes; `hypha_status` says so meanwhile. When the container engine does not answer, or the container does not start properly, it says that too.

The plugin names the exact image by its digest, and a plugin update brings the next one. It is available from the first plugin release that names an image; an older one has no such setting.

The releases you installed before are not in the container: it keeps its own, in the volume `mycelium-hypha`, so install the release you need once more.

Other clients that start the launcher have no such setting. Set the environment variable `HYPHA_CONTAINER` to `on` for the server in their configuration (`"env": { "HYPHA_CONTAINER": "on" }`). With `podman` or `docker` as its value, the launcher uses that one; with `on` it takes Podman when both are installed.
