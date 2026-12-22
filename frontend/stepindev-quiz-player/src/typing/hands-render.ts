import { type FingerZone, findKeyForChar } from './keyboard-layouts';
import type { TypingLanguage } from './typing-document';
import type { TypingState } from './typing-engine';

export type FingerId = 'lp' | 'lr' | 'lm' | 'li' | 'lt' | 'rt' | 'ri' | 'rm' | 'rr' | 'rp';

type HandSide = 'left' | 'right';

const SVG_NS = 'http://www.w3.org/2000/svg';
const VIEWBOX_WIDTH = 132;
const VIEWBOX_HEIGHT = 152;

const LEFT_HAND_ZONES: ReadonlySet<FingerZone> = new Set(['lp', 'lr', 'lm', 'li']);
const RIGHT_HAND_ZONES: ReadonlySet<FingerZone> = new Set(['ri', 'rm', 'rr', 'rp']);

// Canonical left-hand palm silhouette (pinky left, thumb inward right), viewBox 0 0 132 152.
// Outer contour traces clockwise from bottom-left wrist up pinky, across fingertips, down thumb, to bottom-right wrist.
const HAND_OUTLINE_PATH = [
  'M 28 148',
  'C 25 135, 19 121, 16 105',
  'C 13 88, 12 72, 10 56',
  'C 9 47, 23 45, 25 54',
  'L 31 82',
  'C 32 85, 35 84, 35 81',
  'L 33 34',
  'C 33 23, 50 23, 50 34',
  'L 52 75',
  'C 52 78, 56 78, 56 75',
  'L 56 22',
  'C 56 10, 74 10, 74 22',
  'L 74 75',
  'C 74 78, 78 78, 78 75',
  'L 81 32',
  'C 81 21, 98 22, 98 33',
  'L 94 86',
  'C 94 90, 99 92, 102 88',
  'L 111 72',
  'C 116 62, 130 69, 124 80',
  'L 106 112',
  'C 100 124, 92 136, 89 148',
  'Z',
].join(' ');

interface FingerGeometry {
  slot: number;
  leftId: FingerId;
  leftZone: Exclude<FingerZone, 'mod'>;
  rightId: FingerId;
  rightZone: Exclude<FingerZone, 'mod'>;
  path: string;
  dotX: number;
  dotY: number;
}

// Five seamless finger zone fills that blend into the palm surface along a curved arch.
const FINGER_GEOMETRY: readonly FingerGeometry[] = [
  {
    slot: 0,
    leftId: 'lp',
    leftZone: 'lp',
    rightId: 'rp',
    rightZone: 'rp',
    path: 'M 15 106 C 13 88, 12 72, 10 56 C 9 47, 23 45, 25 54 L 31 82 C 33 88, 35 95, 36 102 Q 25 109, 15 106 Z',
    dotX: 18,
    dotY: 57,
  },
  {
    slot: 1,
    leftId: 'lr',
    leftZone: 'lr',
    rightId: 'rr',
    rightZone: 'rr',
    path: 'M 33 82 L 33 34 C 33 23, 50 23, 50 34 L 52 75 L 54 96 Q 43 102, 34 97 Z',
    dotX: 41.5,
    dotY: 36,
  },
  {
    slot: 2,
    leftId: 'lm',
    leftZone: 'lm',
    rightId: 'rm',
    rightZone: 'rm',
    path: 'M 54 75 L 56 22 C 56 10, 74 10, 74 22 L 74 75 L 75 96 Q 64 101, 53 96 Z',
    dotX: 65,
    dotY: 24,
  },
  {
    slot: 3,
    leftId: 'li',
    leftZone: 'li',
    rightId: 'ri',
    rightZone: 'ri',
    path: 'M 75 75 L 81 32 C 81 21, 98 22, 98 33 L 94 86 L 91 101 Q 81 103, 74 96 Z',
    dotX: 89.5,
    dotY: 34,
  },
  {
    slot: 4,
    leftId: 'lt',
    leftZone: 'thumb',
    rightId: 'rt',
    rightZone: 'thumb',
    path: 'M 94 88 C 96 92, 100 92, 102 88 L 111 72 C 116 62, 130 69, 124 80 L 106 112 Q 97 115, 89 109 Z',
    dotX: 116,
    dotY: 77,
  },
];

export function resolveActiveFingers(
  language: TypingLanguage,
  state: TypingState,
): readonly FingerId[] {
  if (state.finishedAtMs !== null || state.index >= state.document.body.length) {
    return [];
  }
  const hit = findKeyForChar(language, state.document.body[state.index] ?? '');
  if (!hit || hit.zone === 'mod') {
    return [];
  }
  if (hit.zone === 'thumb') {
    return [resolveSpaceThumb(language, state.document.body, state.index)];
  }
  const fingers: FingerId[] = [hit.zone];
  if (hit.needsShift && hit.shiftSide === 'left') {
    fingers.push('lp');
  } else if (hit.needsShift && hit.shiftSide === 'right') {
    fingers.push('rp');
  }
  return fingers;
}

export function renderHands(
  leftContainer: HTMLElement,
  rightContainer: HTMLElement,
  language: TypingLanguage,
  state: TypingState,
): void {
  const leftSvg = ensureHandSvg(leftContainer, 'left');
  const rightSvg = ensureHandSvg(rightContainer, 'right');
  const active = new Set<FingerId>(resolveActiveFingers(language, state));
  syncHandActiveState(leftSvg, active);
  syncHandActiveState(rightSvg, active);
}

function resolveSpaceThumb(language: TypingLanguage, body: string, index: number): 'lt' | 'rt' {
  for (let i = index - 1; i >= 0; i--) {
    const prevHit = findKeyForChar(language, body[i] ?? '');
    if (!prevHit) {
      continue;
    }
    if (LEFT_HAND_ZONES.has(prevHit.zone)) {
      return 'rt';
    }
    if (RIGHT_HAND_ZONES.has(prevHit.zone)) {
      return 'lt';
    }
  }
  return 'rt';
}

function ensureHandSvg(container: HTMLElement, side: HandSide): SVGSVGElement {
  const existing = container.firstElementChild;
  if (
    existing instanceof SVGSVGElement &&
    existing.classList.contains('hand-svg') &&
    existing.dataset.hand === side
  ) {
    return existing;
  }
  const svg = buildHandSvg(container.ownerDocument, side);
  container.replaceChildren(svg);
  return svg;
}

function buildHandSvg(ownerDocument: Document, side: HandSide): SVGSVGElement {
  const svg = svgEl(ownerDocument, 'svg', {
    class: `hand-svg hand-svg-${side}`,
    viewBox: `0 0 ${VIEWBOX_WIDTH} ${VIEWBOX_HEIGHT}`,
    'aria-hidden': 'true',
  });
  svg.dataset.hand = side;

  const group = svgEl(ownerDocument, 'g');
  if (side === 'right') {
    group.setAttribute('transform', `translate(${VIEWBOX_WIDTH} 0) scale(-1 1)`);
  }

  // Layer 0: Palm base
  group.append(
    svgEl(ownerDocument, 'path', {
      class: 'hand-palm',
      d: HAND_OUTLINE_PATH,
    }),
  );

  // Layer 1: Seamless colored finger zones
  for (const finger of FINGER_GEOMETRY) {
    const fingerId = side === 'left' ? finger.leftId : finger.rightId;
    const zone = side === 'left' ? finger.leftZone : finger.rightZone;
    const path = svgEl(ownerDocument, 'path', {
      class: `hand-finger zone-${zone}`,
      d: finger.path,
    });
    path.dataset.finger = fingerId;
    group.append(path);
  }

  // Layer 2: Unified outer contour
  group.append(
    svgEl(ownerDocument, 'path', {
      class: 'hand-outline',
      d: HAND_OUTLINE_PATH,
    }),
  );

  // Layer 3: Fingertip indicator dots
  for (const finger of FINGER_GEOMETRY) {
    const fingerId = side === 'left' ? finger.leftId : finger.rightId;
    const dot = svgEl(ownerDocument, 'circle', {
      class: 'hand-dot',
      cx: String(finger.dotX),
      cy: String(finger.dotY),
      r: '5.5',
    });
    dot.dataset.finger = fingerId;
    group.append(dot);
  }

  svg.append(group);
  return svg;
}

function syncHandActiveState(svg: SVGSVGElement, active: ReadonlySet<FingerId>): void {
  const nodes = svg.querySelectorAll<SVGElement>('[data-finger]');
  for (const node of nodes) {
    const fingerId = node.dataset.finger as FingerId | undefined;
    node.classList.toggle('is-active', fingerId !== undefined && active.has(fingerId));
  }
}

function svgEl<K extends keyof SVGElementTagNameMap>(
  ownerDocument: Document,
  tag: K,
  attrs: Record<string, string> = {},
): SVGElementTagNameMap[K] {
  const element = ownerDocument.createElementNS(SVG_NS, tag);
  for (const [key, value] of Object.entries(attrs)) {
    element.setAttribute(key, value);
  }
  return element;
}
