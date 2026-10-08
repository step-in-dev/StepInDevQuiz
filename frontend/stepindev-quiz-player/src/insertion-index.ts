export interface RowRect {
  top: number;
  bottom: number;
}

// How far before a neighbor the dragged card's center may open the gap, as a fraction of that row's height.
const APPROACH_FRACTION = 0.35;

// Reverse travel required before an eager swap may undo. Stops the neighbor jumping back
// on the next pointer sample after it slides under the card.
const REVERSE_HOLD_PX = 12;

export interface GapHold {
  gap: number;
  centerY: number;
  direction: -1 | 1;
}

export function gapIndex(
  probeY: number,
  otherRects: readonly RowRect[],
  currentGap: number,
): number {
  for (let index = 0; index < otherRects.length; index += 1) {
    const rect = otherRects[index]!;
    const height = Math.max(0, rect.bottom - rect.top);
    const adjacent = index === currentGap || index === currentGap - 1;
    const approach = adjacent ? height * APPROACH_FRACTION : 0;

    if (index >= currentGap) {
      if (probeY < rect.top - approach) {
        return index;
      }
    } else if (probeY < rect.bottom + approach) {
      return index;
    }
  }

  return otherRects.length;
}

export function resolveGap(
  probeY: number,
  otherRects: readonly RowRect[],
  currentGap: number,
  hold: GapHold | null,
): GapHold | null {
  const eager = gapIndex(probeY, otherRects, currentGap);
  if (hold && eager !== hold.gap) {
    const direction = (eager > hold.gap ? 1 : -1) as -1 | 1;
    const reversedTravel = hold.direction > 0 ? hold.centerY - probeY : probeY - hold.centerY;
    if (direction !== hold.direction && reversedTravel < REVERSE_HOLD_PX) {
      return hold;
    }
  }

  if (eager === currentGap) {
    if (
      hold &&
      hold.gap === currentGap &&
      ((hold.direction > 0 && probeY > hold.centerY) ||
        (hold.direction < 0 && probeY < hold.centerY))
    ) {
      return { ...hold, centerY: probeY };
    }

    return hold;
  }

  return {
    gap: eager,
    centerY: probeY,
    direction: eager > currentGap ? 1 : -1,
  };
}
