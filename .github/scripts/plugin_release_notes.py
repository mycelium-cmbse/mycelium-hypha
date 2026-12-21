# SPDX-FileCopyrightText: 2026 Starion Group S.A.
# SPDX-License-Identifier: Apache-2.0
"""The notes of a plugin release, from the repository at its tag.

The Claude Desktop bundle workflow publishes the plugin release itself, so its notes are written
from what the release change committed: the tools version ``manifest.source.json`` names, and the
version's section of ``CHANGELOG.md``, which the release change moved out of ``[Unreleased]``.

Exits non-zero when the changelog has no section for the version, or an empty one.

Usage: ``plugin_release_notes.py <version>``, writing the notes to standard output. The files are
found from this script's own location.
"""

import json
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
REPOSITORY = 'https://github.com/mycelium-cmbse/mycelium-hypha'
ITEM = re.compile(r'\s*(?:[-*+]|\d+[.)])\s')


def changelog_section(changelog, version):
    """The body of the ``## [version]`` section, without its heading, or None when there is none."""
    lines = changelog.splitlines()
    heading = f'## [{version}]'

    for index, line in enumerate(lines):
        if line == heading or line.startswith(f'{heading} '):
            body = []
            for following in lines[index + 1:]:
                if following.startswith('## ['):
                    break
                body.append(following)
            return '\n'.join(body).strip() or None

    return None


def unwrapped(markdown):
    """The Markdown with each paragraph and list item on one line.

    The changelog is wrapped at about 100 characters, and GitHub shows every line break of a
    release's notes as one. A line continues the paragraph or list item before it unless it is
    blank, a heading, a list item, a table row or a fence; fenced code is kept as it is.
    """
    lines = []
    fenced = False
    joinable = False

    for line in markdown.splitlines():
        stripped = line.strip()

        if stripped.startswith('```'):
            fenced = not fenced
            lines.append(line)
            joinable = False
        elif fenced:
            lines.append(line)
        elif not stripped or stripped.startswith(('#', '|')):
            lines.append(line)
            joinable = False
        elif ITEM.match(line):
            lines.append(line.rstrip())
            joinable = True
        elif joinable:
            lines[-1] = f'{lines[-1]} {stripped}'
        else:
            lines.append(line.rstrip())
            joinable = True

    return '\n'.join(lines)


def release_notes(version, hypha_version, section):
    """The release notes of plugin ``version``, which starts tools ``hypha_version``."""
    return '\n'.join([
        (
            f'hypha {version} starts [tools {hypha_version}]({REPOSITORY}/releases/tag/tools-v{hypha_version}): '
            'on its next start the launcher downloads that `hypha` and checks it against the SHA-256 '
            'pinned in the plugin.'
        ),
        '',
        (
            'Update with `/plugin marketplace update`, then `/reload-plugins`. Claude Desktop installs '
            f'`hypha-{version}.mcpb`, attached to this release; the other clients start the same server '
            f'from the configuration in [docs/other-clients.md]({REPOSITORY}/blob/v{version}/docs/other-clients.md).'
        ),
        '',
        f'Check the bundle\'s build provenance, and its SBOM, `hypha-launch-{version}.cdx.json`:',
        '',
        '```sh',
        f'gh attestation verify hypha-{version}.mcpb --repo mycelium-cmbse/mycelium-hypha',
        (
            f'gh attestation verify hypha-{version}.mcpb --repo mycelium-cmbse/mycelium-hypha '
            '--predicate-type https://cyclonedx.org/bom'
        ),
        '```',
        '',
        '## Changes',
        '',
        unwrapped(section),
        '',
    ])


def main(arguments):
    if len(arguments) != 1:
        print('usage: plugin_release_notes.py <version>', file=sys.stderr)
        return 2

    version = arguments[0]
    changelog = (ROOT / 'CHANGELOG.md').read_text(encoding='utf-8')
    section = changelog_section(changelog, version)
    if section is None:
        print(f'CHANGELOG.md has no section, or an empty one, for {version}.', file=sys.stderr)
        return 1

    manifest = json.loads((ROOT / 'manifest.source.json').read_text(encoding='utf-8'))
    sys.stdout.write(release_notes(version, manifest['hyphaVersion'], section))
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
