# SPDX-FileCopyrightText: 2026 Starion Group S.A.
# SPDX-License-Identifier: Apache-2.0
"""Tests for check_pinned_hashes; nothing here reaches the network.

Run from the repository root: ``pytest .github/scripts``.
"""

import hashlib
import io
import json
import urllib.error

import check_pinned_hashes
import pytest

WINDOWS, LINUX = 'a' * 64, 'b' * 64
PINNED = {'win-x64': WINDOWS, 'linux-x64': LINUX}
INDEX = b'{"manifests": []}'
IMAGE = f'ghcr.io/mycelium-cmbse/mycelium-hypha@sha256:{hashlib.sha256(INDEX).hexdigest()}'


def asset(name, digest):
    return {'name': name, 'digest': digest}


def release(*extra):
    return {'assets': [
        asset('hypha-2.1.0-win-x64.zip', f'sha256:{WINDOWS}'),
        asset('hypha-2.1.0-linux-x64.zip', f'sha256:{LINUX}'),
        *extra,
    ]}


@pytest.fixture
def check(tmp_path, monkeypatch):
    """Runs the check over a manifest and what GitHub and the registry answer, and keeps the requests it made."""
    requests = []

    def run(pinned, answer, image=None, registry=INDEX):
        (tmp_path / 'bin').mkdir()
        (tmp_path / 'bin' / 'hypha-launch.json').write_text(
            json.dumps({'hyphaVersion': '2.1.0', 'sha256': pinned, 'image': image}), encoding='utf-8')

        def urlopen(request, timeout):
            requests.append(request)
            if '/token?' in request.full_url:
                return io.BytesIO(b'{"token": "anonymous"}')
            if '/manifests/' in request.full_url:
                if isinstance(registry, Exception):
                    raise registry
                return io.BytesIO(registry)
            if isinstance(answer, Exception):
                raise answer
            return io.BytesIO(json.dumps(answer).encode())

        monkeypatch.setattr(check_pinned_hashes, 'ROOT', tmp_path)
        monkeypatch.setattr(check_pinned_hashes.urllib.request, 'urlopen', urlopen)

        return check_pinned_hashes.main()

    run.requests = requests
    monkeypatch.delenv('GITHUB_TOKEN', raising=False)

    return run


def test_reads_the_archives_of_the_version_and_nothing_else():
    other = release(
        asset('hypha-2.1.0-osx-x64.zip', None),
        asset('hypha-2.0.0-win-x64.zip', 'sha256:other version'),
        asset('Hypha.Tools.2.1.0.nupkg', 'sha256:not an archive'),
        asset('THIRD-PARTY-NOTICES.txt', 'sha256:not an archive'))

    assert check_pinned_hashes.released_hashes(other, '2.1.0') == {**PINNED, 'osx-x64': ''}


@pytest.mark.parametrize(('pinned', 'released', 'expected'), [
    ({'win-x64': 'a'}, {'win-x64': 'a'}, []),
    ({'win-x64': 'a'}, {'win-x64': 'b'}, ['win-x64: pinned a, released b']),
    ({'win-x64': 'a'}, {}, ['win-x64: pinned a, released nothing']),
    ({}, {'win-x64': 'b'}, ['win-x64: pinned nothing, released b']),
])
def test_names_each_platform_that_differs(pinned, released, expected):
    assert check_pinned_hashes.differences(pinned, released) == expected


def test_accepts_the_hashes_of_the_published_release(check, capsys):
    assert check(PINNED, release()) == 0
    assert 'all 2 archives of tools-v2.1.0' in capsys.readouterr().out
    assert check.requests[0].full_url.endswith('/releases/tags/tools-v2.1.0')
    assert check.requests[0].get_header('Authorization') is None


def test_sends_the_token_when_there_is_one(check, monkeypatch):
    monkeypatch.setenv('GITHUB_TOKEN', 'secret')

    check(PINNED, release())

    assert check.requests[0].get_header('Authorization') == 'Bearer secret'


def test_refuses_a_hash_the_release_does_not_have(check, capsys):
    assert check({**PINNED, 'win-x64': 'c' * 64}, release()) == 1

    output = capsys.readouterr().out
    assert output.startswith('::error::')
    assert 'win-x64' in output
    assert 'linux-x64' not in output


def test_refuses_a_version_that_is_not_published(check, capsys):
    missing = urllib.error.HTTPError('https://example.test', 404, 'Not Found', None, None)

    assert check(PINNED, missing) == 1
    assert 'tools-v2.1.0 could not be read' in capsys.readouterr().out


def test_asks_the_registry_nothing_when_no_image_is_pinned(check):
    assert check(PINNED, release()) == 0
    assert len(check.requests) == 1


def test_accepts_the_image_the_registry_has_for_the_version(check, capsys, monkeypatch):
    monkeypatch.setenv('GITHUB_TOKEN', 'secret')

    assert check(PINNED, release(), IMAGE) == 0
    assert 'pins the container image of 2.1.0' in capsys.readouterr().out
    assert check.requests[-1].full_url == 'https://ghcr.io/v2/mycelium-cmbse/mycelium-hypha/manifests/2.1.0'
    assert check.requests[1].get_header('Authorization') is None
    assert check.requests[2].get_header('Authorization') == 'Bearer anonymous'


def test_refuses_an_image_the_registry_does_not_have_for_the_version(check, capsys):
    other = f'ghcr.io/mycelium-cmbse/mycelium-hypha@sha256:{"c" * 64}'

    assert check(PINNED, release(), other) == 1

    output = capsys.readouterr().out
    assert '::error::bin/hypha-launch.json pins another image than 2.1.0 has' in output
    assert IMAGE in output


def test_refuses_an_image_that_is_not_published(check, capsys):
    missing = urllib.error.HTTPError('https://example.test', 404, 'Not Found', None, None)

    assert check(PINNED, release(), IMAGE, missing) == 1
    assert 'The container image of 2.1.0 could not be read' in capsys.readouterr().out
