#!/usr/bin/env python3
"""Convert StepInDev SidTasks statements into plain text for quiz materials.

Reads Russian `task.ru.html` files from selected courses and writes one `.txt`
file per course. CoursePython, CourseMicrobitPython, and CourseP5 export every
task; the other courses export introduction pages only.

    python3 tools/sid_tasks_to_llm.py
    python3 tools/sid_tasks_to_llm.py \\
        --source ~/projects/StepInDev/SidTasks \\
        --output ~/projects/quiz_data/StepInDev
"""

from __future__ import annotations

import argparse
import json
import re
import sys
import textwrap
from html.parser import HTMLParser
from pathlib import Path

COURSES: list[tuple[str, bool]] = [
    ("CoursePython", False),
    ("CourseTurtlePython", True),
    ("CourseBlockly", True),
    ("CourseRobotPython", True),
    ("CourseMicrobitPython", False),
    ("CourseP5", False),
]

BLOCK_RE = re.compile(
    r"\[\[(py:p5|image|program|microbit|py):?(.*?)\]\]",
    re.DOTALL,
)
SIZE_LINE_RE = re.compile(r"\d+\s+\d+(?:\s+hide-code)?")
TAG_LEFTOVER_RE = re.compile(
    r"</?(?:a|b|br|code|div|h1|h2|h3|li|mark|ol|p|pre|span|strong|sub|sup|ul)"
    r"(?:\s|/|>)",
    re.IGNORECASE,
)
LED_RE = re.compile(r"[0-9]{5}")
LEADING_SPACE_RE = re.compile(r"(?m)^ (?! )")
PUNCT_LINE_RE = re.compile(r"^([,.;:])(.*)$")
DEFAULT_PROJECTS = Path(__file__).resolve().parents[2]


def sort_key(name: str) -> tuple[int, str]:
    match = re.match(r"(\d+)", name)
    return (int(match.group(1)) if match else 10**9, name)


def load_json(path: Path) -> dict:
    return json.loads(path.read_text(encoding="utf-8-sig"))


def task_type(task_dir: Path) -> str:
    raw = (task_dir / "task-details.json").read_text(encoding="utf-8-sig")
    match = re.search(r'"taskType"\s*:\s*"([^"]+)"', raw)
    if not match:
        raise ValueError(f"no taskType in {task_dir}")
    return match.group(1)


def cleanup_inline(text: str) -> str:
    return re.sub(r"\s+", " ", text.replace("\xa0", " ")).strip()


def render_block(kind: str, body: str) -> str:
    body = body.replace("\r\n", "\n").replace("\r", "\n")
    if kind in ("py", "py:p5"):
        lines = body.split("\n")
        if lines and not lines[0].strip():
            lines = lines[1:]
        if lines and not lines[-1].strip():
            lines = lines[:-1]
        if kind == "py:p5" and lines and SIZE_LINE_RE.fullmatch(lines[0].strip()):
            lines = lines[1:]
        return textwrap.dedent("\n".join(lines)).strip("\n")
    if kind == "image":
        name = body.strip().split()[0] if body.strip() else "рисунок"
        return f"[рисунок: {name}]"
    if kind == "program":
        return "[программа из блоков]"
    if kind == "microbit":
        token = body.strip()
        if not token:
            return "[плата micro:bit]"
        rows = token.split(":")
        if len(rows) >= 5 and all(LED_RE.fullmatch(row) for row in rows):
            return "Дисплей:\n" + "\n".join(rows)
        return f"Дисплей: {token}"
    return body.strip()


class TaskTextParser(HTMLParser):
    def __init__(self, blocks: list[str]) -> None:
        super().__init__(convert_charrefs=True)
        self.blocks = blocks
        self.parts: list[str] = []
        self.title_parts: list[str] = []
        self.in_title = False
        self.in_pre = False
        self.in_anchor = False
        self.anchor_parts: list[str] = []
        self.anchor_href = ""
        self.in_code = False
        self.code_parts: list[str] = []
        self.lists: list[str] = []
        self.ol_counts: list[int] = []

    def handle_starttag(self, tag: str, attrs) -> None:
        tag = tag.lower()
        attributes = {name.lower(): (value or "") for name, value in attrs}
        if "data-sidblock" in attributes and tag in ("div", "span"):
            block = self.blocks[int(attributes["data-sidblock"])]
            if tag == "div":
                self.parts.append("\n\n" + block + "\n\n")
            else:
                self.parts.append(block)
            return
        if tag == "h1":
            self.in_title = True
            return
        if tag == "code" and not self.in_pre and not self.in_title and not self.in_anchor:
            self.in_code = True
            self.code_parts = []
            return
        if tag in ("h2", "h3", "p", "pre", "ul", "ol", "mark"):
            self.parts.append("\n\n")
        if tag == "pre":
            self.in_pre = True
        if tag == "br":
            self.parts.append("\n")
        if tag == "ul":
            self.lists.append("ul")
        if tag == "ol":
            self.lists.append("ol")
            self.ol_counts.append(0)
        if tag == "li":
            if self.lists and self.lists[-1] == "ol":
                self.ol_counts[-1] += 1
                self.parts.append(f"\n{self.ol_counts[-1]}. ")
            else:
                self.parts.append("\n- ")
        if tag == "a":
            self.in_anchor = True
            self.anchor_parts = []
            self.anchor_href = attributes.get("href") or ""

    def handle_endtag(self, tag: str) -> None:
        tag = tag.lower()
        if tag == "h1":
            self.in_title = False
            return
        if tag == "code" and self.in_code:
            self.in_code = False
            text = cleanup_inline("".join(self.code_parts))
            if text == ".":
                text = "«.»"
            self.parts.append(text)
            return
        if tag == "pre":
            self.in_pre = False
            self.parts.append("\n\n")
        if tag in ("h2", "h3", "p", "ul", "ol", "mark"):
            self.parts.append("\n\n")
        if tag == "ul" and self.lists:
            self.lists.pop()
        if tag == "ol" and self.lists:
            self.lists.pop()
            if self.ol_counts:
                self.ol_counts.pop()
        if tag == "a" and self.in_anchor:
            self.in_anchor = False
            label = cleanup_inline("".join(self.anchor_parts))
            if self.anchor_href:
                self.parts.append(f"{label} ({self.anchor_href})")
            else:
                self.parts.append(label)

    def handle_data(self, data: str) -> None:
        if self.in_title:
            self.title_parts.append(data)
            return
        if self.in_anchor:
            self.anchor_parts.append(data)
            return
        if self.in_code:
            self.code_parts.append(data)
            return
        if self.in_pre:
            self.parts.append(data)
            return
        self.parts.append(re.sub(r"\s+", " ", data))

    def result(self) -> tuple[str, str]:
        title = cleanup_inline("".join(self.title_parts))
        body = finish_text("".join(self.parts))
        return title, body


def finish_text(text: str) -> str:
    text = text.replace("\xa0", " ")
    text = "\n".join(line.rstrip() for line in text.split("\n"))
    text = LEADING_SPACE_RE.sub("", text)
    text = re.sub(r"\n{3,}", "\n\n", text).strip()
    joined: list[str] = []
    for line in text.split("\n"):
        match = PUNCT_LINE_RE.match(line)
        if match and joined and joined[-1] != "":
            joined[-1] = joined[-1] + match.group(1) + match.group(2).lstrip()
            continue
        joined.append(line)
    text = "\n".join(joined)
    return re.sub(r"\n{3,}", "\n\n", text).strip()


def html_to_text(source: str) -> tuple[str, str]:
    blocks: list[str] = []

    def replace(match: re.Match[str]) -> str:
        kind = match.group(1)
        blocks.append(render_block(kind, match.group(2)))
        tag = "span" if kind == "image" else "div"
        return f'<{tag} data-sidblock="{len(blocks) - 1}"></{tag}>'

    prepared = BLOCK_RE.sub(replace, source)
    parser = TaskTextParser(blocks)
    parser.feed(prepared)
    parser.close()
    return parser.result()


def is_challenge_unit(unit_name: str, unit_info: dict) -> bool:
    if "challenge" in unit_name.lower():
        return True
    name = (unit_info.get("name") or {}).get("ru", "")
    return isinstance(name, str) and name.strip().lower() == "испытание"


def folder_number(unit_name: str) -> int | None:
    match = re.match(r"(\d+)", unit_name)
    return int(match.group(1)) if match else None


def task_heading(task_name: str, title: str = "") -> str:
    """Format ``01`` / ``01. Вывод`` as «Задание 1» / «Задание 1. Вывод»."""
    number = folder_number(task_name)
    if number is None:
        return f"{task_name}. {title}" if title else task_name
    if title:
        return f"Задание {number}. {title}"
    return f"Задание {number}"


def lesson_numbers(course_dir: Path) -> dict[str, int]:
    """Map unit folder names to Урок numbers.

    Challenge units are omitted. Other units keep their folder number minus
    how many Challenge units come before them, so ``06 While2`` / ``07 Challenge``
    / ``08 While3`` become Урок 6 and Урок 7.
    """
    units: list[tuple[str, dict]] = []
    for unit_name in sorted((p.name for p in course_dir.iterdir()), key=sort_key):
        unit_dir = course_dir / unit_name
        info_path = unit_dir / "UnitInfo.json"
        if not unit_dir.is_dir() or not info_path.exists():
            continue
        units.append((unit_name, load_json(info_path)))

    numbers: dict[str, int] = {}
    challenges_before = 0
    for unit_name, info in units:
        if is_challenge_unit(unit_name, info):
            challenges_before += 1
            continue
        number = folder_number(unit_name)
        if number is None:
            continue
        numbers[unit_name] = number - challenges_before
    return numbers


def selected_tasks(
    course_dir: Path,
    introductions_only: bool,
) -> list[tuple[str, dict, list[tuple[str, Path]]]]:
    units: list[tuple[str, dict, list[tuple[str, Path]]]] = []
    for unit_name in sorted((p.name for p in course_dir.iterdir()), key=sort_key):
        unit_dir = course_dir / unit_name
        info_path = unit_dir / "UnitInfo.json"
        if not unit_dir.is_dir() or not info_path.exists():
            continue
        info = load_json(info_path)
        if is_challenge_unit(unit_name, info):
            continue
        tasks: list[tuple[str, Path]] = []
        for task_name in sorted((p.name for p in unit_dir.iterdir()), key=sort_key):
            task_dir = unit_dir / task_name
            if not task_dir.is_dir() or not (task_dir / "task-details.json").exists():
                continue
            if introductions_only and task_type(task_dir) != "Introduction":
                continue
            statement = task_dir / "task.ru.html"
            if not statement.exists():
                # Some practice tasks are checker-only and have no statement.
                if task_type(task_dir) == "Introduction":
                    raise FileNotFoundError(statement)
                continue
            tasks.append((task_name, statement))
        if tasks:
            units.append((unit_name, info, tasks))
    return units


def render_course(course_dir: Path, introductions_only: bool) -> tuple[str, int]:
    info = load_json(course_dir / "CourseInfo.json")
    title = info["name"]["ru"].strip()
    subtitle = "Вводные тексты к урокам." if introductions_only else "Тексты всех заданий."
    chunks = [title, subtitle, ""]
    count = 0
    lessons = lesson_numbers(course_dir)
    for unit_name, unit_info, tasks in selected_tasks(course_dir, introductions_only):
        unit_title = unit_info["name"]["ru"].strip()
        description = (unit_info.get("description") or {}).get("ru", "")
        description = cleanup_inline(description) if isinstance(description, str) else ""
        chunks.append(f"Урок {lessons[unit_name]}. {unit_title}")
        if description:
            chunks.append(description)
        chunks.append("")
        for task_name, statement_path in tasks:
            source = statement_path.read_text(encoding="utf-8-sig")
            task_title, body = html_to_text(source)
            # Introductions use <h1>; many practice conditions are plain text only.
            if task_title:
                chunks.append(task_heading(task_name, task_title))
            elif body:
                chunks.append(task_heading(task_name))
            else:
                raise ValueError(f"missing title in {statement_path}")
            chunks.append("")
            if body:
                chunks.append(body)
                chunks.append("")
            count += 1
            leftover = TAG_LEFTOVER_RE.search(body)
            if leftover or "[[" in body or "hide-code" in body:
                detail = leftover.group(0) if leftover else ("[[" if "[[" in body else "hide-code")
                raise ValueError(f"markup left in {statement_path}: {detail}")
        chunks.append("")
    text = re.sub(r"\n{3,}", "\n\n", "\n".join(chunks)).strip() + "\n"
    return text, count


def export_courses(source: Path, output: Path) -> list[tuple[str, int, Path]]:
    if not source.is_dir():
        raise FileNotFoundError(f"SidTasks folder not found: {source}")
    output.mkdir(parents=True, exist_ok=True)
    written: list[tuple[str, int, Path]] = []
    for course_name, introductions_only in COURSES:
        course_dir = source / course_name
        if not course_dir.is_dir():
            raise FileNotFoundError(f"course folder not found: {course_dir}")
        text, count = render_course(course_dir, introductions_only)
        info = load_json(course_dir / "CourseInfo.json")
        filename = info["name"]["ru"].strip().replace(":", "_") + ".txt"
        path = output / filename
        path.write_text(text, encoding="utf-8")
        written.append((course_name, count, path))
    return written


def parse_args(argv: list[str]) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Convert SidTasks Russian statements into plain text for quiz materials.",
    )
    parser.add_argument(
        "--source",
        type=Path,
        default=DEFAULT_PROJECTS / "StepInDev" / "SidTasks",
        help="Path to SidTasks (default: sibling StepInDev/SidTasks).",
    )
    parser.add_argument(
        "--output",
        type=Path,
        default=DEFAULT_PROJECTS / "quiz_data" / "StepInDev",
        help="Output folder (default: sibling quiz_data/StepInDev).",
    )
    return parser.parse_args(argv)


def main(argv: list[str]) -> int:
    args = parse_args(argv)
    written = export_courses(args.source.resolve(), args.output.resolve())
    total = 0
    for course_name, count, path in written:
        total += count
        print(f"{count:3}  {path}", file=sys.stderr)
    print(f"wrote {total} tasks into {args.output.resolve()}", file=sys.stderr)
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
