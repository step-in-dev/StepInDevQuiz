import type { TypingLanguage } from './typing-document';

export type FingerZone = 'lp' | 'lr' | 'lm' | 'li' | 'ri' | 'rm' | 'rr' | 'rp' | 'thumb';

export interface KeySpec {
  code: string;
  unshifted: string;
  shifted: string;
  zone: FingerZone;
  width?: number;
  home?: boolean;
  label?: string;
}

export interface KeyHit {
  code: string;
  needsShift: boolean;
  shiftSide: 'left' | 'right' | null;
  zone: FingerZone;
}

type LayoutRows = readonly (readonly KeySpec[])[];

const LEFT_ZONES: ReadonlySet<FingerZone> = new Set(['lp', 'lr', 'lm', 'li']);

export const KEYBOARD_LAYOUTS: Record<TypingLanguage, LayoutRows> = {
  en: buildLayout({
    backquote: ['`', '~'],
    digits: [
      ['1', '!'],
      ['2', '@'],
      ['3', '#'],
      ['4', '$'],
      ['5', '%'],
      ['6', '^'],
      ['7', '&'],
      ['8', '*'],
      ['9', '('],
      ['0', ')'],
    ],
    minus: ['-', '_'],
    equal: ['=', '+'],
    top: ['q', 'w', 'e', 'r', 't', 'y', 'u', 'i', 'o', 'p'],
    brackets: [
      ['[', '{'],
      [']', '}'],
    ],
    backslash: ['\\', '|'],
    home: ['a', 's', 'd', 'f', 'g', 'h', 'j', 'k', 'l'],
    homeTail: [
      [';', ':'],
      ["'", '"'],
    ],
    bottom: ['z', 'x', 'c', 'v', 'b', 'n', 'm'],
    bottomTail: [
      [',', '<'],
      ['.', '>'],
      ['/', '?'],
    ],
  }),
  ru: buildLayout({
    backquote: ['ё', 'Ё'],
    digits: [
      ['1', '!'],
      ['2', '"'],
      ['3', '№'],
      ['4', ';'],
      ['5', '%'],
      ['6', ':'],
      ['7', '?'],
      ['8', '*'],
      ['9', '('],
      ['0', ')'],
    ],
    minus: ['-', '_'],
    equal: ['=', '+'],
    top: ['й', 'ц', 'у', 'к', 'е', 'н', 'г', 'ш', 'щ', 'з'],
    brackets: [
      ['х', 'Х'],
      ['ъ', 'Ъ'],
    ],
    backslash: ['\\', '/'],
    home: ['ф', 'ы', 'в', 'а', 'п', 'р', 'о', 'л', 'д'],
    homeTail: [
      ['ж', 'Ж'],
      ['э', 'Э'],
    ],
    bottom: ['я', 'ч', 'с', 'м', 'и', 'т', 'ь'],
    bottomTail: [
      ['б', 'Б'],
      ['ю', 'Ю'],
      ['.', ','],
    ],
    letterShift: true,
  }),
  be: buildLayout({
    backquote: ['ё', 'Ё'],
    digits: [
      ['1', '!'],
      ['2', '"'],
      ['3', '№'],
      ['4', ';'],
      ['5', '%'],
      ['6', ':'],
      ['7', '?'],
      ['8', '*'],
      ['9', '('],
      ['0', ')'],
    ],
    minus: ['-', '_'],
    equal: ['=', '+'],
    top: ['й', 'ц', 'у', 'к', 'е', 'н', 'г', 'ш', 'ў', 'з'],
    brackets: [
      ['х', 'Х'],
      ["'", "'"],
    ],
    backslash: ['\\', '/'],
    home: ['ф', 'ы', 'в', 'а', 'п', 'р', 'о', 'л', 'д'],
    homeTail: [
      ['ж', 'Ж'],
      ['э', 'Э'],
    ],
    bottom: ['я', 'ч', 'с', 'м', 'і', 'т', 'ь'],
    bottomTail: [
      ['б', 'Б'],
      ['ю', 'Ю'],
      ['.', ','],
    ],
    letterShift: true,
  }),
};

export function findKeyForChar(language: TypingLanguage, char: string): KeyHit | null {
  if (char.length === 0) {
    return null;
  }

  for (const row of KEYBOARD_LAYOUTS[language]) {
    for (const key of row) {
      if (key.unshifted === char) {
        return toHit(key, false);
      }
      if (key.shifted === char && key.shifted !== key.unshifted) {
        return toHit(key, true);
      }
    }
  }

  return null;
}

export function charProducedByCode(
  language: TypingLanguage,
  code: string,
  shift: boolean,
): string | null {
  for (const row of KEYBOARD_LAYOUTS[language]) {
    for (const key of row) {
      if (key.code === code) {
        return shift ? key.shifted : key.unshifted;
      }
    }
  }
  return null;
}

export function layoutProducesChar(language: TypingLanguage, code: string, char: string): boolean {
  const needle = char.toLowerCase();
  const unshifted = charProducedByCode(language, code, false);
  const shifted = charProducedByCode(language, code, true);
  return (
    (unshifted !== null && unshifted.toLowerCase() === needle) ||
    (shifted !== null && shifted.toLowerCase() === needle)
  );
}

function toHit(key: KeySpec, needsShift: boolean): KeyHit {
  return {
    code: key.code,
    needsShift,
    shiftSide: needsShift ? oppositeShift(key.zone) : null,
    zone: key.zone,
  };
}

function oppositeShift(zone: FingerZone): 'left' | 'right' | null {
  if (zone === 'thumb') {
    return null;
  }
  return LEFT_ZONES.has(zone) ? 'right' : 'left';
}

interface LayoutSource {
  backquote: [string, string];
  digits: [string, string][];
  minus: [string, string];
  equal: [string, string];
  top: string[];
  brackets: [string, string][];
  backslash: [string, string];
  home: string[];
  homeTail: [string, string][];
  bottom: string[];
  bottomTail: [string, string][];
  letterShift?: boolean;
}

function buildLayout(source: LayoutSource): LayoutRows {
  const letter = (value: string): [string, string] =>
    source.letterShift ? [value, value.toUpperCase()] : [value, value.toUpperCase()];

  const numberRow: KeySpec[] = [
    key('Backquote', source.backquote, 'lp'),
    ...source.digits.map((pair, index) =>
      key(`Digit${index + 1 === 10 ? 0 : index + 1}`, pair, digitZone(index)),
    ),
    key('Minus', source.minus, 'rp'),
    key('Equal', source.equal, 'rp'),
  ];

  const topCodes = ['KeyQ', 'KeyW', 'KeyE', 'KeyR', 'KeyT', 'KeyY', 'KeyU', 'KeyI', 'KeyO', 'KeyP'];
  const topZones: FingerZone[] = ['lp', 'lr', 'lm', 'li', 'li', 'ri', 'ri', 'rm', 'rr', 'rp'];
  const topRow: KeySpec[] = [
    ...source.top.map((value, index) => key(topCodes[index]!, letter(value), topZones[index]!)),
    key('BracketLeft', source.brackets[0]!, 'rp'),
    key('BracketRight', source.brackets[1]!, 'rp'),
    key('Backslash', source.backslash, 'rp'),
  ];

  const homeCodes = ['KeyA', 'KeyS', 'KeyD', 'KeyF', 'KeyG', 'KeyH', 'KeyJ', 'KeyK', 'KeyL'];
  const homeZones: FingerZone[] = ['lp', 'lr', 'lm', 'li', 'li', 'ri', 'ri', 'rm', 'rr'];
  const homeRow: KeySpec[] = [
    ...source.home.map((value, index) =>
      key(homeCodes[index]!, letter(value), homeZones[index]!, index === 3 || index === 6),
    ),
    key('Semicolon', source.homeTail[0]!, 'rp'),
    key('Quote', source.homeTail[1]!, 'rp'),
  ];

  const bottomCodes = ['KeyZ', 'KeyX', 'KeyC', 'KeyV', 'KeyB', 'KeyN', 'KeyM'];
  const bottomZones: FingerZone[] = ['lp', 'lr', 'lm', 'li', 'li', 'ri', 'ri'];
  const bottomRow: KeySpec[] = [
    ...source.bottom.map((value, index) =>
      key(bottomCodes[index]!, letter(value), bottomZones[index]!),
    ),
    key('Comma', source.bottomTail[0]!, 'rm'),
    key('Period', source.bottomTail[1]!, 'rr'),
    key('Slash', source.bottomTail[2]!, 'rp'),
  ];

  const spaceRow: KeySpec[] = [
    { code: 'ShiftLeft', unshifted: '', shifted: '', zone: 'lp', width: 2.1, label: 'Shift' },
    { code: 'Space', unshifted: ' ', shifted: ' ', zone: 'thumb', width: 6.2, label: ' ' },
    { code: 'ShiftRight', unshifted: '', shifted: '', zone: 'rp', width: 2.1, label: 'Shift' },
  ];

  return [numberRow, topRow, homeRow, bottomRow, spaceRow];
}

function key(code: string, pair: [string, string], zone: FingerZone, home = false): KeySpec {
  return { code, unshifted: pair[0], shifted: pair[1], zone, home };
}

function digitZone(index: number): FingerZone {
  const zones: FingerZone[] = ['lp', 'lr', 'lm', 'li', 'li', 'ri', 'ri', 'rm', 'rr', 'rp'];
  return zones[index] ?? 'rp';
}
