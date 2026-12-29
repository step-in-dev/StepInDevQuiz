import type { CrosswordDocument } from './crossword-document';

const SPANISH_VOWEL_FOLDS: Readonly<Record<string, string>> = {
  Á: 'A',
  É: 'E',
  Í: 'I',
  Ó: 'O',
  Ú: 'U',
  Ü: 'U',
};

export function isFixedSeparator(ch: string): boolean {
  return ch === '-' || ch === "'";
}

export function hasDistinctYo(document: CrosswordDocument): boolean {
  for (const placement of document.across) {
    if (placement.answer.includes('Ё')) {
      return true;
    }
  }
  for (const placement of document.down) {
    if (placement.answer.includes('Ё')) {
      return true;
    }
  }
  return false;
}

export function normalizeTypedChar(raw: string, foldYoToE = true): string | null {
  if (raw.length !== 1) {
    return null;
  }

  let ch = raw.toUpperCase();
  if (ch === '–' || ch === '—') {
    ch = '-';
  } else if (ch === '’' || ch === 'ʼ' || ch === '‘') {
    ch = "'";
  }

  if (isFixedSeparator(ch)) {
    return null;
  }

  if (foldYoToE && ch === 'Ё') {
    ch = 'Е';
  }

  ch = SPANISH_VOWEL_FOLDS[ch] ?? ch;

  if (/^\p{L}$/u.test(ch) || /^[0-9]$/.test(ch)) {
    return ch;
  }

  return null;
}
