import { sessionStore, storageGet, storageRemove, storageSet } from '../storage';
import type {
  CrosswordDirection,
  CrosswordDocument,
  CrosswordPlacement,
} from './crossword-document';
import { hasDistinctYo, isFixedSeparator, normalizeTypedChar } from './crossword-text';

export { normalizeTypedChar } from './crossword-text';

interface GridCell {
  row: number;
  column: number;
  answer: string;
  fixed: boolean;
  number: number | null;
  acrossNumber: number | null;
  downNumber: number | null;
}

export interface CrosswordWord {
  key: string;
  number: number;
  direction: CrosswordDirection;
  clue: string;
  answer: string;
  cells: Array<{ row: number; column: number }>;
}

type CellMark = 'correct' | 'wrong' | null;

interface CrosswordCursor {
  row: number;
  column: number;
}

export interface CrosswordPlayState {
  document: CrosswordDocument;
  cells: (GridCell | null)[][];
  words: CrosswordWord[];
  letters: string[][];
  hinted: boolean[][];
  marks: CellMark[][];
  cursor: CrosswordCursor;
  direction: CrosswordDirection;
  foldYoToE: boolean;
}

export function lettersStorageKey(id: string): string {
  return `stepindev-crossword:${id}`;
}

function layoutFingerprint(document: CrosswordDocument): string {
  const encode = (placement: CrosswordPlacement, direction: string): string =>
    `${direction}:${placement.number}:${placement.row}:${placement.column}:${placement.answer}`;

  return [
    `${document.rows}x${document.columns}`,
    ...document.across.map((placement) => encode(placement, 'A')),
    ...document.down.map((placement) => encode(placement, 'D')),
  ].join('|');
}

export function createCrosswordState(
  document: CrosswordDocument,
  storedLetters?: Readonly<Record<string, string>>,
): CrosswordPlayState {
  const cells = createEmptyGrid<GridCell | null>(document.rows, document.columns, null);
  const words: CrosswordWord[] = [];

  for (const placement of document.across) {
    words.push(placeWord(cells, document, placement, 'across'));
  }

  for (const placement of document.down) {
    words.push(placeWord(cells, document, placement, 'down'));
  }

  if (words.length === 0) {
    throw new Error('Нужно хотя бы одно слово.');
  }

  const foldYoToE = !hasDistinctYo(document);
  const letters = createEmptyGrid(document.rows, document.columns, '');
  const hinted = createEmptyGrid(document.rows, document.columns, false);
  const marks = createEmptyGrid<CellMark>(document.rows, document.columns, null);
  fillFixedSeparators(cells, letters);

  if (storedLetters) {
    applyStoredLetters(cells, letters, storedLetters, foldYoToE);
  }

  const start = firstEditableCell(words, cells) ?? firstLetterCell(cells);
  if (!start) {
    throw new Error('В кроссворде нет клеток для ввода.');
  }

  const startCell = cells[start.row]![start.column]!;
  const direction: CrosswordDirection = startCell.acrossNumber !== null ? 'across' : 'down';

  return {
    document,
    cells,
    words,
    letters,
    hinted,
    marks,
    cursor: start,
    direction,
    foldYoToE,
  };
}

export function snapshotLetters(state: CrosswordPlayState): Record<string, string> {
  const stored: Record<string, string> = {};
  for (const row of state.cells) {
    for (const cell of row) {
      if (!cell || cell.fixed) {
        continue;
      }

      const letter = state.letters[cell.row]![cell.column]!;
      if (letter.length > 0) {
        stored[cellKey(cell.row, cell.column)] = letter;
      }
    }
  }

  return stored;
}

export function readStoredLetters(
  document: CrosswordDocument,
  storage: Storage | null = sessionStore(),
): Record<string, string> {
  const raw = storageGet(lettersStorageKey(document.id), storage);
  if (!raw) {
    return {};
  }

  try {
    const parsed: unknown = JSON.parse(raw);
    if (!parsed || typeof parsed !== 'object' || Array.isArray(parsed)) {
      return {};
    }

    const record = parsed as Record<string, unknown>;
    if (
      typeof record.layout !== 'string' ||
      record.letters == null ||
      typeof record.letters !== 'object' ||
      Array.isArray(record.letters)
    ) {
      return {};
    }

    if (record.layout !== layoutFingerprint(document)) {
      return {};
    }

    const foldYoToE = !hasDistinctYo(document);
    const stored: Record<string, string> = {};
    for (const [key, value] of Object.entries(record.letters as Record<string, unknown>)) {
      if (typeof value === 'string' && value.length === 1) {
        const normalized = normalizeTypedChar(value, foldYoToE);
        if (normalized) {
          stored[key] = normalized;
        }
      }
    }

    return stored;
  } catch {
    return {};
  }
}

export function persistLetters(
  state: CrosswordPlayState,
  storage: Storage | null = sessionStore(),
): void {
  storageSet(
    lettersStorageKey(state.document.id),
    JSON.stringify({
      layout: layoutFingerprint(state.document),
      letters: snapshotLetters(state),
    }),
    storage,
  );
}

export function clearStoredLetters(id: string, storage: Storage | null = sessionStore()): void {
  storageRemove(lettersStorageKey(id), storage);
}

export function activeWord(state: CrosswordPlayState): CrosswordWord | null {
  const cell = state.cells[state.cursor.row]?.[state.cursor.column];
  if (!cell) {
    return null;
  }

  const number = state.direction === 'across' ? cell.acrossNumber : cell.downNumber;
  if (number === null) {
    return null;
  }

  return wordByKey(state, wordKey(state.direction, number));
}

export function wordSolved(state: CrosswordPlayState, word: CrosswordWord): boolean {
  return word.cells.every(
    ({ row, column }) => state.letters[row]![column] === wordLetter(word, row, column),
  );
}

function wordFilled(state: CrosswordPlayState, word: CrosswordWord): boolean {
  return word.cells.every(({ row, column }) => {
    const cell = state.cells[row]![column]!;
    return cell.fixed || state.letters[row]![column]!.length > 0;
  });
}

function solvedCount(state: CrosswordPlayState): { solved: number; total: number } {
  let solved = 0;
  for (const word of state.words) {
    if (wordSolved(state, word)) {
      solved += 1;
    }
  }

  return { solved, total: state.words.length };
}

export function isComplete(state: CrosswordPlayState): boolean {
  const { solved, total } = solvedCount(state);
  return total > 0 && solved === total;
}

export function typeLetter(state: CrosswordPlayState, raw: string): CrosswordPlayState {
  const typed = normalizeTypedChar(raw, state.foldYoToE);
  if (!typed) {
    return state;
  }

  const next = cloneState(state);
  const cursor = skipFixedForward(next, next.cursor);
  const cell = next.cells[cursor.row]?.[cursor.column];
  if (!cell || cell.fixed) {
    return state;
  }

  next.letters[cursor.row]![cursor.column] = typed;
  next.marks[cursor.row]![cursor.column] = null;
  next.hinted[cursor.row]![cursor.column] = false;
  next.cursor = advanceInWord(next, cursor) ?? cursor;
  return next;
}

export function backspace(state: CrosswordPlayState): CrosswordPlayState {
  const next = cloneState(state);
  const cursor = skipFixedBackward(next, next.cursor);
  const cell = next.cells[cursor.row]?.[cursor.column];
  if (!cell || cell.fixed) {
    return state;
  }

  if (next.letters[cursor.row]![cursor.column]!.length > 0) {
    next.letters[cursor.row]![cursor.column] = '';
    next.marks[cursor.row]![cursor.column] = null;
    next.hinted[cursor.row]![cursor.column] = false;
    next.cursor = cursor;
    return next;
  }

  const previous = previousEditableInWord(next, cursor);
  if (!previous) {
    next.cursor = cursor;
    return next;
  }

  next.letters[previous.row]![previous.column] = '';
  next.marks[previous.row]![previous.column] = null;
  next.hinted[previous.row]![previous.column] = false;
  next.cursor = previous;
  return next;
}

export function toggleDirection(state: CrosswordPlayState): CrosswordPlayState {
  const cell = state.cells[state.cursor.row]?.[state.cursor.column];
  if (!cell || cell.acrossNumber === null || cell.downNumber === null) {
    return state;
  }

  return { ...state, direction: state.direction === 'across' ? 'down' : 'across' };
}

export function clickCell(
  state: CrosswordPlayState,
  row: number,
  column: number,
): CrosswordPlayState {
  const cell = state.cells[row]?.[column];
  if (!cell) {
    return state;
  }

  if (cell.fixed) {
    const direction: CrosswordDirection =
      (state.direction === 'across' && cell.acrossNumber !== null) ||
      (state.direction === 'down' && cell.downNumber !== null)
        ? state.direction
        : cell.acrossNumber !== null
          ? 'across'
          : 'down';
    const word = wordAt(state, { row, column }, direction);
    const cursor = word
      ? (firstEmptyEditable(state, word) ?? firstEditableInWord(state, word) ?? state.cursor)
      : state.cursor;
    return { ...state, cursor, direction };
  }

  if (state.cursor.row === row && state.cursor.column === column) {
    return toggleDirection(state);
  }

  const keepDirection =
    (state.direction === 'across' && cell.acrossNumber !== null) ||
    (state.direction === 'down' && cell.downNumber !== null);
  const direction: CrosswordDirection = keepDirection
    ? state.direction
    : cell.acrossNumber !== null
      ? 'across'
      : 'down';

  return { ...state, cursor: { row, column }, direction };
}

export function selectWord(
  state: CrosswordPlayState,
  direction: CrosswordDirection,
  number: number,
): CrosswordPlayState {
  const word = wordByKey(state, wordKey(direction, number));
  if (!word) {
    return state;
  }

  const cursor =
    firstEmptyEditable(state, word) ?? firstEditableInWord(state, word) ?? state.cursor;
  return { ...state, cursor, direction };
}

export function moveArrow(
  state: CrosswordPlayState,
  key: 'ArrowLeft' | 'ArrowRight' | 'ArrowUp' | 'ArrowDown',
): CrosswordPlayState {
  const delta =
    key === 'ArrowLeft'
      ? { row: 0, column: -1 }
      : key === 'ArrowRight'
        ? { row: 0, column: 1 }
        : key === 'ArrowUp'
          ? { row: -1, column: 0 }
          : { row: 1, column: 0 };

  let row = state.cursor.row + delta.row;
  let column = state.cursor.column + delta.column;
  while (row >= 0 && row < state.document.rows && column >= 0 && column < state.document.columns) {
    const cell = state.cells[row]![column];
    if (cell && !cell.fixed) {
      const direction = directionForMove(cell, key);
      return { ...state, cursor: { row, column }, direction };
    }

    row += delta.row;
    column += delta.column;
  }

  return state;
}

export function nextWord(state: CrosswordPlayState, reverse = false): CrosswordPlayState {
  const current = activeWord(state);
  const ordered = reverse ? [...state.words].reverse() : state.words;
  if (ordered.length === 0) {
    return state;
  }

  const start = current ? ordered.findIndex((word) => word.key === current.key) : -1;
  const word = ordered[(start + 1 + ordered.length) % ordered.length]!;
  return selectWord(state, word.direction, word.number);
}

export function nextIncompleteWord(state: CrosswordPlayState, reverse = false): CrosswordPlayState {
  const current = activeWord(state);
  const ordered = reverse ? [...state.words].reverse() : state.words;
  const start = current ? ordered.findIndex((word) => word.key === current.key) : -1;
  const length = ordered.length;
  for (let offset = 1; offset <= length; offset += 1) {
    const word = ordered[(start + offset + length) % length]!;
    if (!wordFilled(state, word) || offset === length) {
      return selectWord(state, word.direction, word.number);
    }
  }

  return state;
}

export function check(state: CrosswordPlayState): CrosswordPlayState {
  const next = cloneState(state);
  for (const row of next.cells) {
    for (const cell of row) {
      if (!cell || cell.fixed) {
        continue;
      }

      const typed = next.letters[cell.row]![cell.column]!;
      if (typed.length === 0) {
        next.marks[cell.row]![cell.column] = null;
      } else if (typed === cell.answer) {
        next.marks[cell.row]![cell.column] = 'correct';
      } else {
        next.marks[cell.row]![cell.column] = 'wrong';
      }
    }
  }

  return next;
}

export function hint(state: CrosswordPlayState): CrosswordPlayState {
  const next = cloneState(state);
  const cursor = skipFixedForward(next, next.cursor);
  const cell = next.cells[cursor.row]?.[cursor.column];
  if (!cell || cell.fixed) {
    return state;
  }

  next.letters[cursor.row]![cursor.column] = cell.answer;
  next.hinted[cursor.row]![cursor.column] = true;
  next.marks[cursor.row]![cursor.column] = 'correct';
  next.cursor = advanceInWord(next, cursor) ?? cursor;
  return next;
}

export function clearPlay(state: CrosswordPlayState): CrosswordPlayState {
  return createCrosswordState(state.document);
}

export function directionLabel(direction: CrosswordDirection): string {
  return direction === 'across' ? 'по горизонтали' : 'по вертикали';
}

function placeWord(
  cells: (GridCell | null)[][],
  document: CrosswordDocument,
  placement: CrosswordPlacement,
  direction: CrosswordDirection,
): CrosswordWord {
  const wordCells: Array<{ row: number; column: number }> = [];
  for (let index = 0; index < placement.answer.length; index += 1) {
    const row = direction === 'across' ? placement.row : placement.row + index;
    const column = direction === 'across' ? placement.column + index : placement.column;
    if (row < 0 || row >= document.rows || column < 0 || column >= document.columns) {
      throw new Error(`Слово «${placement.answer}» выходит за пределы сетки.`);
    }

    const letter = placement.answer[index]!;
    const existing = cells[row]![column];
    if (existing && existing.answer !== letter) {
      throw new Error(
        `На пересечении не совпадают буквы (строка ${row + 1}, столбец ${column + 1}).`,
      );
    }

    const cell: GridCell = existing
      ? { ...existing }
      : {
          row,
          column,
          answer: letter,
          fixed: isFixedSeparator(letter),
          number: null,
          acrossNumber: null,
          downNumber: null,
        };

    if (index === 0) {
      cell.number = placement.number;
    }

    if (direction === 'across') {
      cell.acrossNumber = placement.number;
    } else {
      cell.downNumber = placement.number;
    }

    cells[row]![column] = cell;
    wordCells.push({ row, column });
  }

  return {
    key: wordKey(direction, placement.number),
    number: placement.number,
    direction,
    clue: placement.clue,
    answer: placement.answer,
    cells: wordCells,
  };
}

function fillFixedSeparators(cells: (GridCell | null)[][], letters: string[][]): void {
  for (const row of cells) {
    for (const cell of row) {
      if (cell?.fixed) {
        letters[cell.row]![cell.column] = cell.answer;
      }
    }
  }
}

function applyStoredLetters(
  cells: (GridCell | null)[][],
  letters: string[][],
  stored: Readonly<Record<string, string>>,
  foldYoToE: boolean,
): void {
  for (const [key, value] of Object.entries(stored)) {
    const parsed = parseCellKey(key);
    if (!parsed) {
      continue;
    }

    const cell = cells[parsed.row]?.[parsed.column];
    if (!cell || cell.fixed) {
      continue;
    }

    const normalized = normalizeTypedChar(value, foldYoToE);
    if (normalized) {
      letters[parsed.row]![parsed.column] = normalized;
    }
  }
}

function firstEditableCell(
  words: CrosswordWord[],
  cells: (GridCell | null)[][],
): CrosswordCursor | null {
  for (const word of words) {
    for (const position of word.cells) {
      const cell = cells[position.row]![position.column]!;
      if (!cell.fixed) {
        return position;
      }
    }
  }

  return null;
}

function firstLetterCell(cells: (GridCell | null)[][]): CrosswordCursor | null {
  for (const row of cells) {
    for (const cell of row) {
      if (cell && !cell.fixed) {
        return { row: cell.row, column: cell.column };
      }
    }
  }

  return null;
}

function skipFixedForward(state: CrosswordPlayState, cursor: CrosswordCursor): CrosswordCursor {
  const cell = state.cells[cursor.row]?.[cursor.column];
  if (cell && !cell.fixed) {
    return cursor;
  }

  return advanceInWord(state, cursor) ?? previousEditableInWord(state, cursor) ?? cursor;
}

function skipFixedBackward(state: CrosswordPlayState, cursor: CrosswordCursor): CrosswordCursor {
  const cell = state.cells[cursor.row]?.[cursor.column];
  if (cell && !cell.fixed) {
    return cursor;
  }

  return previousEditableInWord(state, cursor) ?? cursor;
}

function advanceInWord(state: CrosswordPlayState, cursor: CrosswordCursor): CrosswordCursor | null {
  const word = wordAt(state, cursor, state.direction);
  if (!word) {
    return null;
  }

  const index = word.cells.findIndex(
    (cell) => cell.row === cursor.row && cell.column === cursor.column,
  );
  for (let next = index + 1; next < word.cells.length; next += 1) {
    const position = word.cells[next]!;
    if (!state.cells[position.row]![position.column]!.fixed) {
      return position;
    }
  }

  return null;
}

function previousEditableInWord(
  state: CrosswordPlayState,
  cursor: CrosswordCursor,
): CrosswordCursor | null {
  const word = wordAt(state, cursor, state.direction);
  if (!word) {
    return null;
  }

  const index = word.cells.findIndex(
    (cell) => cell.row === cursor.row && cell.column === cursor.column,
  );
  for (let previous = index - 1; previous >= 0; previous -= 1) {
    const position = word.cells[previous]!;
    if (!state.cells[position.row]![position.column]!.fixed) {
      return position;
    }
  }

  return null;
}

function firstEmptyEditable(
  state: CrosswordPlayState,
  word: CrosswordWord,
): CrosswordCursor | null {
  for (const position of word.cells) {
    const cell = state.cells[position.row]![position.column]!;
    if (!cell.fixed && state.letters[position.row]![position.column]!.length === 0) {
      return position;
    }
  }

  return null;
}

function firstEditableInWord(
  state: CrosswordPlayState,
  word: CrosswordWord,
): CrosswordCursor | null {
  for (const position of word.cells) {
    if (!state.cells[position.row]![position.column]!.fixed) {
      return position;
    }
  }

  return null;
}

function wordAt(
  state: CrosswordPlayState,
  cursor: CrosswordCursor,
  direction: CrosswordDirection,
): CrosswordWord | null {
  const cell = state.cells[cursor.row]?.[cursor.column];
  if (!cell) {
    return null;
  }

  const number = direction === 'across' ? cell.acrossNumber : cell.downNumber;
  if (number === null) {
    return null;
  }

  return wordByKey(state, wordKey(direction, number));
}

function wordByKey(state: CrosswordPlayState, key: string): CrosswordWord | null {
  return state.words.find((word) => word.key === key) ?? null;
}

function wordKey(direction: CrosswordDirection, number: number): string {
  return `${direction}:${number}`;
}

function wordLetter(word: CrosswordWord, row: number, column: number): string {
  const index = word.cells.findIndex((cell) => cell.row === row && cell.column === column);
  return word.answer[index] ?? '';
}

function directionForMove(
  cell: GridCell,
  key: 'ArrowLeft' | 'ArrowRight' | 'ArrowUp' | 'ArrowDown',
): CrosswordDirection {
  if (key === 'ArrowLeft' || key === 'ArrowRight') {
    return cell.acrossNumber !== null ? 'across' : 'down';
  }

  return cell.downNumber !== null ? 'down' : 'across';
}

function cellKey(row: number, column: number): string {
  return `${row},${column}`;
}

function parseCellKey(key: string): CrosswordCursor | null {
  const match = /^(\d+),(\d+)$/.exec(key);
  if (!match) {
    return null;
  }

  return { row: Number(match[1]), column: Number(match[2]) };
}

function createEmptyGrid<T>(rows: number, columns: number, value: T): T[][] {
  return Array.from({ length: rows }, () => Array.from({ length: columns }, () => value));
}

function cloneState(state: CrosswordPlayState): CrosswordPlayState {
  return {
    ...state,
    letters: state.letters.map((row) => [...row]),
    hinted: state.hinted.map((row) => [...row]),
    marks: state.marks.map((row) => [...row]),
    cursor: { ...state.cursor },
  };
}
