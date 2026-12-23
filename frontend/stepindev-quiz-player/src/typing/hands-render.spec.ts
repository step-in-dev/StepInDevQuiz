import { describe, expect, it } from 'vitest';
import { type FingerId, renderHands, resolveActiveFingers } from './hands-render';
import type { StudentTypingTextDocument, TypingLanguage } from './typing-document';
import { createTypingState, type TypingState } from './typing-engine';

function makeState(
  language: TypingLanguage,
  body: string,
  index = 0,
  finishedAtMs: number | null = null,
): TypingState {
  const doc: StudentTypingTextDocument = {
    id: 'hands-test',
    title: 'Test',
    language,
    category: null,
    body,
    isBuiltIn: false,
  };
  return { ...createTypingState(doc), index, finishedAtMs };
}

function getActiveDots(container: HTMLElement): string[] {
  return [...container.querySelectorAll<SVGElement>('.hand-dot.is-active')].map(
    (el) => el.dataset.finger ?? '',
  );
}

describe('resolveActiveFingers', () => {
  it.each<[string, FingerId]>([
    ['a', 'lp'],
    ['s', 'lr'],
    ['d', 'lm'],
    ['f', 'li'],
    ['j', 'ri'],
    ['k', 'rm'],
    ['l', 'rr'],
    ['p', 'rp'],
  ])('maps unshifted EN key "%s" to single finger %s', (char, expected) => {
    expect(resolveActiveFingers('en', makeState('en', char))).toEqual([expected]);
  });

  it('adds the opposite pinky for shifted keys', () => {
    expect(resolveActiveFingers('en', makeState('en', 'A'))).toEqual(['lp', 'rp']);
    expect(resolveActiveFingers('ru', makeState('ru', 'В'))).toEqual(['lm', 'rp']);
    expect(resolveActiveFingers('en', makeState('en', 'P'))).toEqual(['rp', 'lp']);
    expect(resolveActiveFingers('ru', makeState('ru', ','))).toEqual(['rp', 'lp']);
  });

  it('uses the opposite thumb for Spacebar', () => {
    expect(resolveActiveFingers('en', makeState('en', 'f ', 1))).toEqual(['rt']);
    expect(resolveActiveFingers('ru', makeState('ru', 'а ', 1))).toEqual(['rt']);
    expect(resolveActiveFingers('en', makeState('en', 'j ', 1))).toEqual(['lt']);
    expect(resolveActiveFingers('ru', makeState('ru', 'о ', 1))).toEqual(['lt']);
  });

  it('defaults Spacebar at index 0 to the right thumb', () => {
    expect(resolveActiveFingers('en', makeState('en', ' a', 0))).toEqual(['rt']);
  });

  it('scans past consecutive spaces and unmapped chars to find the last directional hand', () => {
    expect(resolveActiveFingers('en', makeState('en', 'j  a', 2))).toEqual(['lt']);
    expect(resolveActiveFingers('en', makeState('en', 'f€ ', 2))).toEqual(['rt']);
  });

  it('uses the primary key hand after a shifted character before Spacebar', () => {
    expect(resolveActiveFingers('en', makeState('en', 'A ', 1))).toEqual(['rt']);
    expect(resolveActiveFingers('en', makeState('en', 'P ', 1))).toEqual(['lt']);
  });

  it('maps Russian and Belarusian specific characters', () => {
    expect(resolveActiveFingers('ru', makeState('ru', 'ё'))).toEqual(['lp']);
    expect(resolveActiveFingers('be', makeState('be', 'ё'))).toEqual(['lp']);
    expect(resolveActiveFingers('be', makeState('be', 'і'))).toEqual(['li']);
    expect(resolveActiveFingers('be', makeState('be', 'ў'))).toEqual(['rr']);
  });

  it('returns empty array when finished, past end, or on an unmapped char', () => {
    expect(resolveActiveFingers('en', makeState('en', 'abc', 0, 1234))).toEqual([]);
    expect(resolveActiveFingers('en', makeState('en', 'abc', 3))).toEqual([]);
    expect(resolveActiveFingers('en', makeState('en', '€', 0))).toEqual([]);
  });
});

describe('renderHands', () => {
  it('activates only matching dots on the correct palm SVGs and clears when finished', () => {
    const left = document.createElement('div');
    const right = document.createElement('div');

    renderHands(left, right, 'en', makeState('en', 'A', 0));
    expect(getActiveDots(left)).toEqual(['lp']);
    expect(getActiveDots(right)).toEqual(['rp']);

    renderHands(left, right, 'en', makeState('en', 'j ', 1));
    expect(getActiveDots(left)).toEqual(['lt']);
    expect(getActiveDots(right)).toEqual([]);

    renderHands(left, right, 'en', makeState('en', 'a', 0, 500));
    expect(getActiveDots(left)).toEqual([]);
    expect(getActiveDots(right)).toEqual([]);
  });

  it('reuses existing SVG elements across renders', () => {
    const left = document.createElement('div');
    const right = document.createElement('div');

    renderHands(left, right, 'en', makeState('en', 'f', 0));
    const leftSvg = left.firstElementChild;
    const rightSvg = right.firstElementChild;

    renderHands(left, right, 'en', makeState('en', 'j', 0));
    expect(left.firstElementChild).toBe(leftSvg);
    expect(right.firstElementChild).toBe(rightSvg);
    expect(getActiveDots(left)).toEqual([]);
    expect(getActiveDots(right)).toEqual(['ri']);
  });

  it('starts finger fills on the outline cleft vertices and covers the palm with a belly path', () => {
    const left = document.createElement('div');
    const right = document.createElement('div');
    renderHands(left, right, 'en', makeState('en', 'f', 0));

    const fingerPath = (finger: string): string =>
      left.querySelector(`.hand-finger[data-finger="${finger}"]`)?.getAttribute('d') ?? '';
    expect(fingerPath('lr').startsWith('M 35 81')).toBe(true);
    expect(fingerPath('lm').startsWith('M 56 75')).toBe(true);
    expect(fingerPath('lm')).toContain('C 74 78, 78 78, 78 75');
    expect(fingerPath('li').startsWith('M 78 75')).toBe(true);
    expect(left.querySelector('.hand-belly')).toBeInstanceOf(SVGElement);
    expect(left.querySelector('clipPath')).toBeNull();
    expect(left.querySelector('[id]')).toBeNull();
  });
});
