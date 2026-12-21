# SPDX-FileCopyrightText: 2026 Starion Group S.A.
# SPDX-License-Identifier: Apache-2.0
"""Tests for plugin_release_notes.

Run from the repository root: ``pytest .github/scripts``.
"""

import plugin_release_notes

CHANGELOG = """# Changelog

## [Unreleased]

### Added
- Not released yet.

## [3.2.0] - 2026-12-21

### Added
- **Something new.**

### Fixed
- **Something fixed.**

## [3.1.0] - 2026-11-27

### Added
- **Something older.**
"""


def test_the_section_of_a_version_ends_at_the_next_version():
    section = plugin_release_notes.changelog_section(CHANGELOG, '3.2.0')

    assert section == '### Added\n- **Something new.**\n\n### Fixed\n- **Something fixed.**'


def test_the_last_section_runs_to_the_end():
    assert plugin_release_notes.changelog_section(CHANGELOG, '3.1.0') == '### Added\n- **Something older.**'


def test_a_version_without_a_section_or_with_an_empty_one_has_none():
    assert plugin_release_notes.changelog_section(CHANGELOG, '3.3.0') is None
    assert plugin_release_notes.changelog_section('## [3.3.0] - 2026-12-22\n\n## [3.2.0]\n', '3.3.0') is None


def test_a_version_is_not_matched_by_its_prefix():
    assert plugin_release_notes.changelog_section(CHANGELOG, '3.2') is None


def test_the_notes_name_the_tools_the_bundle_and_the_changes():
    notes = plugin_release_notes.release_notes('3.2.0', '2.2.0', '### Added\n- **Something new.**')

    assert notes.startswith(
        'hypha 3.2.0 starts [tools 2.2.0]'
        '(https://github.com/mycelium-cmbse/mycelium-hypha/releases/tag/tools-v2.2.0)')
    assert '`hypha-3.2.0.mcpb`' in notes
    assert '/blob/v3.2.0/docs/other-clients.md' in notes
    assert 'gh attestation verify hypha-3.2.0.mcpb --repo mycelium-cmbse/mycelium-hypha\n' in notes
    assert '--predicate-type https://cyclonedx.org/bom' in notes
    assert '`hypha-launch-3.2.0.cdx.json`' in notes
    assert notes.endswith('## Changes\n\n### Added\n- **Something new.**\n')


def test_wrapped_paragraphs_and_list_items_are_joined():
    markdown = (
        'This release starts tools 2.2.0, and its launcher\n'
        'checks the download.\n'
        '\n'
        '### Added\n'
        '- **One** (`fixes #1`): a first\n'
        '  item, wrapped.\n'
        '- **Two**: a second item.\n'
        '  - A nested item,\n'
        '    wrapped too.\n'
        '1. A numbered item\n'
        '   over two lines.'
    )

    assert plugin_release_notes.unwrapped(markdown) == (
        'This release starts tools 2.2.0, and its launcher checks the download.\n'
        '\n'
        '### Added\n'
        '- **One** (`fixes #1`): a first item, wrapped.\n'
        '- **Two**: a second item.\n'
        '  - A nested item, wrapped too.\n'
        '1. A numbered item over two lines.'
    )


def test_code_tables_and_headings_are_kept_as_they_are():
    markdown = (
        'Run:\n'
        '```sh\n'
        'hypha generate\n'
        '  --tag 2026-05\n'
        '```\n'
        '| a | b |\n'
        '| --- | --- |\n'
        '### Fixed\n'
        'after the heading'
    )

    assert plugin_release_notes.unwrapped(markdown) == markdown


def test_the_notes_hold_the_changes_unwrapped():
    notes = plugin_release_notes.release_notes('3.2.0', '2.2.0', '- **Something**: wrapped\n  here.')

    assert notes.endswith('## Changes\n\n- **Something**: wrapped here.\n')


def test_main_writes_the_notes_of_a_released_version(capsys):
    assert plugin_release_notes.main(['3.1.0']) == 0

    assert capsys.readouterr().out.startswith('hypha 3.1.0 starts [tools ')


def test_main_refuses_a_version_the_changelog_does_not_hold(capsys):
    assert plugin_release_notes.main(['0.0.1']) == 1
    assert '0.0.1' in capsys.readouterr().err


def test_main_needs_one_version(capsys):
    assert plugin_release_notes.main([]) == 2
    assert 'usage' in capsys.readouterr().err
