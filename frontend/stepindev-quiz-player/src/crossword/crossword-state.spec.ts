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
  normalizeTypedChar,
  persistLetters,
  readStoredLetters,
  selectWord,
  snapshotLetters,
  toggleDirection,
  typeLetter,
  wordSolved,
} from './crossword-state';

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
  it('maps Ё to Е and uppercases Russian letters', () => {
    expect(normalizeTypedChar('ё')).toBe('Е');
    expect(normalizeTypedChar('Ё')).toBe('Е');
    expect(normalizeTypedChar('к')).toBe('К');
  });

  it('allows ASCII digits and rejects hyphen and punctuation', () => {
    expect(normalizeTypedChar('7')).toBe('7');
    expect(normalizeTypedChar('-')).toBeNull();
    expect(normalizeTypedChar('.')).toBeNull();
  });
});

describe('crossword state', () => {
  it('pre-fills hyphen cells and skips them when typing and deleting', () => {
    let state = createCrosswordState(hyphen);
    expect(state.letters[0]).toEqual(['', '-', '']);
    expect(state.cells[0]![1]!.hyphen).toBe(true);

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
