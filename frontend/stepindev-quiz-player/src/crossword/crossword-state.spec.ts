import { afterEach, describe, expect, it } from 'vitest';
import type { CrosswordDocument } from './crossword-document';
import {
  activeWord,
  backspace,
  check,
  clearPlay,
  clearStoredLetters,
  clickCell,
  createCrosswordState,
  hint,
  isComplete,
  lettersStorageKey,
  moveArrow,
  nextIncompleteWord,
  nextWord,
  persistLetters,
  readStoredLetters,
  selectWord,
  snapshotLetters,
  toggleDirection,
  typeLetter,
  wordSolved,
} from './crossword-state';
import { normalizeTypedChar } from './crossword-text';

const cat: CrosswordDocument = {
  id: 'cat',
  title: 'Кот',
  rows: 1,
  columns: 3,
  across: [{ number: 1, row: 0, column: 0, answer: 'КОТ', clue: 'животное' }],
  down: [],
};

const hyphen: CrosswordDocument = {
  id: 'hyphen',
  title: 'Дефис',
  rows: 1,
  columns: 3,
  across: [{ number: 1, row: 0, column: 0, answer: 'А-Б', clue: 'диапазон' }],
  down: [],
};

const crossing: CrosswordDocument = {
  id: 'crossing',
  title: 'Пересечение',
  rows: 3,
  columns: 3,
  across: [{ number: 1, row: 0, column: 0, answer: 'КОТ', clue: 'животное' }],
  down: [{ number: 2, row: 0, column: 2, answer: 'ТОК', clue: 'электричество' }],
};

afterEach(() => {
  sessionStorage.clear();
});

describe('normalizeTypedChar', () => {
  it('folds Ё to Е only when enabled and folds Spanish accented vowels', () => {
    expect(normalizeTypedChar('ё')).toBe('Е');
    expect(normalizeTypedChar('Ё', true)).toBe('Е');
    expect(normalizeTypedChar('ё', false)).toBe('Ё');
    expect(normalizeTypedChar('к')).toBe('К');
    expect(normalizeTypedChar('á')).toBe('A');
    expect(normalizeTypedChar('é')).toBe('E');
    expect(normalizeTypedChar('í')).toBe('I');
    expect(normalizeTypedChar('ó')).toBe('O');
    expect(normalizeTypedChar('ú')).toBe('U');
    expect(normalizeTypedChar('ü')).toBe('U');
    expect(normalizeTypedChar('ñ')).toBe('Ñ');
    expect(normalizeTypedChar('і')).toBe('І');
    expect(normalizeTypedChar('ў')).toBe('Ў');
    expect(normalizeTypedChar('ї')).toBe('Ї');
    expect(normalizeTypedChar('є')).toBe('Є');
    expect(normalizeTypedChar('ґ')).toBe('Ґ');
    expect(normalizeTypedChar('n\u0303')).toBe('Ñ');
    expect(normalizeTypedChar('o\u0301')).toBe('O');
  });

  it('allows ASCII digits and rejects separators and punctuation', () => {
    expect(normalizeTypedChar('7')).toBe('7');
    expect(normalizeTypedChar('-')).toBeNull();
    expect(normalizeTypedChar("'")).toBeNull();
    expect(normalizeTypedChar('’')).toBeNull();
    expect(normalizeTypedChar('ʼ')).toBeNull();
    expect(normalizeTypedChar('.')).toBeNull();
  });
});

describe('crossword state', () => {
  it('pre-fills hyphen cells and skips them when typing and deleting', () => {
    let state = createCrosswordState(hyphen);
    expect(state.letters[0]).toEqual(['', '-', '']);
    expect(state.cells[0]![1]!.fixed).toBe(true);

    state = typeLetter(state, 'а');
    expect(state.letters[0]![0]).toBe('А');
    expect(state.cursor).toEqual({ row: 0, column: 2 });

    state = typeLetter(state, 'б');
    expect(state.letters[0]).toEqual(['А', '-', 'Б']);
    expect(state.cursor).toEqual({ row: 0, column: 2 });

    state = backspace(state);
    expect(state.letters[0]).toEqual(['А', '-', '']);
    expect(state.cursor).toEqual({ row: 0, column: 2 });

    state = backspace(state);
    expect(state.letters[0]).toEqual(['', '-', '']);
    expect(state.cursor).toEqual({ row: 0, column: 0 });
  });

  it('toggles direction at an intersection on click and Space', () => {
    let state = createCrosswordState(crossing);
    expect(state.direction).toBe('across');
    state = clickCell(state, 0, 2);
    expect(state.direction).toBe('across');
    state = clickCell(state, 0, 2);
    expect(state.direction).toBe('down');
    state = toggleDirection(state);
    expect(state.direction).toBe('across');
  });

  it('moves with arrows and Tab between incomplete words', () => {
    let state = createCrosswordState(crossing);
    state = moveArrow(state, 'ArrowRight');
    expect(state.cursor).toEqual({ row: 0, column: 1 });
    state = moveArrow(state, 'ArrowRight');
    expect(state.cursor).toEqual({ row: 0, column: 2 });
    state = moveArrow(state, 'ArrowDown');
    expect(state.cursor).toEqual({ row: 1, column: 2 });
    expect(state.direction).toBe('down');

    state = selectWord(state, 'across', 1);
    expect(state.cursor).toEqual({ row: 0, column: 0 });
    state = nextIncompleteWord(state, false);
    expect(activeWord(state)?.key).toBe('down:2');
  });

  it('checks cells without erasing, hints the focused cell, and clear resets storage', () => {
    let state = createCrosswordState(cat);
    state = typeLetter(state, 'К');
    state = typeLetter(state, 'А');
    state = typeLetter(state, 'Т');
    state = check(state);
    expect(state.marks[0]).toEqual(['correct', 'wrong', 'correct']);
    expect(state.letters[0]).toEqual(['К', 'А', 'Т']);

    state = clickCell(state, 0, 1);
    state = typeLetter(state, 'О');
    expect(state.marks[0]![1]).toBeNull();
    expect(state.letters[0]![1]).toBe('О');

    state = clickCell(state, 0, 1);
    state = typeLetter(state, 'Ы');
    state = clickCell(state, 0, 1);
    state = hint(state);
    expect(state.letters[0]![1]).toBe('О');
    expect(state.hinted[0]![1]).toBe(true);
    expect(state.marks[0]![1]).toBe('correct');

    persistLetters(state);
    expect(sessionStorage.getItem(lettersStorageKey(cat.id))).toContain('К');
    expect(localStorage.getItem(lettersStorageKey(cat.id))).toBeNull();

    state = clearPlay(state);
    expect(state.letters[0]).toEqual(['', '', '']);
    expect(state.marks[0]).toEqual([null, null, null]);
    clearStoredLetters(cat.id);
    expect(sessionStorage.getItem(lettersStorageKey(cat.id))).toBeNull();
  });

  it('restores typed letters from sessionStorage', () => {
    let state = createCrosswordState(cat);
    state = typeLetter(state, 'К');
    state = typeLetter(state, 'О');
    persistLetters(state);

    const restored = createCrosswordState(cat, readStoredLetters(cat));
    expect(restored.letters[0]).toEqual(['К', 'О', '']);
    expect(snapshotLetters(restored)).toEqual({ '0,0': 'К', '0,1': 'О' });
  });

  it('restores letters after a clue-only change and drops them when the grid changes', () => {
    let state = createCrosswordState(cat);
    state = typeLetter(state, 'К');
    persistLetters(state);

    const clueOnly: CrosswordDocument = {
      ...cat,
      across: [{ ...cat.across[0]!, clue: 'домашнее животное' }],
    };
    expect(createCrosswordState(clueOnly, readStoredLetters(clueOnly)).letters[0]![0]).toBe('К');

    const rebuilt: CrosswordDocument = {
      ...cat,
      across: [{ number: 1, row: 0, column: 0, answer: 'ТОК', clue: 'электричество' }],
    };
    expect(createCrosswordState(rebuilt, readStoredLetters(rebuilt)).letters[0]![0]).toBe('');
  });

  it('ignores letters stored without a layout fingerprint', () => {
    sessionStorage.setItem(lettersStorageKey(cat.id), JSON.stringify({ '0,0': 'К' }));
    expect(readStoredLetters(cat)).toEqual({});
  });

  it('marks a word solved only when every letter matches', () => {
    let state = createCrosswordState(cat);
    state = typeLetter(state, 'К');
    state = typeLetter(state, 'О');
    expect(wordSolved(state, activeWord(state)!)).toBe(false);
    state = typeLetter(state, 'Т');
    expect(wordSolved(state, activeWord(state)!)).toBe(true);
    expect(isComplete(state)).toBe(true);
  });

  it('selects the first empty cell of a clue', () => {
    let state = createCrosswordState(cat);
    state = typeLetter(state, 'К');
    state = selectWord(state, 'across', 1);
    expect(state.cursor).toEqual({ row: 0, column: 1 });
  });

  it('moves the cursor off a hyphen cell on click', () => {
    const trailing: CrosswordDocument = {
      id: 'trailing-hyphen',
      title: 'Тире',
      rows: 1,
      columns: 2,
      across: [{ number: 1, row: 0, column: 0, answer: 'А-', clue: 'диапазон' }],
      down: [],
    };
    let state = createCrosswordState(trailing);
    state = clickCell(state, 0, 1);
    expect(state.cursor).toEqual({ row: 0, column: 0 });
    state = typeLetter(state, 'а');
    expect(state.letters[0]).toEqual(['А', '-']);
  });

  it('handles Belarusian apostrophe and strict Ё vs Е', () => {
    const belarusian: CrosswordDocument = {
      id: 'be',
      title: 'Беларускі',
      rows: 5,
      columns: 9,
      across: [{ number: 1, row: 0, column: 0, answer: "КАМП'ЮТАР", clue: 'прылада' }],
      down: [{ number: 2, row: 0, column: 1, answer: "АБ'ЁМ", clue: 'велічыня' }],
    };
    let state = createCrosswordState(belarusian);
    expect(state.foldYoToE).toBe(false);
    expect(state.letters[0]![4]).toBe("'");
    expect(state.letters[2]![1]).toBe("'");

    for (const ch of ['к', 'а', 'м', 'п', 'ю', 'т', 'а', 'р']) {
      state = typeLetter(state, ch);
    }
    expect(state.letters[0]).toEqual(['К', 'А', 'М', 'П', "'", 'Ю', 'Т', 'А', 'Р']);

    state = selectWord(state, 'down', 2);
    state = typeLetter(state, 'б');
    state = typeLetter(state, 'е');
    state = typeLetter(state, 'м');
    state = check(state);
    expect(state.letters[2]![1]).toBe("'");
    expect(state.marks[3]![1]).toBe('wrong');

    state = clickCell(state, 3, 1);
    state = typeLetter(state, 'ё');
    state = check(state);
    expect(state.marks[3]![1]).toBe('correct');
    expect(isComplete(state)).toBe(true);

    persistLetters(state);
    const restored = createCrosswordState(belarusian, readStoredLetters(belarusian));
    expect(restored.letters[3]![1]).toBe('Ё');
    expect(isComplete(restored)).toBe(true);
  });

  it('folds typed Ё to Е when crossword has no Ё', () => {
    const russianNoYo: CrosswordDocument = {
      id: 'ru-no-yo',
      title: 'Елка',
      rows: 1,
      columns: 4,
      across: [{ number: 1, row: 0, column: 0, answer: 'ЕЛКА', clue: 'дерево' }],
      down: [],
    };
    let state = createCrosswordState(russianNoYo);
    expect(state.foldYoToE).toBe(true);
    state = typeLetter(state, 'ё');
    state = typeLetter(state, 'л');
    state = typeLetter(state, 'к');
    state = typeLetter(state, 'а');
    state = check(state);
    expect(state.marks[0]).toEqual(['correct', 'correct', 'correct', 'correct']);
    expect(isComplete(state)).toBe(true);
  });

  it('folds Spanish vowel accents and keeps Ñ distinct', () => {
    const spanish: CrosswordDocument = {
      id: 'es',
      title: 'Español',
      rows: 1,
      columns: 6,
      across: [{ number: 1, row: 0, column: 0, answer: 'DISEÑO', clue: 'plan visual' }],
      down: [],
    };
    let state = createCrosswordState(spanish);
    for (const ch of ['d', 'i', 's', 'e', 'n', 'ó']) {
      state = typeLetter(state, ch);
    }
    state = check(state);
    expect(state.letters[0]).toEqual(['D', 'I', 'S', 'E', 'N', 'O']);
    expect(state.marks[0]).toEqual([
      'correct',
      'correct',
      'correct',
      'correct',
      'wrong',
      'correct',
    ]);

    state = clickCell(state, 0, 4);
    state = typeLetter(state, 'ñ');
    state = check(state);
    expect(state.marks[0]![4]).toBe('correct');
    expect(isComplete(state)).toBe(true);
  });

  it('banner navigation walks every word including filled ones', () => {
    let state = createCrosswordState(crossing);
    state = typeLetter(state, 'К');
    state = typeLetter(state, 'О');
    state = typeLetter(state, 'Т');
    expect(activeWord(state)?.key).toBe('across:1');
    state = nextWord(state, false);
    expect(activeWord(state)?.key).toBe('down:2');
    state = nextWord(state, false);
    expect(activeWord(state)?.key).toBe('across:1');
  });
});
