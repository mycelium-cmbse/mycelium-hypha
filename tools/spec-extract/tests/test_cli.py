# SPDX-FileCopyrightText: 2026 Starion Group S.A.
# SPDX-License-Identifier: Apache-2.0
"""The ``python -m spec_extract`` entry point: argument parsing and the missing-PDF exit path.

Real extraction is already covered by ``test_generate.py`` against the real PDFs when present; this
only exercises the CLI wrapper itself, so it needs no PDFs at all.
"""

from __future__ import annotations

from pathlib import Path

import pytest

import spec_extract.__main__ as cli
from spec_extract.__main__ import main


def test_requires_repo_root_and_tag() -> None:
    with pytest.raises(SystemExit):
        main([])


def test_missing_pdfs_exits_non_zero_and_names_them(tmp_path: Path, capsys: pytest.CaptureFixture[str]) -> None:
    exit_code = main(["--repo-root", str(tmp_path), "--tag", "2099-01"])

    assert exit_code == 1
    error = capsys.readouterr().err
    assert "1-Kernel_Modeling_Language.pdf" in error
    assert "2a-OMG_Systems_Modeling_Language.pdf" in error
    assert str(tmp_path / "sources" / "2099-01" / "specs") in error


def _seed_pdfs(repo_root: Path, tag: str) -> None:
    specs_dir = repo_root / "sources" / tag / "specs"
    specs_dir.mkdir(parents=True)
    (specs_dir / cli.KERML_PDF).touch()
    (specs_dir / cli.SYSML_PDF).touch()


def _stub_pipeline(monkeypatch: pytest.MonkeyPatch) -> list[Path]:
    """Replaces the pipeline calls with recorders; returns the ``out_dir``s ``write_clauses`` saw."""
    recorded: list[Path] = []
    monkeypatch.setattr(cli, "extract_document", lambda pdf, meta: ["fake-clause"])
    monkeypatch.setattr(cli, "write_clauses", lambda clauses, out_dir: recorded.append(out_dir))
    monkeypatch.setattr(cli, "write_index", lambda clauses, out_dir: None)
    monkeypatch.setattr(cli, "write_index_json", lambda clauses, out_dir: None)
    return recorded


def test_out_dir_defaults_to_repo_root_when_out_root_is_omitted(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    _seed_pdfs(tmp_path, "2026-05")
    recorded = _stub_pipeline(monkeypatch)

    exit_code = main(["--repo-root", str(tmp_path), "--tag", "2026-05"])

    assert exit_code == 0
    assert recorded == [
        tmp_path / "knowledge" / "2026-05" / "spec" / "kerml",
        tmp_path / "knowledge" / "2026-05" / "spec" / "sysml2",
    ]


def test_the_json_index_is_written_after_the_pages_it_lists(tmp_path: Path, monkeypatch: pytest.MonkeyPatch) -> None:
    # A running "hypha serve" reads the pages again once index.json changes, and not after that.
    _seed_pdfs(tmp_path, "2026-05")
    _stub_pipeline(monkeypatch)
    written: list[tuple[str, str]] = []
    for writer in ("write_clauses", "write_index", "write_index_json"):
        monkeypatch.setattr(
            cli, writer, lambda clauses, out_dir, writer=writer: written.append((out_dir.name, writer))
        )

    assert main(["--repo-root", str(tmp_path), "--tag", "2026-05"]) == 0

    for document in ("kerml", "sysml2"):
        writers = [writer for name, writer in written if name == document]
        assert sorted(writers) == ["write_clauses", "write_index", "write_index_json"]
        assert writers[-1] == "write_index_json"


def test_the_transformation_is_extracted_when_its_pdf_is_there(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    _seed_pdfs(tmp_path, "2026-05")
    specs_dir = tmp_path / "sources" / "2026-05" / "specs"
    (specs_dir / "2b-SysML_v1_to_v2_Transformation.pdf").touch()
    extracted: list[tuple[Path, str]] = []
    recorded = _stub_pipeline(monkeypatch)
    monkeypatch.setattr(
        cli, "extract_document", lambda pdf, meta: extracted.append((pdf, meta.document)) or ["fake-clause"]
    )

    exit_code = main(["--repo-root", str(tmp_path), "--tag", "2026-05"])

    assert exit_code == 0
    assert [out_dir.name for out_dir in recorded] == ["kerml", "sysml2", "sysml2-transformation"]
    assert extracted == [
        (specs_dir / "1-Kernel_Modeling_Language.pdf", "KerML"),
        (specs_dir / "2a-OMG_Systems_Modeling_Language.pdf", "SysML"),
        (specs_dir / "2b-SysML_v1_to_v2_Transformation.pdf", "SysMLTransformation"),
    ]


@pytest.mark.parametrize("corrupt", [True, False])
def test_a_transformation_that_yields_nothing_leaves_the_language_text_complete(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str], corrupt: bool
) -> None:
    _seed_pdfs(tmp_path, "2026-05")
    (tmp_path / "sources" / "2026-05" / "specs" / cli.TRANSFORMATION_PDF).touch()
    recorded = _stub_pipeline(monkeypatch)

    def extract(pdf: Path, meta: object) -> list[str]:
        if pdf.name != cli.TRANSFORMATION_PDF:
            return ["fake-clause"]
        if corrupt:
            raise ValueError("not a PDF")
        return []

    monkeypatch.setattr(cli, "extract_document", extract)

    exit_code = main(["--repo-root", str(tmp_path), "--tag", "2026-05"])

    assert exit_code == 0
    assert [out_dir.name for out_dir in recorded] == ["kerml", "sysml2"]
    error = capsys.readouterr().err
    assert cli.TRANSFORMATION_PDF in error
    assert "2026-05" in error
    assert ("not a PDF" in error) is corrupt


def test_a_language_document_that_cannot_be_read_still_fails(tmp_path: Path, monkeypatch: pytest.MonkeyPatch) -> None:
    _seed_pdfs(tmp_path, "2026-05")
    _stub_pipeline(monkeypatch)

    def extract(pdf: Path, meta: object) -> list[str]:
        raise ValueError("not a PDF")

    monkeypatch.setattr(cli, "extract_document", extract)

    with pytest.raises(ValueError, match="not a PDF"):
        main(["--repo-root", str(tmp_path), "--tag", "2026-05"])


def test_out_root_overrides_where_output_is_written(tmp_path: Path, monkeypatch: pytest.MonkeyPatch) -> None:
    repo_root = tmp_path / "repo"
    out_root = tmp_path / "out"
    _seed_pdfs(repo_root, "2026-05")
    recorded = _stub_pipeline(monkeypatch)

    exit_code = main(
        ["--repo-root", str(repo_root), "--tag", "2026-05", "--out-root", str(out_root)]
    )

    assert exit_code == 0
    assert recorded == [
        out_root / "knowledge" / "2026-05" / "spec" / "kerml",
        out_root / "knowledge" / "2026-05" / "spec" / "sysml2",
    ]


def test_tag_and_api_version_cannot_be_combined(tmp_path: Path) -> None:
    with pytest.raises(SystemExit):
        main(["--repo-root", str(tmp_path), "--tag", "2026-05", "--api-version", "2026-04"])


def test_missing_api_pdf_exits_non_zero_and_names_it(tmp_path: Path, capsys: pytest.CaptureFixture[str]) -> None:
    exit_code = main(["--repo-root", str(tmp_path), "--api-version", "2099-01"])

    assert exit_code == 1
    error = capsys.readouterr().err
    assert "3-Systems_Modeling_API_and_Services.pdf" in error
    assert str(tmp_path / "sources" / "api" / "2099-01" / "specs") in error


def test_api_version_reads_and_writes_under_the_api_folders(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    repo_root = tmp_path / "repo"
    out_root = tmp_path / "out"
    specs_dir = repo_root / "sources" / "api" / "2026-04" / "specs"
    specs_dir.mkdir(parents=True)
    (specs_dir / cli.API_PDF).touch()
    extracted: list[tuple[Path, str]] = []
    recorded = _stub_pipeline(monkeypatch)
    monkeypatch.setattr(
        cli, "extract_document", lambda pdf, meta: extracted.append((pdf, meta.document)) or ["fake-clause"]
    )

    exit_code = main(
        ["--repo-root", str(repo_root), "--api-version", "2026-04", "--out-root", str(out_root)]
    )

    assert exit_code == 0
    assert extracted == [(specs_dir / cli.API_PDF, "SystemsModelingAPI")]
    # One document, so no per-document subfolder, and never inside a language release's folder.
    assert recorded == [out_root / "knowledge" / "api" / "2026-04" / "spec"]


@pytest.mark.parametrize(
    ("args", "folder", "pdf", "version"),
    [
        (["--api-version", "2026-04"], ("sources", "api", "2026-04", "specs"), cli.API_PDF, "2026-04"),
        (["--tag", "2026-05"], ("sources", "2026-05", "specs"), cli.KERML_PDF, "2026-05"),
    ],
)
def test_no_clauses_exits_non_zero_and_names_the_pdf_and_version(
    tmp_path: Path,
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
    args: list[str],
    folder: tuple[str, ...],
    pdf: str,
    version: str,
) -> None:
    specs_dir = tmp_path.joinpath(*folder)
    specs_dir.mkdir(parents=True)
    for name in (cli.API_PDF, cli.KERML_PDF, cli.SYSML_PDF):
        (specs_dir / name).touch()
    recorded = _stub_pipeline(monkeypatch)
    monkeypatch.setattr(cli, "extract_document", lambda pdf, meta: [])

    exit_code = main(["--repo-root", str(tmp_path), *args])

    assert exit_code == 1
    error = capsys.readouterr().err
    assert pdf in error
    assert version in error
    # Nothing is written for a document that yielded no clauses.
    assert recorded == []
