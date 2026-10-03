#!/usr/bin/env python3
"""Reading-order tests for pdf_to_llm, using constructed word boxes."""

from __future__ import annotations

import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

from pdf_to_llm import Word, detect_gutter, page_text, reading_order, render


def word(x0: float, y0: float, text: str, width: float | None = None) -> Word:
    span = 4.0 * max(len(text), 1) if width is None else width
    return Word(x0, y0, x0 + span, y0 + 8, text)


def line_at(y: float, x0: float, text: str, gap: float = 4.0) -> list[Word]:
    words: list[Word] = []
    x = x0
    for token in text.split():
        item = word(x, y, token)
        words.append(item)
        x = item.x1 + gap
    return words


class GutterTests(unittest.TestCase):
    def test_sidebar_reads_left_paragraph_before_right(self) -> None:
        lines = [
            line_at(10, 50, "Тип bool назван в честь английско-")
            + line_at(12, 230, "В классе изучались понятия"),
            line_at(22, 50, "го математика и логика Буля")
            + line_at(24, 230, "высказывание и условие исполнителя"),
            line_at(34, 50, "занимавшегося в веке вопросами")
            + line_at(36, 230, "которое может соблюдаться или нет"),
            line_at(46, 50, "математической логики очень давно")
            + line_at(48, 230, "ложным либо истинным для него"),
        ]
        text = render(page_text(lines, 600, set(), set()))
        self.assertIn("английского", text)
        self.assertLess(text.index("английского"), text.index("изучались"))
        self.assertLess(text.index("Буля"), text.index("высказывание"))
        self.assertNotIn("английско- В", text)

    def test_staggered_columns_read_left_then_right(self) -> None:
        lines = [
            line_at(10, 50, "Левая колонка первая строка текста"),
            line_at(15, 250, "Правая колонка первая строка текста"),
            line_at(26, 50, "Левая колонка вторая строка текста"),
            line_at(31, 250, "Правая колонка вторая строка текста"),
            line_at(42, 50, "Левая колонка третья строка текста"),
            line_at(47, 250, "Правая колонка третья строка текста"),
            line_at(58, 50, "Левая колонка четвёртая строка текста"),
            line_at(63, 250, "Правая колонка четвёртая строка текста"),
        ]
        text = render(reading_order(lines, detect_gutter(lines)))
        self.assertLess(text.index("четвёртая"), text.index("Правая колонка первая"))
        self.assertLess(text.index("Левая колонка первая"), text.index("Правая колонка первая"))

    def test_heading_stays_between_column_bands(self) -> None:
        lines = [
            line_at(10, 50, "Верх слева один абзац текста")
            + line_at(12, 250, "Верх справа один абзац текста"),
            line_at(22, 50, "Верх слева два абзаца текста")
            + line_at(24, 250, "Верх справа два абзаца текста"),
            line_at(34, 50, "Верх слева три абзаца текста")
            + line_at(36, 250, "Верх справа три абзаца текста"),
            line_at(46, 50, "Верх слева четыре абзаца текста")
            + line_at(48, 250, "Верх справа четыре абзаца текста"),
            line_at(70, 50, "Полный заголовок раздела посреди этой учебной страницы книги"),
            line_at(90, 50, "Низ слева один абзац текста")
            + line_at(92, 250, "Низ справа один абзац текста"),
            line_at(102, 50, "Низ слева два абзаца текста")
            + line_at(104, 250, "Низ справа два абзаца текста"),
            line_at(114, 50, "Низ слева три абзаца текста")
            + line_at(116, 250, "Низ справа три абзаца текста"),
            line_at(126, 50, "Низ слева четыре абзаца текста")
            + line_at(128, 250, "Низ справа четыре абзаца текста"),
        ]
        ordered = reading_order(lines, detect_gutter(lines))
        joined = "\n".join(ordered)
        self.assertLess(joined.index("Верх слева четыре"), joined.index("Верх справа один"))
        self.assertLess(joined.index("Верх справа четыре"), joined.index("Полный заголовок"))
        self.assertLess(joined.index("Полный заголовок"), joined.index("Низ слева один"))
        self.assertLess(joined.index("Низ слева четыре"), joined.index("Низ справа один"))

    def test_horizontal_list_stays_on_one_line(self) -> None:
        items = (
            line_at(40, 50, "1. Грузовик", gap=25)
            + line_at(40, 160, "2. Робот", gap=25)
            + line_at(40, 250, "3. Чебурашка", gap=25)
            + line_at(40, 370, "4. Бабочка", gap=25)
        )
        lines = [
            line_at(10, 50, "Напишите программу для создания изображения по образцу"),
            line_at(22, 50, "Подпишите рисунок и раскрасьте картинку по своему вкусу"),
            line_at(34, 50, "Для построения используйте встроенную функцию из примера"),
            items,
            line_at(52, 50, "Сохраните файл с рисунком в папку с упражнениями класса"),
        ]
        self.assertIsNone(detect_gutter(lines))
        ordered = reading_order(lines, None)
        self.assertTrue(any("Грузовик" in row and "Бабочка" in row for row in ordered))

    def test_contents_entries_stay_on_one_line(self) -> None:
        lines = [
            line_at(10, 50, "Алгоритм и конструкции") + [word(400, 10, "8")],
            line_at(22, 50, "Графические возможности") + [word(400, 22, "14")],
            line_at(34, 50, "Простые составные условия") + [word(400, 34, "20")],
            line_at(46, 50, "Оператор ветвления языка") + [word(400, 46, "25")],
            line_at(58, 50, "Оператор цикла в программе") + [word(400, 58, "32")],
            line_at(70, 50, "Работа с графикой на экране") + [word(400, 70, "38")],
        ]
        self.assertIsNone(detect_gutter(lines))
        ordered = reading_order(lines, None)
        self.assertTrue(any("Алгоритм" in row and "8" in row for row in ordered))
        self.assertFalse(all(row.strip().isdigit() for row in ordered[-6:]))

    def test_ordinary_word_spaces_are_not_a_gutter(self) -> None:
        lines = [
            line_at(10, 50, "Программирование это искусство создания программ"),
            line_at(22, 50, "Алгоритм конечная последовательность точных действий"),
            line_at(34, 50, "Исполнитель выполняет команды записанные человеком"),
            line_at(46, 50, "Программа алгоритм на языке программирования Python"),
            line_at(58, 50, "Следование ветвление и повторение базовые конструкции"),
        ]
        self.assertIsNone(detect_gutter(lines))
        ordered = reading_order(lines, detect_gutter(lines))
        self.assertEqual(len(ordered), 5)
        self.assertTrue(ordered[0].startswith("Программирование"))


if __name__ == "__main__":
    unittest.main()
