// @vitest-environment node
import { describe, expect, it } from 'vitest';
import { isTargetLayoutEvidence, isWrongLayout, layoutBannerText } from './layout-detect';

describe('layout-detect', () => {
  it('detects wrong-script letters across RU, EN, and BE regardless of physical key or empty code', () => {
    expect(isWrongLayout('KeyA', 'a', 'ru')).toBe(true);
    expect(isWrongLayout('KeyZ', 'z', 'ru')).toBe(true);
    expect(isWrongLayout('', 'x', 'ru')).toBe(true);
    expect(isWrongLayout('KeyA', 'A', 'ru')).toBe(true);
    expect(isWrongLayout('KeyA', 'a', 'be')).toBe(true);
    expect(isWrongLayout('', 'q', 'be')).toBe(true);
    expect(isWrongLayout('KeyA', 'ф', 'en')).toBe(true);
    expect(isWrongLayout('', 'ё', 'en')).toBe(true);
    expect(isWrongLayout('KeyB', 'і', 'en')).toBe(true);
    expect(isWrongLayout('KeyO', 'ў', 'en')).toBe(true);
  });

  it('detects RU vs BE exclusive letters', () => {
    expect(isWrongLayout('KeyB', 'и', 'be')).toBe(true);
    expect(isWrongLayout('KeyB', 'И', 'be')).toBe(true);
    expect(isWrongLayout('KeyO', 'щ', 'be')).toBe(true);
    expect(isWrongLayout('KeyO', 'Щ', 'be')).toBe(true);
    expect(isWrongLayout('BracketRight', 'ъ', 'be')).toBe(true);
    expect(isWrongLayout('BracketRight', 'Ъ', 'be')).toBe(true);
    expect(isWrongLayout('KeyB', 'і', 'ru')).toBe(true);
    expect(isWrongLayout('KeyB', 'І', 'ru')).toBe(true);
    expect(isWrongLayout('KeyO', 'ў', 'ru')).toBe(true);
    expect(isWrongLayout('KeyO', 'Ў', 'ru')).toBe(true);
    expect(isWrongLayout('', 'і', 'ru')).toBe(true);
    expect(isWrongLayout('', 'ў', 'ru')).toBe(true);
  });

  it('detects cross-script punctuation on the seven stable physical keys', () => {
    expect(isWrongLayout('Backquote', '`', 'ru')).toBe(true);
    expect(isWrongLayout('Backquote', '~', 'ru')).toBe(true);
    expect(isWrongLayout('BracketLeft', '[', 'ru')).toBe(true);
    expect(isWrongLayout('BracketLeft', '{', 'ru')).toBe(true);
    expect(isWrongLayout('BracketRight', ']', 'ru')).toBe(true);
    expect(isWrongLayout('BracketRight', '}', 'ru')).toBe(true);
    expect(isWrongLayout('BracketRight', "'", 'ru')).toBe(true);
    expect(isWrongLayout('Semicolon', ';', 'ru')).toBe(true);
    expect(isWrongLayout('Semicolon', ':', 'ru')).toBe(true);
    expect(isWrongLayout('Quote', "'", 'ru')).toBe(true);
    expect(isWrongLayout('Quote', '"', 'ru')).toBe(true);
    expect(isWrongLayout('Comma', ',', 'ru')).toBe(true);
    expect(isWrongLayout('Comma', '<', 'ru')).toBe(true);
    expect(isWrongLayout('Period', '.', 'ru')).toBe(true);
    expect(isWrongLayout('Period', '>', 'ru')).toBe(true);

    // Belarusian apostrophe lives on BracketRight
    expect(isWrongLayout('BracketRight', "'", 'be')).toBe(false);
    expect(isWrongLayout('BracketRight', ']', 'be')).toBe(true);
    expect(isWrongLayout('BracketRight', 'ъ', 'be')).toBe(true);
    expect(isWrongLayout('BracketRight', "'", 'en')).toBe(true);
    expect(isWrongLayout('Quote', "'", 'be')).toBe(true);

    // Target EN detects Cyrillic letters on those keys
    expect(isWrongLayout('Backquote', 'ё', 'en')).toBe(true);
    expect(isWrongLayout('BracketLeft', 'х', 'en')).toBe(true);
    expect(isWrongLayout('Semicolon', 'ж', 'en')).toBe(true);
    expect(isWrongLayout('Quote', 'э', 'en')).toBe(true);
    expect(isWrongLayout('Comma', 'б', 'en')).toBe(true);
    expect(isWrongLayout('Period', 'ю', 'en')).toBe(true);
  });

  it('avoids false positives on ordinary typos, Caps Lock, Shift slips, macOS Slash, and shared keys', () => {
    expect(isWrongLayout('KeyB', 'и', 'ru')).toBe(false);
    expect(isWrongLayout('KeyS', 'ы', 'ru')).toBe(false);
    expect(isWrongLayout('KeyA', 'Ф', 'ru')).toBe(false);
    expect(isWrongLayout('KeyA', 'ф', 'ru')).toBe(false);
    expect(isWrongLayout('Digit1', '!', 'ru')).toBe(false);
    expect(isWrongLayout('Digit4', ';', 'ru')).toBe(false);
    expect(isWrongLayout('Digit4', '$', 'ru')).toBe(false);
    expect(isWrongLayout('Slash', ',', 'ru')).toBe(false);
    expect(isWrongLayout('Slash', '/', 'ru')).toBe(false);
    expect(isWrongLayout('Slash', '?', 'ru')).toBe(false);
    expect(isWrongLayout('Backslash', '|', 'ru')).toBe(false);
    expect(isWrongLayout('Space', ' ', 'ru')).toBe(false);
    expect(isWrongLayout('Digit5', '5', 'ru')).toBe(false);
  });

  it('identifies target layout evidence for clearing the banner', () => {
    expect(isTargetLayoutEvidence('a', 'en')).toBe(true);
    expect(isTargetLayoutEvidence('а', 'en')).toBe(false);
    expect(isTargetLayoutEvidence('а', 'ru')).toBe(true);
    expect(isTargetLayoutEvidence('и', 'ru')).toBe(true);
    expect(isTargetLayoutEvidence('і', 'ru')).toBe(false);
    expect(isTargetLayoutEvidence('a', 'ru')).toBe(false);
    expect(isTargetLayoutEvidence('а', 'be')).toBe(true);
    expect(isTargetLayoutEvidence('і', 'be')).toBe(true);
    expect(isTargetLayoutEvidence('и', 'be')).toBe(false);
    expect(isTargetLayoutEvidence('щ', 'be')).toBe(false);
    expect(isTargetLayoutEvidence('ъ', 'be')).toBe(false);
    expect(isTargetLayoutEvidence(' ', 'ru')).toBe(false);
    expect(isTargetLayoutEvidence('5', 'ru')).toBe(false);
  });

  it('formats banner text with only the target language and no OS shortcut hints', () => {
    expect(layoutBannerText('ru')).toBe('Похоже, включена другая раскладка — переключите на RU');
    expect(layoutBannerText('en')).toBe('Похоже, включена другая раскладка — переключите на EN');
    expect(layoutBannerText('be')).toBe('Похоже, включена другая раскладка — переключите на BE');
    expect(layoutBannerText('ru')).not.toContain('Alt+Shift');
    expect(layoutBannerText('ru')).not.toContain('Win+Space');
  });
});
