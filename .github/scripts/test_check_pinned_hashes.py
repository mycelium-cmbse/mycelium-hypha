# SPDX-FileCopyrightText: 2026 Starion Group S.A.
# SPDX-License-Identifier: Apache-2.0
"""Tests for check_pinned_hashes; nothing here reaches the network.

Run from the repository root: ``pytest .github/scripts``.
"""

import io
import json
import urllib.error

import check_pinned_hashes
import pytest

WINDOWS, LINUX = 'a' * 64, 'b' * 64
PINNED = {'win-x64': WINDOWS, 'linux-x64': LINUX}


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
    """Runs the check over a manifest and what GitHub answers, and keeps the request it made."""
    requests = []

    def run(pinned, answer):
        (tmp_path / 'bin').mkdir()
        (tmp_path / 'bin' / 'hypha-launch.json').write_text(
            json.dumps({'hyphaVersion': '2.1.0', 'sha256': pinned}), encoding='utf-8')

        def urlopen(request, timeout):
            requests.append(request)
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
