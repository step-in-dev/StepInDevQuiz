import { describe, expect, it } from 'vitest';
import { gapIndex, insertionIndex } from './insertion-index';

const stacked = [
  { top: 0, bottom: 40 },
  { top: 50, bottom: 90 },
  { top: 100, bottom: 140 },
];

describe('insertionIndex', () => {
  it('inserts before a row when the pointer is in its upper half', () => {
    expect(insertionIndex(10, stacked, 2)).toBe(0);
    expect(insertionIndex(55, stacked, 0)).toBe(0);
  });

  it('inserts after a row when the pointer is in its lower half', () => {
    expect(insertionIndex(30, stacked, 2)).toBe(1);
    expect(insertionIndex(80, stacked, 0)).toBe(1);
  });

  it('ignores the dragged row when choosing a drop position', () => {
    expect(insertionIndex(70, stacked, 1)).toBe(1);
    expect(insertionIndex(10, stacked, 0)).toBe(0);
    expect(insertionIndex(130, stacked, 2)).toBe(2);
  });
});

describe('gapIndex', () => {
  const others = [stacked[1]!, stacked[2]!];

  it('inserts before a row when the pointer is in its upper half', () => {
    expect(gapIndex(55, others)).toBe(0);
  });

  it('inserts after a row when the pointer is in its lower half', () => {
    expect(gapIndex(80, others)).toBe(1);
    expect(gapIndex(130, others)).toBe(2);
  });
});
