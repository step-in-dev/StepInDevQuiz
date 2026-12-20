import { describe, expect, it } from 'vitest';
import { findKeyForChar, KEYBOARD_LAYOUTS } from './keyboard-layouts';
import type { TypingLanguage } from './typing-document';

const PRINTABLE: Record<TypingLanguage, string> = {
  en: 'abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 `-=[];\',./\\~!@#$%^&*()_+{}|:"<>?',
  ru: 'йцукенгшщзхъфывапролджэячсмитьбюёЙЦУКЕНГШЩЗХЪФЫВАПРОЛДЖЭЯЧСМИТЬБЮЁ0123456789 !"№;%:?*()_+-=.,/',
  be: 'йцукенгшўзх\'фывапролджэячсмітьбюёІЎЙЦУКЕНГШЎЗХФЫВАПРОЛДЖЭЯЧСМІТЬБЮЁ0123456789 !"№;%:?*()_+-=.,/',
};

describe('keyboard-layouts', () => {
  it('maps every printable RU/EN/BE character to a key and opposite Shift', () => {
    for (const language of ['ru', 'en', 'be'] as const) {
      for (const char of PRINTABLE[language]) {
        const hit = findKeyForChar(language, char);
        expect(hit, `${language} ${char}`).not.toBeNull();
        if (hit?.needsShift) {
          expect(hit.shiftSide === 'left' || hit.shiftSide === 'right').toBe(true);
        }
      }
    }
  });

  it('uses Belarusian і ў and apostrophe on the Windows layout', () => {
    expect(findKeyForChar('be', 'і')?.code).toBe('KeyB');
    expect(findKeyForChar('be', 'ў')?.code).toBe('KeyO');
    expect(findKeyForChar('be', "'")?.code).toBe('BracketRight');
    expect(KEYBOARD_LAYOUTS.be[2]?.some((key) => key.home && key.unshifted === 'а')).toBe(true);
  });

  it('asks for the opposite-hand Shift', () => {
    expect(findKeyForChar('en', 'A')).toEqual({
      code: 'KeyA',
      needsShift: true,
      shiftSide: 'right',
      zone: 'lp',
    });
    expect(findKeyForChar('en', 'P')?.shiftSide).toBe('left');
  });
});
