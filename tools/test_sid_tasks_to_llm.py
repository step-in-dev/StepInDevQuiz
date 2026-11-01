#!/usr/bin/env python3
"""Tests for SidTasks HTML → plain-text conversion."""

from __future__ import annotations

import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

from sid_tasks_to_llm import (
    export_courses,
    html_to_text,
    lesson_numbers,
    render_block,
    task_heading,
)


class TaskHeadingTests(unittest.TestCase):
    def test_strips_leading_zeros_and_prefixes_assignment(self) -> None:
        self.assertEqual(task_heading("01", "Вывод"), "Задание 1. Вывод")
        self.assertEqual(task_heading("02"), "Задание 2")
        self.assertEqual(task_heading("10", "Цикл"), "Задание 10. Цикл")


class HtmlToTextTests(unittest.TestCase):
    def test_python_sample_and_heading(self) -> None:
        title, body = html_to_text(
            """
            <h1>Вывод</h1>
            <p>Функция <code>print</code>.</p>
            [[py:
            print(42)
            ]]
            """
        )
        self.assertEqual(title, "Вывод")
        self.assertIn("Функция print.", body)
        self.assertIn("print(42)", body)
        self.assertNotIn("[[", body)
        self.assertNotIn("<", body)

    def test_p5_sample_drops_size_line(self) -> None:
        _, body = html_to_text(
            """
            <h1>Круг</h1>
            <h2>Образец</h2>
            [[py:p5
            300 300 hide-code
            from p5 import *
            circle(1, 2, 3)
            ]]
            <ul><li>Круг виден.</li></ul>
            """
        )
        self.assertIn("from p5 import *", body)
        self.assertIn("circle(1, 2, 3)", body)
        self.assertNotIn("hide-code", body)
        self.assertNotIn("300 300", body)
        self.assertIn("- Круг виден.", body)

    def test_inline_image_keeps_sentence(self) -> None:
        _, body = html_to_text(
            """
            <h1>Поворот</h1>
            <p>Если направление такое [[image:turtle.png]], то left(90) меняет его.</p>
            """
        )
        self.assertIn(
            "Если направление такое [рисунок: turtle.png], то left(90) меняет его.",
            body,
        )

    def test_microbit_matrix_and_empty_board(self) -> None:
        self.assertEqual(
            render_block("microbit", "90000:00000:00000:00000:00000"),
            "Дисплей:\n90000\n00000\n00000\n00000\n00000",
        )
        self.assertEqual(render_block("microbit", ""), "[плата micro:bit]")
        self.assertEqual(render_block("microbit", "HEART"), "Дисплей: HEART")

    def test_period_code_is_quoted(self) -> None:
        _, body = html_to_text(
            "<h1>Точка</h1><p>Символ <code>.</code>.</p>"
        )
        self.assertIn("Символ «.».", body)
        self.assertNotIn("символ ..", body.lower())

    def test_program_block_placeholder(self) -> None:
        _, body = html_to_text(
            "<h1>Блок</h1><p>Команда:</p>[[program:block.xml 30]]"
        )
        self.assertIn("[программа из блоков]", body)


class ExportCoursesTests(unittest.TestCase):
    def test_writes_course_file_from_mini_tree(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            source = root / "SidTasks"
            output = root / "out"
            course = source / "CoursePython"
            unit = course / "01 Intro"
            task = unit / "01"
            task.mkdir(parents=True)
            (course / "CourseInfo.json").write_text(
                json.dumps({"name": {"ru": "Основы Python"}}),
                encoding="utf-8",
            )
            (unit / "UnitInfo.json").write_text(
                json.dumps(
                    {
                        "name": {"ru": "Ввод/вывод"},
                        "description": {"ru": "Знакомимся с print."},
                    }
                ),
                encoding="utf-8",
            )
            (task / "task-details.json").write_text(
                '{"taskType": "Introduction"}',
                encoding="utf-8",
            )
            (task / "task.ru.html").write_text(
                "<h1>Вывод</h1><p>Текст.</p>[[py:\nprint(1)\n]]",
                encoding="utf-8",
            )
            # CoursePython exports conditions as well as introductions.
            other = unit / "02"
            other.mkdir()
            (other / "task-details.json").write_text(
                '{"taskType": "IoPython"}',
                encoding="utf-8",
            )
            (other / "task.ru.html").write_text(
                "<h1>Задача</h1><p>Условие задачи.</p>",
                encoding="utf-8",
            )
            # Plain-text conditions (no <h1>) still export under the task folder name.
            plain = unit / "03"
            plain.mkdir()
            (plain / "task-details.json").write_text(
                '{"taskType": "IoPython"}',
                encoding="utf-8",
            )
            (plain / "task.ru.html").write_text(
                "Напиши программу для вывода строки «Hello».",
                encoding="utf-8",
            )
            # Checker-only tasks without a Russian statement are skipped.
            bare = unit / "04"
            bare.mkdir()
            (bare / "task-details.json").write_text(
                '{"taskType": "IoPython"}',
                encoding="utf-8",
            )

            # Empty stubs for the other required courses so export_courses can run.
            stub_titles = {
                "CourseTurtlePython": "CourseTurtlePython",
                "CourseBlockly": "CourseBlockly",
                "CourseRobotPython": "CourseRobotPython",
                "CourseMicrobitPython": "Программирование micro:bit на Python",
                "CourseP5": "CourseP5",
            }
            for name in stub_titles:
                stub = source / name
                stub.mkdir()
                (stub / "CourseInfo.json").write_text(
                    json.dumps({"name": {"ru": stub_titles[name]}}),
                    encoding="utf-8",
                )

            written = export_courses(source, output)
            by_name = {course_name: (count, path) for course_name, count, path in written}
            count, path = by_name["CoursePython"]
            self.assertEqual(count, 3)
            text = path.read_text(encoding="utf-8")
            self.assertIn("Основы Python", text)
            self.assertIn("Тексты всех заданий.", text)
            self.assertIn("Урок 1. Ввод/вывод", text)
            self.assertIn("Задание 1. Вывод", text)
            self.assertIn("print(1)", text)
            self.assertIn("Задание 2. Задача", text)
            self.assertIn("Условие задачи.", text)
            self.assertIn("Задание 3", text)
            self.assertIn("Напиши программу для вывода строки «Hello».", text)
            self.assertNotIn("Тема ", text)

            # Colons in course titles are replaced so the path is Windows-safe.
            microbit_path = by_name["CourseMicrobitPython"][1]
            self.assertEqual(
                microbit_path.name,
                "Программирование micro_bit на Python.txt",
            )

            # Courses with no matching tasks still write a header-only file.
            self.assertEqual(by_name["CourseP5"][0], 0)

    def test_lesson_numbers_skip_challenges(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            course = Path(tmp)
            for folder, title in [
                ("06 While2", "Блок «Повторять, пока». Часть 2"),
                ("07 Challenge", "Испытание"),
                ("08 While3", "Блок «Повторять, пока». Часть 3"),
            ]:
                unit = course / folder
                unit.mkdir()
                (unit / "UnitInfo.json").write_text(
                    json.dumps({"name": {"ru": title}}),
                    encoding="utf-8",
                )
            numbers = lesson_numbers(course)
            self.assertEqual(numbers["06 While2"], 6)
            self.assertEqual(numbers["08 While3"], 7)
            self.assertNotIn("07 Challenge", numbers)

    def test_export_numbers_lessons_across_challenges(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            source = root / "SidTasks"
            output = root / "out"
            course = source / "CourseBlockly"
            course.mkdir(parents=True)
            (course / "CourseInfo.json").write_text(
                json.dumps({"name": {"ru": "Визуальное программирование с Дейвом"}}),
                encoding="utf-8",
            )
            for folder, title in [
                ("06 While2", "Пока. Часть 2"),
                ("07 Challenge", "Испытание"),
                ("08 While3", "Пока. Часть 3"),
            ]:
                unit = course / folder
                task = unit / "01"
                task.mkdir(parents=True)
                (unit / "UnitInfo.json").write_text(
                    json.dumps({"name": {"ru": title}}),
                    encoding="utf-8",
                )
                (task / "task-details.json").write_text(
                    '{"taskType": "Introduction"}',
                    encoding="utf-8",
                )
                (task / "task.ru.html").write_text(
                    f"<h1>{title}</h1><p>Текст.</p>",
                    encoding="utf-8",
                )

            for name in [
                "CoursePython",
                "CourseTurtlePython",
                "CourseRobotPython",
                "CourseMicrobitPython",
                "CourseP5",
            ]:
                stub = source / name
                stub.mkdir()
                (stub / "CourseInfo.json").write_text(
                    json.dumps({"name": {"ru": name}}),
                    encoding="utf-8",
                )

            written = export_courses(source, output)
            text = next(path for name, _, path in written if name == "CourseBlockly").read_text(
                encoding="utf-8"
            )
            self.assertIn("Урок 6. Пока. Часть 2", text)
            self.assertIn("Урок 7. Пока. Часть 3", text)
            self.assertNotIn("Испытание", text)
            self.assertNotIn("Урок 8.", text)


if __name__ == "__main__":
    unittest.main()
