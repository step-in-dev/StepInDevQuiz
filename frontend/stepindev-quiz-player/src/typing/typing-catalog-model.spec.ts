import { describe, expect, it } from 'vitest';
import { sectionsForLanguage, sectionZoneClass } from './typing-catalog-model';
import { parseTypingCatalogDocument, parseTypingTextDocument } from './typing-document';

describe('typing-catalog-model backend-driven sections', () => {
  it('parses arbitrary section keys and titles and preserves backend order', () => {
    const doc = parseTypingCatalogDocument({
      code: 'ABCDEF',
      enabledLanguages: ['ru', 'be'],
      sections: [
        {
          key: 'custom',
          title: 'От учителя',
          language: 'ru',
          items: [{ id: 'custom-1', title: 'Свой текст', charCount: 100 }],
        },
        {
          key: 'code_drills',
          title: 'Тренажёр кода',
          language: 'ru',
          items: [{ id: 'ru-code-01', title: 'Цикл for', charCount: 96 }],
        },
        {
          key: 'empty_section',
          title: 'Пустой раздел',
          language: 'ru',
          items: [],
        },
        {
          key: 'poetry',
          title: 'Вершы',
          language: 'be',
          items: [{ id: 'be-poetry-01', title: 'Мой край', charCount: 130 }],
        },
      ],
    });

    const ruSections = sectionsForLanguage(doc, 'ru');
    expect(ruSections.map((section) => [section.key, section.title])).toEqual([
      ['custom', 'От учителя'],
      ['code_drills', 'Тренажёр кода'],
    ]);

    const beSections = sectionsForLanguage(doc, 'be');
    expect(beSections.map((section) => [section.key, section.title])).toEqual([
      ['poetry', 'Вершы'],
    ]);
  });

  it('assigns zone-lr to custom and cycles built-in finger-zone classes', () => {
    expect(sectionZoneClass({ key: 'custom' }, 0)).toBe('zone-lr');
    expect(sectionZoneClass({ key: 'first' }, 0)).toBe('zone-lm');
    expect(sectionZoneClass({ key: 'second' }, 1)).toBe('zone-lp');
    expect(sectionZoneClass({ key: 'third' }, 2)).toBe('zone-li');
    expect(sectionZoneClass({ key: 'fourth' }, 3)).toBe('zone-ri');
    expect(sectionZoneClass({ key: 'fifth' }, 4)).toBe('zone-rr');
    expect(sectionZoneClass({ key: 'sixth' }, 5)).toBe('zone-lm');
  });

  it('parses typing text documents without a category field and ignores extra fields', () => {
    const doc = parseTypingTextDocument({
      id: 'ru-drill-01',
      title: 'Домашний ряд: а о в л',
      language: 'ru',
      body: 'аа оо вал вол лава',
      isBuiltIn: true,
      extraServerField: 'ignored',
    });

    expect(doc).toEqual({
      id: 'ru-drill-01',
      title: 'Домашний ряд: а о в л',
      language: 'ru',
      body: 'аа оо вал вол лава',
      isBuiltIn: true,
    });
  });
});
