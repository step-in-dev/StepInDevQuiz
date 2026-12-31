// @vitest-environment node
import { describe, expect, it } from 'vitest';
import { parseCrosswordDocument } from './crossword-document';

const valid = {
  id: 'cat',
  title: 'Кот',
  rows: 1,
  columns: 3,
  across: [{ number: 1, row: 0, column: 0, answer: 'КОТ', clue: 'животное' }],
  down: [],
};

describe('parseCrosswordDocument', () => {
  it('accepts a student crossword payload', () => {
    expect(parseCrosswordDocument(valid).across[0]?.answer).toBe('КОТ');
  });

  it('rejects a payload without words', () => {
    expect(() => parseCrosswordDocument({ ...valid, across: [], down: [] })).toThrow(
      'Нужно хотя бы одно слово.',
    );
  });

  it('rejects a non-object', () => {
    expect(() => parseCrosswordDocument(null)).toThrow('Документ кроссворда должен быть объектом.');
  });
});
