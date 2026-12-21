import { afterEach, describe, expect, it } from 'vitest';
import {
  readSavedLanguage,
  readTypingProgress,
  recordTypingCompletion,
  writeSavedLanguage,
} from './typing-progress';

afterEach(() => {
  localStorage.clear();
});

describe('typing progress storage', () => {
  it('ignores malformed progress JSON', () => {
    localStorage.setItem('stepindev-typing-progress', '{not json');
    expect(readTypingProgress()).toEqual({});
    localStorage.setItem('stepindev-typing-progress', JSON.stringify({ bad: { bestCpm: 'x' } }));
    expect(readTypingProgress()).toEqual({});
  });

  it('keeps the best speed and accuracy across completions', () => {
    recordTypingCompletion('ru-warmup-01', 120, 90);
    recordTypingCompletion('ru-warmup-01', 110, 95);
    expect(readTypingProgress()['ru-warmup-01']).toEqual({ bestCpm: 120, bestAccuracy: 95 });
  });

  it('stores only supported languages', () => {
    writeSavedLanguage('be');
    expect(readSavedLanguage()).toBe('be');
    localStorage.setItem('stepindev-typing-language', 'de');
    expect(readSavedLanguage()).toBeNull();
  });
});
