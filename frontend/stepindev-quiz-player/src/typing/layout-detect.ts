import { findKeyForChar, layoutProducesChar } from './keyboard-layouts';
import type { TypingLanguage } from './typing-document';

const LANGUAGES: readonly TypingLanguage[] = ['ru', 'en', 'be'];

export function detectWrongLayout(
  code: string,
  pressedKey: string,
  expectedChar: string,
  target: TypingLanguage,
): TypingLanguage | null {
  if (code.length === 0 || pressedKey.length !== 1 || expectedChar.length === 0) {
    return null;
  }

  const expectedHit = findKeyForChar(target, expectedChar);
  if (!expectedHit || expectedHit.code !== code) {
    return null;
  }

  if (pressedKey.toLowerCase() === expectedChar.toLowerCase()) {
    return null;
  }

  for (const language of LANGUAGES) {
    if (language === target) {
      continue;
    }
    if (layoutProducesChar(language, code, pressedKey)) {
      return language;
    }
  }

  return null;
}

export function layoutBannerText(suspected: TypingLanguage, target: TypingLanguage): string {
  return `Похоже, включена раскладка ${suspected.toUpperCase()} — переключите на ${target.toUpperCase()} (Alt+Shift / Win+Space)`;
}
