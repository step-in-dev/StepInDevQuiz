import { layoutProducesChar } from './keyboard-layouts';
import type { TypingLanguage } from './typing-document';

const LANGUAGES: readonly TypingLanguage[] = ['ru', 'en', 'be'];
const LATIN_LETTER = /^[a-z]$/i;
const CYRILLIC_LETTER = /^[а-яёіў]$/i;
const RU_ONLY_LETTER = /^[ищъ]$/i;
const BE_ONLY_LETTER = /^[іў]$/i;

const CROSS_SCRIPT_CODES: ReadonlySet<string> = new Set([
  'Backquote',
  'BracketLeft',
  'BracketRight',
  'Semicolon',
  'Quote',
  'Comma',
  'Period',
]);

export function isWrongLayout(code: string, pressedKey: string, target: TypingLanguage): boolean {
  if (pressedKey.length !== 1) {
    return false;
  }

  if (isWrongScriptChar(pressedKey, target)) {
    return true;
  }

  if (!CROSS_SCRIPT_CODES.has(code) || layoutProducesChar(target, code, pressedKey)) {
    return false;
  }

  return LANGUAGES.some(
    (language) => language !== target && layoutProducesChar(language, code, pressedKey),
  );
}

export function isTargetLayoutEvidence(pressedKey: string, target: TypingLanguage): boolean {
  if (pressedKey.length !== 1) {
    return false;
  }
  if (target === 'en') {
    return LATIN_LETTER.test(pressedKey);
  }
  if (!CYRILLIC_LETTER.test(pressedKey)) {
    return false;
  }
  return target === 'be' ? !RU_ONLY_LETTER.test(pressedKey) : !BE_ONLY_LETTER.test(pressedKey);
}

export function layoutBannerText(target: TypingLanguage): string {
  return `Похоже, включена другая раскладка — переключите на ${target.toUpperCase()}`;
}

function isWrongScriptChar(char: string, target: TypingLanguage): boolean {
  if (target === 'en') {
    return CYRILLIC_LETTER.test(char);
  }
  if (LATIN_LETTER.test(char)) {
    return true;
  }
  return target === 'be' ? RU_ONLY_LETTER.test(char) : BE_ONLY_LETTER.test(char);
}
