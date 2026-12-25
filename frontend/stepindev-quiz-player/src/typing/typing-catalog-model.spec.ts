import { describe, expect, it } from 'vitest';
import { groupCatalogSections, SECTION_ZONES } from './typing-catalog-model';
import {
  categoryLabel,
  parseTypingCatalogDocument,
  parseTypingTextDocument,
} from './typing-document';

describe('typing-catalog-model touch_typing support', () => {
  it('places touch_typing right after custom and before warmup', () => {
    const doc = parseTypingCatalogDocument({
      code: 'ABCDEF',
      enabledLanguages: ['ru'],
      items: [
        {
          id: 'ru-warmup-01',
          title: 'Перемена в школе',
          language: 'ru',
          category: 'warmup',
          charCount: 130,
          isBuiltIn: true,
        },
        {
          id: 'ru-touch-01',
          title: 'Домашний ряд: а о в л',
          language: 'ru',
          category: 'touch_typing',
          charCount: 96,
          isBuiltIn: true,
        },
        {
          id: 'custom-1',
          title: 'Свой текст',
          language: 'ru',
          category: null,
          charCount: 100,
          isBuiltIn: false,
        },
      ],
    });

    const sections = groupCatalogSections(doc.items);
    expect(sections.map((section) => [section.key, section.title])).toEqual([
      ['custom', 'От учителя'],
      ['touch_typing', 'Десять пальцев'],
      ['warmup', 'Разминка'],
    ]);
    expect(SECTION_ZONES.touch_typing).toBe('zone-lm');
    expect(categoryLabel('touch_typing')).toBe('Десять пальцев');
  });

  it('parses touch_typing on single typing text documents', () => {
    const doc = parseTypingTextDocument({
      id: 'ru-touch-01',
      title: 'Домашний ряд: а о в л',
      language: 'ru',
      category: 'touch_typing',
      body: 'аа оо вал вол лава',
      isBuiltIn: true,
    });
    expect(doc.category).toBe('touch_typing');
  });
});
