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
  return (
    document.across.some((p) => p.answer.includes('Ё')) ||
    document.down.some((p) => p.answer.includes('Ё'))
  );
}

export function normalizeTypedChar(raw: string, foldYoToE = true): string | null {
  const normalized = raw.normalize('NFC');
  if (normalized.length !== 1) {
    return null;
  }

  let ch = normalized.toUpperCase();
  // U+02BC (modifier letter apostrophe) matches \p{L} and must be rejected as a separator.
  if (ch === 'ʼ') {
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
