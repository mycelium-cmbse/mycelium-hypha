# SPDX-FileCopyrightText: 2026 Starion Group S.A.
# SPDX-License-Identifier: Apache-2.0
"""The SHA-256 hashes the package pins, against the tools release they are pinned for.

``bin/hypha-launch.json`` names a ``hypha`` version and the SHA-256 of each of its archives, and the
launcher refuses an archive that differs. This compares them with the digests GitHub computed for
the archives of the published ``tools-v<version>`` release, so that a version bumped without its
hashes, or a wrong hash, is found before any user's first start is refused.

It may also pin the container image of that version, by digest, which the launcher starts when the user
asks for a container. That digest is compared with the image the registry has under the version's tag.

Exits non-zero when the release or the image is not published, or when a hash, a platform or the image
differs. Reads ``GITHUB_TOKEN`` when it is set, for the API's higher limit; the registry is asked without
it, as a user's container engine does, so an image that is not public is found too.

Usage: ``check_pinned_hashes.py``. The manifest is found from this script's own location.
"""

import hashlib
import json
import os
import pathlib
import sys
import urllib.error
import urllib.request

ROOT = pathlib.Path(__file__).resolve().parents[2]
RELEASES = 'https://api.github.com/repos/mycelium-cmbse/mycelium-hypha/releases/tags/'
IMAGE = 'mycelium-cmbse/mycelium-hypha'
REGISTRY = 'https://ghcr.io'
INDEX_TYPES = 'application/vnd.oci.image.index.v1+json, application/vnd.docker.distribution.manifest.list.v2+json'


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


def published_image(version):
    """The name, with its digest, of the image the registry has under a version's tag."""
    agent = {'User-Agent': 'hypha-release-check'}
    token = urllib.request.Request(f'{REGISTRY}/token?scope=repository:{IMAGE}:pull', headers=agent)
    with urllib.request.urlopen(token, timeout=60) as answer:
        headers = {**agent, 'Accept': INDEX_TYPES, 'Authorization': f'Bearer {json.load(answer)["token"]}'}

    manifest = urllib.request.Request(f'{REGISTRY}/v2/{IMAGE}/manifests/{version}', headers=headers)
    with urllib.request.urlopen(manifest, timeout=60) as answer:
        # The digest of an image is the SHA-256 of its manifest, so it need not be taken from a header.
        return f'ghcr.io/{IMAGE}@sha256:{hashlib.sha256(answer.read()).hexdigest()}'


def image_problem(pinned, version):
    """What is wrong with the pinned image, or nothing when it is the published one."""
    try:
        published = published_image(version)
    except urllib.error.URLError as error:
        return f'The container image of {version} could not be read from the registry: {error}'

    return None if pinned == published else (
        f'bin/hypha-launch.json pins another image than {version} has: pinned {pinned}, published {published}')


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

    problem = image_problem(manifest['image'], version) if manifest.get('image') else None
    if problem:
        print(f'::error::{problem}')
    elif manifest.get('image'):
        print(f'bin/hypha-launch.json pins the container image of {version}.')

    return 1 if wrong or problem else 0


if __name__ == '__main__':
    sys.exit(main())
