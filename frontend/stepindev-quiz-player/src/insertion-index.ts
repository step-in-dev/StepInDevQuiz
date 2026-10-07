export interface RowRect {
  top: number;
  bottom: number;
}

export function insertionIndex(
  pointerY: number,
  rowRects: readonly RowRect[],
  draggedIndex: number,
): number {
  let destination = draggedIndex;
  for (let index = 0; index < rowRects.length; index += 1) {
    if (index === draggedIndex) {
      continue;
    }

    const rect = rowRects[index]!;
    const mid = (rect.top + rect.bottom) / 2;
    if (pointerY < mid) {
      destination = index > draggedIndex ? index - 1 : index;
      break;
    }

    destination = index > draggedIndex ? index : index + 1;
  }

  return destination;
}

export function gapIndex(pointerY: number, otherRects: readonly RowRect[]): number {
  for (let index = 0; index < otherRects.length; index += 1) {
    const rect = otherRects[index]!;
    const mid = (rect.top + rect.bottom) / 2;
    if (pointerY < mid) {
      return index;
    }
  }

  return otherRects.length;
}
