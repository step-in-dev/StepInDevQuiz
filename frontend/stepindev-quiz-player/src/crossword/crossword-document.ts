import { crosswordMaxGridSize, crosswordMaxWords } from '../attempt-limits';

export type CrosswordDirection = 'across' | 'down';

export interface CrosswordPlacement {
  number: number;
  row: number;
  column: number;
  answer: string;
  clue: string;
}

export interface CrosswordDocument {
  id: string;
  title: string;
  rows: number;
  columns: number;
  across: CrosswordPlacement[];
  down: CrosswordPlacement[];
}

export function parseCrosswordDocument(value: unknown): CrosswordDocument {
  if (!isRecord(value)) {
    throw new Error('Документ кроссворда должен быть объектом.');
  }

  if (typeof value.id !== 'string' || value.id.length === 0) {
    throw new Error('Нужен идентификатор кроссворда.');
  }

  if (typeof value.title !== 'string' || value.title.length === 0) {
    throw new Error('Нужно название кроссворда.');
  }

  const rows = asPositiveInt(value.rows, 'Число строк');
  const columns = asPositiveInt(value.columns, 'Число столбцов');
  if (rows > crosswordMaxGridSize || columns > crosswordMaxGridSize) {
    throw new Error(`Размер сетки — от 1 до ${crosswordMaxGridSize}.`);
  }

  const across = parsePlacements(value.across, 'across');
  const down = parsePlacements(value.down, 'down');
  if (across.length + down.length === 0) {
    throw new Error('Нужно хотя бы одно слово.');
  }

  if (across.length + down.length > crosswordMaxWords) {
    throw new Error(`Слишком много слов — максимум ${crosswordMaxWords}.`);
  }

  return {
    id: value.id,
    title: value.title,
    rows,
    columns,
    across,
    down,
  };
}

function parsePlacements(value: unknown, label: string): CrosswordPlacement[] {
  if (!Array.isArray(value)) {
    throw new Error(`Список слов (${label}) должен быть массивом.`);
  }

  return value.map((item, index) => parsePlacement(item, label, index));
}

function parsePlacement(value: unknown, label: string, index: number): CrosswordPlacement {
  if (!isRecord(value)) {
    throw new Error(`Слово ${label} ${index + 1} должно быть объектом.`);
  }

  const number = asPositiveInt(value.number, `Номер слова ${label} ${index + 1}`);
  const row = asNonNegativeInt(value.row, `Строка слова ${label} ${index + 1}`);
  const column = asNonNegativeInt(value.column, `Столбец слова ${label} ${index + 1}`);
  if (typeof value.answer !== 'string' || value.answer.length === 0) {
    throw new Error(`У слова ${label} ${index + 1} пустой ответ.`);
  }

  if (typeof value.clue !== 'string' || value.clue.trim().length === 0) {
    throw new Error(`У слова ${label} ${index + 1} пустое описание.`);
  }

  return {
    number,
    row,
    column,
    answer: value.answer,
    clue: value.clue,
  };
}

function asPositiveInt(value: unknown, label: string): number {
  if (typeof value !== 'number' || !Number.isInteger(value) || value < 1) {
    throw new Error(`${label} должно быть целым числом больше нуля.`);
  }

  return value;
}

function asNonNegativeInt(value: unknown, label: string): number {
  if (typeof value !== 'number' || !Number.isInteger(value) || value < 0) {
    throw new Error(`${label} должно быть целым числом не меньше нуля.`);
  }

  return value;
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}
