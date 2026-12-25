import { describe, expect, it } from 'vitest';
import { sectionsForLanguage, sectionsWithZones } from './typing-catalog-model';
import {
  parseTypingCatalogDocument,
  parseTypingTextDocument,
  type StudentTypingCatalogSection,
} from './typing-document';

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

  it('assigns zone-lr to custom without advancing the built-in palette cycle', () => {
    const makeSection = (key: string): StudentTypingCatalogSection => ({
      key,
      title: key,
      language: 'ru',
      items: [{ id: `${key}-1`, title: 'Текст', charCount: 10 }],
    });

    const result = sectionsWithZones([
      makeSection('custom'),
      makeSection('first'),
      makeSection('second'),
      makeSection('custom'),
      makeSection('third'),
      makeSection('fourth'),
      makeSection('fifth'),
      makeSection('sixth'),
    ]);

    expect(result.map(({ section, zoneClass }) => [section.key, zoneClass])).toEqual([
      ['custom', 'zone-lr'],
      ['first', 'zone-lm'],
      ['second', 'zone-lp'],
      ['custom', 'zone-lr'],
      ['third', 'zone-li'],
      ['fourth', 'zone-ri'],
      ['fifth', 'zone-rr'],
      ['sixth', 'zone-lm'],
    ]);
  });

  it('parses typing text documents without a category field and ignores extra fields', () => {
    const doc = parseTypingTextDocument({
      id: 'ru-drill-01',
      title: 'а, о, в, л — исходная позиция',
      language: 'ru',
      body: 'аа оо вал вол лава',
      isBuiltIn: true,
      extraServerField: 'ignored',
    });

    expect(doc).toEqual({
      id: 'ru-drill-01',
      title: 'а, о, в, л — исходная позиция',
      language: 'ru',
      body: 'аа оо вал вол лава',
      isBuiltIn: true,
    });
  });

  it('rejects malformed catalog sections', () => {
    const base = { code: 'ABCDEF', enabledLanguages: ['ru'] };

    expect(() => parseTypingCatalogDocument({ ...base, sections: [null] })).toThrow(
      'Раздел каталога должен быть объектом.',
    );
    expect(() =>
      parseTypingCatalogDocument({
        ...base,
        sections: [{ key: 'k', title: 'T', language: 'ru', items: null }],
      }),
    ).toThrow('В разделе каталога нет списка текстов.');
    expect(() =>
      parseTypingCatalogDocument({
        ...base,
        sections: [{ key: '', title: 'T', language: 'ru', items: [] }],
      }),
    ).toThrow('Нужен ключ раздела каталога.');
    expect(() =>
      parseTypingCatalogDocument({
        ...base,
        sections: [{ key: 'k', title: '', language: 'ru', items: [] }],
      }),
    ).toThrow('Нужно название раздела каталога.');
    expect(() =>
      parseTypingCatalogDocument({
        ...base,
        sections: [{ key: 'k', title: 'T', language: 'de', items: [] }],
      }),
    ).toThrow('Некорректный язык текста.');
    expect(() =>
      parseTypingCatalogDocument({
        ...base,
        sections: [
          { key: 'k', title: 'T', language: 'ru', items: [{ id: '1', title: 'A', charCount: -1 }] },
        ],
      }),
    ).toThrow('Нужна длина текста.');
  });
});
