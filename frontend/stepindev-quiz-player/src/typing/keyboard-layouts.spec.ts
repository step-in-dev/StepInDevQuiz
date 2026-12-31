// @vitest-environment node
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

  it('aligns every ANSI row to 60 quarter-units with Shift on the bottom letter row', () => {
    for (const language of ['ru', 'en', 'be'] as const) {
      const rows = KEYBOARD_LAYOUTS[language];
      expect(rows).toHaveLength(5);
      for (const row of rows) {
        const total = row.reduce((sum, key) => sum + (key.span ?? 4), 0);
        expect(total, `${language} row width`).toBe(60);
      }

      const bottomLetterRow = rows[3]!;
      expect(bottomLetterRow[0]?.code).toBe('ShiftLeft');
      expect(bottomLetterRow[bottomLetterRow.length - 1]?.code).toBe('ShiftRight');

      const spaceRow = rows[4]!;
      expect(spaceRow.some((key) => key.code === 'Space')).toBe(true);
      expect(spaceRow.some((key) => key.code === 'ShiftLeft' || key.code === 'ShiftRight')).toBe(
        false,
      );
    }
  });
});
