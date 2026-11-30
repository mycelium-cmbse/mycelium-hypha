# SPDX-FileCopyrightText: 2026 Starion Group S.A.
# SPDX-License-Identifier: Apache-2.0
"""The SHA-256 hashes the package pins, against the tools release they are pinned for.

``bin/hypha-launch.json`` names a ``hypha`` version and the SHA-256 of each of its archives, and the
launcher refuses an archive that differs. This compares them with the digests GitHub computed for
the archives of the published ``tools-v<version>`` release, so that a version bumped without its
hashes, or a wrong hash, is found before any user's first start is refused.

Exits non-zero when the release is not published, or when a hash or a platform differs. Reads
``GITHUB_TOKEN`` when it is set, for the API's higher limit.

Usage: ``check_pinned_hashes.py``. The manifest is found from this script's own location.
"""

import json
import os
import pathlib
import sys
import urllib.error
import urllib.request

ROOT = pathlib.Path(__file__).resolve().parents[2]
RELEASES = 'https://api.github.com/repos/mycelium-cmbse/mycelium-hypha/releases/tags/'


def released_hashes(release, version):
    """The SHA-256 of each archive of a release, by platform."""
    prefix, suffix = f'hypha-{version}-', '.zip'

    return {
        asset['name'][len(prefix):-len(suffix)]: (asset.get('digest') or '').removeprefix('sha256:')
        for asset in release['assets']
        if asset['name'].startswith(prefix) and asset['name'].endswith(suffix)
    }


def differences(pinned, released):
    """What differs between the pinned hashes and the released ones, one line each."""
    return [
        f'{rid}: pinned {pinned.get(rid, "nothing")}, released {released.get(rid, "nothing")}'
        for rid in sorted(pinned.keys() | released.keys())
        if pinned.get(rid) != released.get(rid)
    ]


def main():
    manifest = json.loads((ROOT / 'bin' / 'hypha-launch.json').read_text(encoding='utf-8'))
    version, pinned = manifest['hyphaVersion'], manifest['sha256']
    headers = {'Accept': 'application/vnd.github+json', 'User-Agent': 'hypha-release-check'}
    if os.environ.get('GITHUB_TOKEN'):
        headers['Authorization'] = f'Bearer {os.environ["GITHUB_TOKEN"]}'

    request = urllib.request.Request(f'{RELEASES}tools-v{version}', headers=headers)
    try:
        with urllib.request.urlopen(request, timeout=60) as answer:
            release = json.load(answer)
    except urllib.error.URLError as error:
        print(f'::error::The release tools-v{version} could not be read: {error}')
        return 1

    wrong = differences(pinned, released_hashes(release, version))
    for line in wrong:
        print(f'::error::bin/hypha-launch.json pins another hash than tools-v{version} has: {line}')
    if not wrong:
        print(f'bin/hypha-launch.json pins the hashes of all {len(pinned)} archives of tools-v{version}.')

    return 1 if wrong else 0


if __name__ == '__main__':
    sys.exit(main())
