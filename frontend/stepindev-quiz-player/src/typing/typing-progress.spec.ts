import { afterEach, describe, expect, it } from 'vitest';
import {
  hasTypingResettableState,
  readHandsVisible,
  readKeyboardVisible,
  readSavedLanguage,
  readTypingProgress,
  recordTypingCompletion,
  resetTypingSession,
  writeHandsVisible,
  writeKeyboardVisible,
  writeSavedLanguage,
} from './typing-progress';

afterEach(() => {
  sessionStorage.clear();
  localStorage.clear();
});

describe('typing progress storage', () => {
  it('ignores malformed progress JSON', () => {
    sessionStorage.setItem('stepindev-typing-progress', '{not json');
    expect(readTypingProgress()).toEqual({});
    sessionStorage.setItem('stepindev-typing-progress', JSON.stringify({ bad: { bestCpm: 'x' } }));
    expect(readTypingProgress()).toEqual({});
    expect(localStorage.length).toBe(0);
  });

  it('keeps the best speed and accuracy across completions', () => {
    recordTypingCompletion('ru-warmup-01', 120, 90);
    recordTypingCompletion('ru-warmup-01', 110, 95);
    expect(readTypingProgress()['ru-warmup-01']).toEqual({ bestCpm: 120, bestAccuracy: 95 });
    expect(sessionStorage.getItem('stepindev-typing-progress')).toContain('ru-warmup-01');
    expect(localStorage.length).toBe(0);
  });

  it('stores only supported languages', () => {
    writeSavedLanguage('be');
    expect(readSavedLanguage()).toBe('be');
    expect(sessionStorage.getItem('stepindev-typing-language')).toBe('be');
    sessionStorage.setItem('stepindev-typing-language', 'de');
    expect(readSavedLanguage()).toBeNull();
    expect(localStorage.length).toBe(0);
  });

  it('defaults keyboard and hands hints to visible and persists toggles in sessionStorage', () => {
    expect(readKeyboardVisible()).toBe(true);
    expect(readHandsVisible()).toBe(true);

    writeKeyboardVisible(false);
    writeHandsVisible(false);
    expect(readKeyboardVisible()).toBe(false);
    expect(readHandsVisible()).toBe(false);
    expect(sessionStorage.getItem('stepindev-typing-keyboard')).toBe('0');
    expect(sessionStorage.getItem('stepindev-typing-hands')).toBe('0');
    expect(localStorage.length).toBe(0);

    writeKeyboardVisible(true);
    writeHandsVisible(true);
    expect(readKeyboardVisible()).toBe(true);
    expect(readHandsVisible()).toBe(true);
    expect(sessionStorage.getItem('stepindev-typing-keyboard')).toBe('1');
    expect(sessionStorage.getItem('stepindev-typing-hands')).toBe('1');
    expect(localStorage.length).toBe(0);
  });

  it('detects resettable session state from progress or hidden hints', () => {
    expect(hasTypingResettableState()).toBe(false);

    recordTypingCompletion('ru-warmup-01', 120, 90);
    expect(hasTypingResettableState()).toBe(true);

    resetTypingSession();
    expect(hasTypingResettableState()).toBe(false);

    writeKeyboardVisible(false);
    expect(hasTypingResettableState()).toBe(true);

    resetTypingSession();
    writeHandsVisible(false);
    expect(hasTypingResettableState()).toBe(true);
    expect(localStorage.length).toBe(0);
  });

  it('ignores leftover localStorage typing keys', () => {
    localStorage.setItem(
      'stepindev-typing-progress',
      JSON.stringify({ 'ru-warmup-01': { bestCpm: 120, bestAccuracy: 90 } }),
    );
    localStorage.setItem('stepindev-typing-language', 'be');
    localStorage.setItem('stepindev-typing-keyboard', '0');
    localStorage.setItem('stepindev-typing-hands', '0');

    expect(readTypingProgress()).toEqual({});
    expect(readSavedLanguage()).toBeNull();
    expect(readKeyboardVisible()).toBe(true);
    expect(readHandsVisible()).toBe(true);
    expect(hasTypingResettableState()).toBe(false);
  });

  it('clears progress and hint preferences while keeping the selected language', () => {
    recordTypingCompletion('ru-warmup-01', 120, 90);
    writeSavedLanguage('be');
    writeKeyboardVisible(false);
    writeHandsVisible(false);

    resetTypingSession();

    expect(readTypingProgress()).toEqual({});
    expect(readKeyboardVisible()).toBe(true);
    expect(readHandsVisible()).toBe(true);
    expect(sessionStorage.getItem('stepindev-typing-progress')).toBeNull();
    expect(sessionStorage.getItem('stepindev-typing-keyboard')).toBeNull();
    expect(sessionStorage.getItem('stepindev-typing-hands')).toBeNull();
    expect(readSavedLanguage()).toBe('be');
    expect(sessionStorage.getItem('stepindev-typing-language')).toBe('be');
    expect(localStorage.length).toBe(0);
  });
});
