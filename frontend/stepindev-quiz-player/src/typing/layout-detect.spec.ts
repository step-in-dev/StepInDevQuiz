import { describe, expect, it } from 'vitest';
import { detectWrongLayout } from './layout-detect';

describe('layout-detect', () => {
  it('detects EN layout while typing RU text', () => {
    expect(detectWrongLayout('KeyA', 'a', 'ф', 'ru')).toBe('en');
  });

  it('detects RU vs BE for і and ў', () => {
    expect(detectWrongLayout('KeyB', 'и', 'і', 'be')).toBe('ru');
    expect(detectWrongLayout('KeyO', 'щ', 'ў', 'be')).toBe('ru');
    expect(detectWrongLayout('KeyB', 'і', 'и', 'ru')).toBe('be');
  });

  it('detects EN vs BE', () => {
    expect(detectWrongLayout('KeyB', 'b', 'і', 'be')).toBe('en');
  });

  it('does not flag ordinary typos on the correct layout', () => {
    expect(detectWrongLayout('KeyB', 'и', 'ф', 'ru')).toBeNull();
    expect(detectWrongLayout('KeyS', 'ы', 'ф', 'ru')).toBeNull();
  });

  it('does not treat Caps Lock as a Belarusian layout', () => {
    expect(detectWrongLayout('KeyA', 'Ф', 'ф', 'ru')).toBeNull();
    expect(detectWrongLayout('KeyA', 'ф', 'Ф', 'ru')).toBeNull();
  });
});
