# SPDX-FileCopyrightText: 2026 Starion Group S.A.
# SPDX-License-Identifier: Apache-2.0
"""Layout reconstruction: spacing repair, style spans, code detection, columns, header/footer."""

from __future__ import annotations

import pytest

from spec_extract.layout import assemble_lines
from spec_extract.model import Char

TIMES = "TimesNewRomanPSMT"
ITALIC = "TimesNewRomanPS-ItalicMT"
BOLD = "Arial-BoldMT"
CODE = "CourierNewPSMT"


def _row(
    tokens: list[tuple[str, str]],
    *,
    top: float = 100.0,
    x0: float = 50.0,
    size: float = 10.0,
    char_w: float = 6.0,
    gap: float = 3.0,
    page: int = 1,
) -> list[Char]:
    """Lay tokens out left-to-right on one row; ``gap`` (> 0.25*size) separates tokens with a space."""
    chars: list[Char] = []
    x = x0
    for index, (text, font) in enumerate(tokens):
        if index > 0:
            x += gap
        for glyph in text:
            chars.append(Char(text=glyph, x0=x, x1=x + char_w, top=top, size=size, fontname=font, page=page))
            x += char_w
    return chars


def test_single_column_lines_in_reading_order() -> None:
    page = _row([("First", TIMES), ("line", TIMES)], top=100) + _row([("Second", TIMES), ("line", TIMES)], top=120)

    lines = assemble_lines([page])

    assert [line.text for line in lines] == ["First line", "Second line"]


def test_dropped_space_between_italic_words_is_restored() -> None:
    page = _row([("documented", ITALIC), ("element", ITALIC)], top=100)

    lines = assemble_lines([page])

    assert lines[0].text == "documented element"
    assert [span.style for span in lines[0].spans] == ["italic"]


def test_inline_code_word_becomes_a_code_span() -> None:
    page = _row([("use", TIMES), ("body", CODE), ("now", TIMES)], top=100)

    line = assemble_lines([page])[0]

    assert line.text == "use body now"
    assert line.is_code is False
    assert any(span.style == "code" and span.text.strip() == "body" for span in line.spans)


def test_monospace_line_is_flagged_as_code() -> None:
    page = _row([("class", CODE), ("Foo;", CODE)], top=100)

    assert assemble_lines([page])[0].is_code is True


def test_bold_run_is_a_bold_span() -> None:
    page = _row([("Plain", TIMES), ("strong", BOLD)], top=100)

    line = assemble_lines([page])[0]

    assert line.text == "Plain strong"
    assert any(span.style == "bold" and span.text.strip() == "strong" for span in line.spans)


def test_two_columns_read_left_then_right() -> None:
    page: list[Char] = []
    for index, top in enumerate((100, 120, 140, 160)):
        page += _row([(f"L{index}", TIMES)], top=top, x0=50)
        page += _row([(f"R{index}", TIMES)], top=top, x0=320)

    lines = assemble_lines([page])

    assert [line.text for line in lines] == ["L0", "L1", "L2", "L3", "R0", "R1", "R2", "R3"]


def test_running_header_and_page_numbers_are_stripped() -> None:
    page1 = (
        _row([("Running", TIMES), ("Header", TIMES)], top=10)
        + _row([("Alpha", TIMES), ("beta", TIMES)], top=100)
        + _row([("7", TIMES)], top=760)
    )
    page2 = (
        _row([("Running", TIMES), ("Header", TIMES)], top=10, page=2)
        + _row([("Gamma", TIMES), ("delta", TIMES)], top=100, page=2)
        + _row([("8", TIMES)], top=760, page=2)
    )

    lines = assemble_lines([page1, page2])

    assert [line.text for line in lines] == ["Alpha beta", "Gamma delta"]


def test_a_row_repeated_inside_every_page_is_kept() -> None:
    pages = [
        _row([(f"Footer{number}", TIMES)], top=760, page=number)
        + _row([(f"Intro{'abc'[number - 1]}", TIMES)], top=80, page=number)
        + _row([("(none)", TIMES)], top=100, page=number)
        + _row([("}", CODE)], top=120, page=number)
        + _row([("1", TIMES)], top=140, page=number)
        for number in (1, 2, 3)
    ]

    lines = assemble_lines(pages)

    assert [line.text for line in lines] == [
        text for page in "abc" for text in (f"Intro{page}", "(none)", "}", "1")
    ]


def test_a_row_that_opens_few_pages_is_kept_though_it_stands_inside_many() -> None:
    pages = []
    for number in range(1, 11):
        opening = [f"Page{'abcdefghij'[number - 1]}", "None."]
        if number in (3, 7):
            # Two pages of ten: below the 30% a running header needs.
            opening.reverse()
        tops = (80, 100)
        pages.append([char for text, top in zip(opening, tops, strict=True) for char in _row([(text, TIMES)], top=top)])
        pages[-1] += _row([(f"End{'abcdefghij'[number - 1]}", TIMES)], top=120)

    assert [line.text for line in assemble_lines(pages)].count("None.") == 10


@pytest.mark.parametrize(("footed", "stripped"), [(3, True), (2, False)])
def test_a_last_row_is_stripped_from_30_percent_of_the_pages_on(footed: int, stripped: bool) -> None:
    pages = []
    for number in range(1, 11):
        page = _row([(f"Body{'abcdefghij'[number - 1]}", TIMES)], top=80, page=number)
        if number <= footed:
            page += _row([(f"Footer {number}", TIMES)], top=760, page=number)
        pages.append(page)

    footers = [line.text for line in assemble_lines(pages) if line.text.startswith("Footer")]

    assert footers == ([] if stripped else [f"Footer {number}" for number in range(1, footed + 1)])


def test_a_page_that_holds_only_the_running_footer_yields_no_lines() -> None:
    pages = [
        _row([(f"Body{letter}", TIMES)], top=80) + _row([("Footer1", TIMES)], top=760) for letter in "ab"
    ] + [_row([("Footer1", TIMES)], top=760)]

    assert [line.text for line in assemble_lines(pages)] == ["Bodya", "Bodyb"]


def test_body_text_that_says_what_the_footer_says_is_kept() -> None:
    pages = [
        _row([(f"Start{letter}", TIMES)], top=80)
        + _row([("Footer1", TIMES)], top=100)
        + _row([(f"End{letter}", TIMES)], top=120)
        + _row([("Footer1", TIMES)], top=760)
        for letter in "ab"
    ]

    assert [line.text for line in assemble_lines(pages)] == ["Starta", "Footer1", "Enda", "Startb", "Footer1", "Endb"]


def test_the_footer_of_a_two_column_page_is_stripped_whole() -> None:
    pages: list[list[Char]] = []
    for number in (1, 2):
        page: list[Char] = []
        for index, top in enumerate((100, 120, 140, 160)):
            page += _row([(f"L{index}{'ab'[number - 1]}", TIMES)], top=top, x0=50, page=number)
            page += _row([(f"R{index}{'ab'[number - 1]}", TIMES)], top=top, x0=320, page=number)
        # The page number stands in the left column, the running title in the right one.
        page += _row([(str(number), TIMES)], top=760, x0=50, page=number)
        page += _row([("Running", TIMES), ("Title", TIMES)], top=760, x0=320, page=number)
        pages.append(page)

    lines = [line.text for line in assemble_lines(pages)]

    assert lines == [f"{column}{index}{page}" for page in "ab" for column in "LR" for index in range(4)]


def test_an_empty_page_is_skipped() -> None:
    assert [line.text for line in assemble_lines([[], _row([("Alpha", TIMES)])])] == ["Alpha"]
