#!/usr/bin/env python3
"""Convert a PDF into plain text that an LLM can read.

Word positions come from poppler (pdftotext -bbox). Two-column pages are
read down the left column, then the right. A heading that spans the page
stays in place between those bands. Repeated running headers, footers, and
margin page numbers are dropped. Line-break hyphens are joined, and letters
the PDF spaced apart are put back together.

Requires pdftotext from poppler-utils.

    python3 tools/pdf_to_llm.py book.pdf -o book.txt
    python3 tools/pdf_to_llm.py book.pdf > book.txt
"""

from __future__ import annotations

import argparse
import html
import re
import statistics
import subprocess
import sys
from collections import Counter
from dataclasses import dataclass

# These three bytes are math glyphs whose font has no Unicode map.
# On the grade-8 textbook they are equals, plus, and minus.
_MATH_GLYPHS = {
    "\x1f": "=",
    "\x1e": "+",
    "\x1d": "-",
}

_WORD_RE = re.compile(
    r'<word xMin="([^"]+)" yMin="([^"]+)" xMax="([^"]+)" yMax="([^"]+)">([^<]*)</word>'
)
_PAGE_RE = re.compile(
    r'<page width="[^"]+" height="([^"]+)">(.*?)</page>',
    re.DOTALL,
)
_ONE_LETTER_RE = re.compile(r"^[A-Za-zА-Яа-яЁё]$")
_CYRILLIC_LETTER_RE = re.compile(r"[А-Яа-яЁё]")
_BROKEN_WORD_RE = re.compile(r"[A-Za-zА-Яа-яЁё]-$")
_UPPER_RUN_RE = re.compile(r"^[A-ZА-ЯЁ]{1,8}$")
_HEADING_RE = re.compile(r"^(?:§\s*|ГЛАВА\b|Глава\b|ТЕМА\b|Тема\b|Пример\b|ПРИМЕР\b)")
_NUMBERED_HEADING_RE = re.compile(r"^\d+\.\d+\.?\s+\S")
_LIST_RE = re.compile(r"^(?:•|[—–]|\d+\.|[IVXLC]+\.)\s+\S")
_CYRILLIC_WORD_RE = re.compile(r"[А-Яа-яЁё]{3,}")
_ABBREVIATION_END_RE = re.compile(
    r"(?:^|\s)(?:[A-Za-zА-Яа-яЁё]\.|гг\.|др\.|т\.\s*е\.)$"
)
_LETTER_WORD_RE = re.compile(r"[A-Za-zА-Яа-яЁё]+")
_SHORT_PIECE_RE = re.compile(r"[A-Za-zА-Яа-яЁё]{1,3}")
_BLOCK_END_RE = re.compile(r"[.!?…:;][\"»”)\]]*$")
_LEADERS_RE = re.compile(r"(?:\s*\.\s*){3,}")
_CONTROL_RE = re.compile(r"[\x00-\x08\x0b\x0c\x0e-\x1f]")
_WORD_TOKEN_RE = re.compile(r"[A-Za-zА-Яа-яЁё]{2,}")
_MIN_SPACE_GAP = 0.3
_MAX_SPACE_GAP = 8.0
_MIN_COLUMN_GAP = 12.0
_MIN_GUTTER_LINES = 4


@dataclass(frozen=True)
class Word:
    x0: float
    y0: float
    x1: float
    y1: float
    text: str


@dataclass(frozen=True)
class Gutter:
    left: float
    right: float
    min_gap: float

    @property
    def mid(self) -> float:
        return (self.left + self.right) / 2


def convert_pdf(path: str, first_page: int | None, last_page: int | None) -> str:
    pages = load_pages(path, first_page, last_page)
    headers, footers = repeated_margins(pages)
    lines: list[str] = []
    for page_height, page_lines in pages:
        lines.extend(page_text(page_lines, page_height, headers, footers))
    return render(lines)


def load_pages(path: str, first_page: int | None, last_page: int | None) -> list[tuple[float, list[list[Word]]]]:
    command = ["pdftotext", "-bbox", "-q"]
    if first_page is not None:
        command.extend(["-f", str(first_page)])
    if last_page is not None:
        command.extend(["-l", str(last_page)])
    command.extend([path, "-"])
    try:
        completed = subprocess.run(command, check=True, capture_output=True)
    except FileNotFoundError:
        raise SystemExit("pdftotext was not found. Install poppler-utils.")
    except subprocess.CalledProcessError as error:
        message = error.stderr.decode("utf-8", errors="replace").strip()
        raise SystemExit(message or f"pdftotext failed with exit code {error.returncode}.")

    document = completed.stdout.decode("utf-8", errors="replace")
    pages: list[tuple[float, list[list[Word]]]] = []
    for height, body in _PAGE_RE.findall(document):
        words = [
            Word(float(x0), float(y0), float(x1), float(y1), raw)
            for x0, y0, x1, y1, raw in _WORD_RE.findall(body)
            if raw.strip() or any(char in _MATH_GLYPHS for char in raw)
        ]
        pages.append((float(height), cluster_lines(words)))
    return pages


def cluster_lines(words: list[Word]) -> list[list[Word]]:
    if not words:
        return []
    ordered = sorted(words, key=lambda word: (word.y0, word.x0))
    lines: list[list[Word]] = [[ordered[0]]]
    for word in ordered[1:]:
        if same_line(lines[-1], word):
            lines[-1].append(word)
        else:
            lines.append([word])
    return lines


def same_line(line: list[Word], word: Word) -> bool:
    # Compare to the line's own top, not its growing box. A growing box
    # swallows the next line and then the other column.
    anchor = statistics.median(item.y0 for item in line)
    return abs(word.y0 - anchor) <= 3.5


def repeated_margins(pages: list[tuple[float, list[list[Word]]]]) -> tuple[set[str], set[str]]:
    counts: Counter[tuple[str, str]] = Counter()
    for page_height, lines in pages:
        if not lines:
            continue
        top, bottom = margin_lines(lines, page_height)
        top_key = normalize_furniture(top)
        bottom_key = normalize_furniture(bottom)
        if len(top_key) >= 10:
            counts[("top", top_key)] += 1
        if len(bottom_key) >= 10:
            counts[("bottom", bottom_key)] += 1
    headers = {text for (edge, text), count in counts.items() if edge == "top" and count >= 3}
    footers = {text for (edge, text), count in counts.items() if edge == "bottom" and count >= 3}
    return headers, footers


def margin_lines(lines: list[list[Word]], page_height: float) -> tuple[str, str]:
    index = 1 if is_margin_page_number(lines[0], page_height) else 0
    top = join_words(lines[index]) if index < len(lines) else ""
    bottom = join_words(lines[-1])
    return top, bottom


def is_margin_page_number(line: list[Word], page_height: float) -> bool:
    text = join_words(line).strip()
    y0 = min(word.y0 for word in line)
    return bool(re.fullmatch(r"\d{1,3}", text)) and y0 < page_height * 0.15


def normalize_furniture(text: str) -> str:
    text = re.sub(r"\d+", "", text.lower())
    text = re.sub(r"[^\w\s]+", " ", text, flags=re.UNICODE)
    return re.sub(r"\s+", " ", text).strip()


def page_text(
    lines: list[list[Word]],
    page_height: float,
    headers: set[str],
    footers: set[str],
) -> list[str]:
    lines = drop_margins(lines, page_height, headers, footers)
    if not lines:
        return []
    gutter = detect_gutter(lines)
    return reading_order(lines, gutter)


def drop_margins(
    lines: list[list[Word]],
    page_height: float,
    headers: set[str],
    footers: set[str],
) -> list[list[Word]]:
    if lines and is_margin_page_number(lines[0], page_height):
        lines = lines[1:]
    if lines and normalize_furniture(join_words(lines[0])) in headers:
        lines = lines[1:]
    if lines and normalize_furniture(join_words(lines[-1])) in footers:
        lines = lines[:-1]
    return lines


def detect_gutter(lines: list[list[Word]]) -> Gutter | None:
    """A vertical gap that repeats down the page, splitting two columns.

    A single line with several wide gaps does not form a gutter. A gap
    whose shorter side is a page number or a symbol is ignored.
    """
    min_gap = column_gap_width(lines)
    return detect_overlap_gutter(lines, min_gap) or detect_band_gutter(lines, min_gap)


def column_gap_width(lines: list[list[Word]]) -> float:
    spaces: list[float] = []
    for line in lines:
        ordered = sorted(line, key=lambda word: word.x0)
        for left, right in zip(ordered, ordered[1:]):
            gap = right.x0 - left.x1
            if _MIN_SPACE_GAP <= gap <= _MAX_SPACE_GAP:
                spaces.append(gap)
    if len(spaces) < 3:
        return _MIN_COLUMN_GAP
    return max(_MIN_COLUMN_GAP, 4 * statistics.median(spaces))


def detect_overlap_gutter(lines: list[list[Word]], min_gap: float) -> Gutter | None:
    gap_records: list[tuple[int, float, float]] = []
    ordered_lines = [sorted(line, key=lambda word: word.x0) for line in lines]
    for index, ordered in enumerate(ordered_lines):
        for left, right in zip(ordered, ordered[1:]):
            gap = right.x0 - left.x1
            if gap >= min_gap:
                gap_records.append((index, left.x1, right.x0))
    if not gap_records:
        return None

    points = sorted({lo for _, lo, _ in gap_records} | {hi for _, _, hi in gap_records})
    atomic: list[tuple[float, float, int]] = []
    for start, stop in zip(points, points[1:]):
        if stop <= start:
            continue
        mid = (start + stop) / 2
        count = len({line for line, lo, hi in gap_records if lo < mid < hi})
        atomic.append((start, stop, count))

    runs: list[tuple[int, float, float]] = []
    current: list[float] | None = None
    peak = 0
    for start, stop, count in atomic:
        if count >= _MIN_GUTTER_LINES:
            if current is None:
                current = [count, start, stop]
                peak = count
            else:
                peak = max(peak, count)
                current[0] = peak
                current[2] = stop
        elif current is not None:
            runs.append((int(current[0]), current[1], current[2]))
            current = None
            peak = 0
    if current is not None:
        runs.append((int(current[0]), current[1], current[2]))

    runs.sort(key=lambda run: (run[0], run[2] - run[1]), reverse=True)
    for count, run_lo, run_hi in runs:
        lo, hi = peak_interval(atomic, run_lo, run_hi, count)
        gutter = Gutter(lo, hi, min_gap)
        left_words, right_words = split_words_at_gutter(ordered_lines, gutter)
        if sides_are_columns(left_words, right_words):
            return gutter
    return None


def peak_interval(
    atomic: list[tuple[float, float, int]],
    run_lo: float,
    run_hi: float,
    peak: int,
) -> tuple[float, float]:
    lo = run_lo
    hi = run_hi
    started = False
    for start, stop, count in atomic:
        if start < run_lo or stop > run_hi:
            continue
        if count == peak:
            if not started:
                lo = start
                started = True
            hi = stop
        elif started:
            break
    return lo, hi


def detect_band_gutter(lines: list[list[Word]], min_gap: float) -> Gutter | None:
    boxes = [
        (min(word.x0 for word in line), max(word.x1 for word in line), line)
        for line in lines
        if line
    ]
    if len(boxes) < _MIN_GUTTER_LINES * 2:
        return None

    ends = sorted({x1 for _, x1, _ in boxes})
    starts = sorted({x0 for x0, _, _ in boxes})
    best: tuple[int, float, float] | None = None
    for left_edge in ends:
        for right_edge in starts:
            if right_edge - left_edge < min_gap:
                continue
            left_lines = [line for x0, x1, line in boxes if x1 <= left_edge + 0.5]
            right_lines = [line for x0, x1, line in boxes if x0 >= right_edge - 0.5]
            if len(left_lines) < _MIN_GUTTER_LINES or len(right_lines) < _MIN_GUTTER_LINES:
                continue
            left_words = [word for line in left_lines for word in line]
            right_words = [word for line in right_lines for word in line]
            if not sides_are_columns(left_words, right_words):
                continue
            score = len(left_lines) + len(right_lines)
            if best is None or score > best[0] or (
                score == best[0] and right_edge - left_edge > best[2] - best[1]
            ):
                best = (score, left_edge, right_edge)
    if best is None:
        return None
    return Gutter(best[1], best[2], min_gap)


def split_words_at_gutter(
    ordered_lines: list[list[Word]],
    gutter: Gutter,
) -> tuple[list[Word], list[Word]]:
    left_words: list[Word] = []
    right_words: list[Word] = []
    for ordered in ordered_lines:
        split = split_at_gutter(ordered, gutter)
        if split is None:
            continue
        left, right = split
        left_words.extend(left)
        right_words.extend(right)
    return left_words, right_words


def sides_are_columns(left_words: list[Word], right_words: list[Word]) -> bool:
    if not side_has_words(left_words) or not side_has_words(right_words):
        return False
    left_letters = side_letter_count(left_words)
    right_letters = side_letter_count(right_words)
    shorter = left_words if left_letters <= right_letters else right_words
    return side_has_words(shorter)


def side_has_words(words: list[Word]) -> bool:
    for word in words:
        token = clean_token(word.text)
        if _WORD_TOKEN_RE.search(token) or is_code(token):
            return True
    return False


def side_letter_count(words: list[Word]) -> int:
    return sum(len(_WORD_TOKEN_RE.findall(clean_token(word.text))) for word in words)


def reading_order(lines: list[list[Word]], gutter: Gutter | None) -> list[str]:
    if gutter is None:
        stream: list[str] = []
        for line in lines:
            stream.extend(emit_lines(line))
        return stream

    stream = []
    left_band: list[str] = []
    right_band: list[str] = []

    def flush() -> None:
        stream.extend(left_band)
        stream.extend(right_band)
        left_band.clear()
        right_band.clear()

    for line in lines:
        split = split_at_gutter(line, gutter)
        if split is not None:
            left, right = split
            left_band.extend(emit_lines(left))
            right_band.extend(emit_lines(right))
            continue

        x0 = min(word.x0 for word in line)
        x1 = max(word.x1 for word in line)
        parts = emit_lines(line)
        if not parts:
            continue
        if x1 < gutter.left - 4:
            left_band.extend(parts)
        elif x0 > gutter.right + 4:
            right_band.extend(parts)
        elif x0 < gutter.left and x1 > gutter.right:
            flush()
            stream.extend(parts)
        elif (x0 + x1) / 2 < gutter.mid:
            left_band.extend(parts)
        else:
            right_band.extend(parts)
    flush()
    return stream


def emit_lines(words: list[Word]) -> list[str]:
    return [text for group in split_vertical(words) if (text := join_words(group))]


def split_vertical(words: list[Word]) -> list[list[Word]]:
    """Separate a numerator sitting above a formula baseline."""
    if len(words) < 4:
        return [words]
    if any(_CYRILLIC_WORD_RE.search(clean_token(word.text)) for word in words):
        return [words]
    median_y = statistics.median(word.y0 for word in words)
    raised = [word for word in words if word.y0 < median_y - 2.0]
    lowered = [word for word in words if word.y0 > median_y + 2.0]
    middle = [word for word in words if abs(word.y0 - median_y) <= 2.0]
    groups = [group for group in (raised, middle, lowered) if group]
    if len(groups) < 2 or not middle or any(len(group) > 14 for group in groups):
        return [words]
    return groups


def split_at_gutter(line: list[Word], gutter: Gutter) -> tuple[list[Word], list[Word]] | None:
    ordered = sorted(line, key=lambda word: word.x0)
    best: tuple[float, int] | None = None
    for index, (left, right) in enumerate(zip(ordered, ordered[1:])):
        gap_lo = left.x1
        gap_hi = right.x0
        gap = gap_hi - gap_lo
        if gap < gutter.min_gap:
            continue
        if gap_lo < gutter.right and gap_hi > gutter.left:
            if best is None or gap > best[0]:
                best = (gap, index)
    if best is None:
        return None
    cut = best[1] + 1
    return ordered[:cut], ordered[cut:]


def join_words(words: list[Word]) -> str:
    ordered = sorted(words, key=lambda word: word.x0)
    parts: list[str] = []
    previous: Word | None = None
    for word in ordered:
        token = clean_token(word.text)
        if not token:
            previous = word
            continue
        gap = word.x0 - previous.x1 if previous is not None and parts else None
        if (
            gap is not None
            and gap < 4
            and _BROKEN_WORD_RE.search(parts[-1])
            and token[:1].islower()
        ):
            parts[-1] = parts[-1][:-1] + token
        elif gap is not None and should_glue(parts[-1], token, gap):
            parts[-1] += token
        else:
            parts.append(token)
        previous = word
    line = " ".join(parts)
    line = _LEADERS_RE.sub(" — ", line)
    line = re.sub(r"\s+", " ", line).strip()
    return line


def clean_token(text: str) -> str:
    text = html.unescape(text)
    bullet = bool(re.match(r"[\u2000-\u200b\u00a0]", text))
    text = text.replace("\u00a0", " ").replace("\u2009", " ")
    mapped = []
    for char in text:
        if char in _MATH_GLYPHS:
            mapped.append(_MATH_GLYPHS[char])
        else:
            mapped.append(char)
    text = _CONTROL_RE.sub("", "".join(mapped))
    text = text.strip()
    if bullet and text:
        text = "• " + text.lstrip()
    return text


def should_glue(left: str, right: str, gap: float) -> bool:
    if gap >= 2.5 or gap < -1:
        return False
    left_core = left.rstrip("-")
    right_core = right.rstrip(".,;:!?)]»\"-")
    if not left_core or not right_core:
        return False
    # Single Cyrillic letters set with tracking: Г л а в а. Latin pairs (p R) stay apart.
    if (
        gap < 2.4
        and _ONE_LETTER_RE.fullmatch(left_core)
        and _ONE_LETTER_RE.fullmatch(right_core)
        and (_CYRILLIC_LETTER_RE.search(left_core) or _CYRILLIC_LETTER_RE.search(right_core))
    ):
        return True
    if gap < 1.2 and (
        (left[-1:].isdigit() and _ONE_LETTER_RE.fullmatch(right_core))
        or (_ONE_LETTER_RE.fullmatch(left_core) and right_core[:1].isdigit())
    ):
        return True
    if (
        gap < 2.1
        and _UPPER_RUN_RE.fullmatch(left_core)
        and _UPPER_RUN_RE.fullmatch(right_core)
        and (len(left_core) == 1 or len(right_core) == 1)
    ):
        return True
    # A tight gap is letter-spacing, including after earlier pieces were already joined.
    if gap < 1.6 and _LETTER_WORD_RE.fullmatch(left_core) and _SHORT_PIECE_RE.fullmatch(right_core):
        return True
    return False


def render(lines: list[str]) -> str:
    lines = [line for raw in dehyphenate(lines) if (line := raw.strip())]
    blocks: list[str] = []
    buffer: list[str] = []
    mode = "prose"

    def flush() -> None:
        nonlocal buffer, mode
        if not buffer:
            return
        if mode == "prose":
            blocks.append(" ".join(buffer))
        elif mode == "stack":
            blocks.append(fold_stack(buffer))
        else:
            blocks.append("\n".join(buffer))
        buffer = []

    for line in lines:
        line_mode = block_mode(line)
        if line_mode != "prose":
            if buffer and mode != line_mode:
                flush()
            mode = line_mode
            buffer.append(line)
            continue
        if mode != "prose":
            flush()
        mode = "prose"
        if buffer and starts_new_paragraph(line, buffer):
            flush()
        buffer.append(line)
    flush()
    text = "\n\n".join(blocks).strip()
    return text + ("\n" if text else "")


def dehyphenate(lines: list[str]) -> list[str]:
    if not lines:
        return []
    output = [lines[0]]
    for nxt in lines[1:]:
        prev = output[-1]
        continuation = nxt.lstrip()
        if can_join_hyphen(prev, continuation):
            output[-1] = prev[:-1] + continuation
        else:
            output.append(nxt)
    return output


def can_join_hyphen(prev: str, nxt: str) -> bool:
    if not _BROKEN_WORD_RE.search(prev) or not nxt:
        return False
    if not nxt[0].isalpha() or not nxt[0].islower():
        return False
    if is_code(prev) or is_code(nxt) or is_math(prev):
        return False
    return True


def block_mode(line: str) -> str:
    if is_code(line):
        return "code"
    if is_math(line) or is_table_row(line):
        return "stack"
    return "prose"


def starts_new_paragraph(line: str, paragraph: list[str]) -> bool:
    previous = paragraph[-1]
    if is_heading(line) or is_list_item(line):
        return True
    # A heading may continue onto a lowercase line until the title's sentence ends.
    if any(is_heading(part) for part in paragraph):
        if line[:1].islower() and not ends_block(paragraph[-1]):
            return False
        return True
    if previous.isupper() and not line.isupper() and line[:1].isupper():
        return True
    return ends_block(previous)


def fold_stack(lines: list[str]) -> str:
    pretty = [prettify_math(line) for line in lines]
    if len(pretty) == 3:
        top, middle, bottom = pretty
        if (
            "=" not in top
            and "=" not in bottom
            and middle.count("=") == 1
            and len(top) <= 24
            and len(bottom) <= 24
        ):
            left, right = middle.split("=", 1)
            right = right.strip()
            joiner = " * " if right.startswith("(") else (" " if right else "")
            folded = f"{left.strip()} = {top}/({bottom}){joiner}{right}"
            return re.sub(r"\s+", " ", folded).strip()
    return "\n".join(pretty)


def prettify_math(line: str) -> str:
    line = re.sub(r"\b([A-Za-z])(\d+)\b", r"\1^\2", line)
    line = re.sub(r"\(\s+", "(", line)
    line = re.sub(r"\s+\)", ")", line)
    return line


def is_heading(line: str) -> bool:
    text = line.strip()
    return bool(_HEADING_RE.match(text) or _NUMBERED_HEADING_RE.match(text))


def is_list_item(line: str) -> bool:
    text = line.strip()
    if re.match(r"^\d+\.\d+", text):
        return False
    return bool(_LIST_RE.match(text))


def is_code(line: str) -> bool:
    text = line.strip()
    if _CYRILLIC_WORD_RE.search(text):
        return False
    if text.startswith("#"):
        return True
    if re.match(r"^(?:for|while|if|elif|else|def|import|from|return)\b", text):
        return True
    if re.search(r"\b(?:print|input|float|int|str|range|len|forward|goto|penup|pendown|setpos|circle)\s*\(", text):
        return True
    if re.match(r"^[A-Za-z_]\w*\s*=", text) and re.search(r"[*/%]", text):
        return True
    # A program line that is only a call: fill_cell(), move_left(5), done().
    return bool(re.match(r"^[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)?\(.*\)\s*;?$", text))


def is_math(line: str) -> bool:
    text = line.strip()
    if not text or len(text) > 50 or is_code(text):
        return False
    if _CYRILLIC_WORD_RE.search(text):
        return False
    return bool(re.search(r"\d|[=+^]", text) or re.search(r"(?<!\w)-(?!\w)", text))


def is_table_row(line: str) -> bool:
    text = line.strip()
    if len(text) > 60 or not re.search(r"[A-Za-zА-Яа-яЁё]", text):
        return False
    return bool(re.search(r"\s(?:\+|-|/|\*{1,2}|//|%)$", text))


def ends_block(line: str) -> bool:
    text = line.rstrip()
    if _ABBREVIATION_END_RE.search(text):
        return False
    return bool(_BLOCK_END_RE.search(text))


def parse_args(argv: list[str]) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description="Convert a PDF into plain text for an LLM.")
    parser.add_argument("pdf", help="Path to the PDF.")
    parser.add_argument("-o", "--output", help="Output text file. Defaults to stdout.")
    parser.add_argument("-f", "--first", type=int, help="First page (1-based).")
    parser.add_argument("-l", "--last", type=int, help="Last page (1-based), inclusive.")
    args = parser.parse_args(argv)
    if args.first is not None and args.first < 1:
        parser.error("--first must be at least 1")
    if args.last is not None and args.last < 1:
        parser.error("--last must be at least 1")
    if args.first is not None and args.last is not None and args.last < args.first:
        parser.error("--last must be greater than or equal to --first")
    return args


def main(argv: list[str]) -> int:
    args = parse_args(argv)
    text = convert_pdf(args.pdf, args.first, args.last)
    if args.output:
        with open(args.output, "w", encoding="utf-8") as handle:
            handle.write(text)
        print(f"wrote {len(text)} characters to {args.output}", file=sys.stderr)
    else:
        sys.stdout.write(text)
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
