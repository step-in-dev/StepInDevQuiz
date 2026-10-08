import { describe, expect, it } from 'vitest';
import {
  gapIndex,
  insertionIndex,
  resolveGap,
  type GapHold,
  type RowRect,
} from './insertion-index';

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
  const rowGap = 10;
  const rowHeight = 40;

  it('opens the next gap before the dragged card covers that row', () => {
    const rects = placeRows([rowHeight, rowHeight], rowGap, rowHeight, 0);
    const nextTop = rects[0]!.top;
    expect(gapIndex(nextTop - 1, rects, 0)).toBe(1);
    expect(gapIndex(rowHeight / 2, rects, 0)).toBe(0);
  });

  it('opens the previous gap before the dragged card covers that row', () => {
    const rects = placeRows([rowHeight, rowHeight], rowGap, rowHeight, 1);
    const previousBottom = rects[0]!.bottom;
    expect(gapIndex(previousBottom + 1, rects, 1)).toBe(0);
    const resting = placeholderCenter([rowHeight, rowHeight], rowGap, rowHeight, 1);
    expect(gapIndex(resting, rects, 1)).toBe(1);
  });

  it('does not skip a later row while the center is still on the nearer one', () => {
    const rects = placeRows([rowHeight, rowHeight], rowGap, rowHeight, 0);
    const nearerBottom = rects[0]!.bottom;
    expect(gapIndex(nearerBottom - 1, rects, 0)).toBe(1);
  });
});

describe('resolveGap', () => {
  const rowGap = 10;
  const rowHeight = 40;

  it('keeps the new gap when the neighbor slides under the card', () => {
    const before = placeRows([rowHeight, rowHeight], rowGap, rowHeight, 0);
    const probe = before[0]!.top - 1;
    const moved = resolveGap(probe, before, 0, null);
    expect(moved.gap).toBe(1);

    const after = placeRows([rowHeight, rowHeight], rowGap, rowHeight, 1);
    expect(gapIndex(probe, after, 1)).toBe(0);
    expect(resolveGap(probe, after, 1, moved).gap).toBe(1);
  });

  it('allows a real reversal after the card travels back', () => {
    const before = placeRows([rowHeight, rowHeight], rowGap, rowHeight, 0);
    const probe = before[0]!.top - 1;
    const moved = resolveGap(probe, before, 0, null);
    const after = placeRows([rowHeight, rowHeight], rowGap, rowHeight, 1);
    const pulledBack = probe - 12;
    expect(resolveGap(pulledBack, after, 1, moved).gap).toBe(0);
  });

  it('does not oscillate while the pointer moves in one direction', () => {
    for (const draggedHeight of [24, 40, 80]) {
      for (const heights of [
        [40, 40, 40],
        [28, 72, 40],
        [80, 24, 56],
      ]) {
        expect(sweep(heights, rowGap, draggedHeight, 1)).toBe(heights.length);
        expect(sweep(heights, rowGap, draggedHeight, -1)).toBe(0);
      }
    }
  });
});

function placeRows(
  rowHeights: number[],
  rowGap: number,
  placeholderHeight: number,
  placeholderAt: number,
): RowRect[] {
  const rects: RowRect[] = [];
  let top = 0;
  for (let index = 0; index < rowHeights.length; index += 1) {
    if (index === placeholderAt) {
      top += placeholderHeight + rowGap;
    }

    const height = rowHeights[index]!;
    rects.push({ top, bottom: top + height });
    top += height + rowGap;
  }

  return rects;
}

function placeholderCenter(
  rowHeights: number[],
  rowGap: number,
  placeholderHeight: number,
  placeholderAt: number,
): number {
  let top = 0;
  for (let index = 0; index < placeholderAt; index += 1) {
    top += rowHeights[index]! + rowGap;
  }

  return top + placeholderHeight / 2;
}

function sweep(
  rowHeights: number[],
  rowGap: number,
  draggedHeight: number,
  direction: 1 | -1,
): number {
  let gap = direction > 0 ? 0 : rowHeights.length;
  let probe = placeholderCenter(rowHeights, rowGap, draggedHeight, gap);
  let hold: GapHold | null = null;
  const end = direction > 0 ? probe + rowHeights.length * 160 : probe - rowHeights.length * 160;

  while (direction > 0 ? probe <= end : probe >= end) {
    const rects = placeRows(rowHeights, rowGap, draggedHeight, gap);
    hold = resolveGap(probe, rects, gap, hold);
    if (direction > 0) {
      expect(hold.gap).toBeGreaterThanOrEqual(gap);
    } else {
      expect(hold.gap).toBeLessThanOrEqual(gap);
    }

    gap = hold.gap;
    probe += direction;
  }

  return gap;
}
