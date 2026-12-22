import type { TypingLanguage } from './typing-document';

export type FingerZone = 'lp' | 'lr' | 'lm' | 'li' | 'ri' | 'rm' | 'rr' | 'rp' | 'thumb' | 'mod';

export interface KeySpec {
  code: string;
  unshifted: string;
  shifted: string;
  zone: FingerZone;
  /** Width in quarter-units (1u = 4, every row sums to 60 = 15u). Defaults to 4. */
  span?: number;
  home?: boolean;
  label?: string;
  modifier?: boolean;
  spacer?: boolean;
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
  if (zone === 'thumb' || zone === 'mod') {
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
}

function buildLayout(source: LayoutSource): LayoutRows {
  const letter = (value: string): [string, string] => [value, value.toUpperCase()];

  // Row 1 (15u = 60 cols): 13 * 4 + 8 = 60
  const numberRow: KeySpec[] = [
    key('Backquote', source.backquote, 'lp'),
    ...source.digits.map((pair, index) =>
      key(`Digit${index + 1 === 10 ? 0 : index + 1}`, pair, digitZone(index)),
    ),
    key('Minus', source.minus, 'rp'),
    key('Equal', source.equal, 'rp'),
    modifierKey('Backspace', '⌫', 8),
  ];

  // Row 2 (15u = 60 cols): 6 + 12 * 4 + 6 = 60
  const topCodes = ['KeyQ', 'KeyW', 'KeyE', 'KeyR', 'KeyT', 'KeyY', 'KeyU', 'KeyI', 'KeyO', 'KeyP'];
  const topZones: FingerZone[] = ['lp', 'lr', 'lm', 'li', 'li', 'ri', 'ri', 'rm', 'rr', 'rp'];
  const topRow: KeySpec[] = [
    modifierKey('Tab', 'Tab', 6),
    ...source.top.map((value, index) => key(topCodes[index]!, letter(value), topZones[index]!)),
    key('BracketLeft', source.brackets[0]!, 'rp'),
    key('BracketRight', source.brackets[1]!, 'rp'),
    { ...key('Backslash', source.backslash, 'rp'), span: 6 },
  ];

  // Row 3 (15u = 60 cols): 7 + 11 * 4 + 9 = 60
  const homeCodes = ['KeyA', 'KeyS', 'KeyD', 'KeyF', 'KeyG', 'KeyH', 'KeyJ', 'KeyK', 'KeyL'];
  const homeZones: FingerZone[] = ['lp', 'lr', 'lm', 'li', 'li', 'ri', 'ri', 'rm', 'rr'];
  const homeRow: KeySpec[] = [
    modifierKey('CapsLock', 'Caps', 7),
    ...source.home.map((value, index) =>
      key(homeCodes[index]!, letter(value), homeZones[index]!, index === 3 || index === 6),
    ),
    key('Semicolon', source.homeTail[0]!, 'rp'),
    key('Quote', source.homeTail[1]!, 'rp'),
    modifierKey('Enter', 'Enter', 9),
  ];

  // Row 4 (15u = 60 cols): 9 + 10 * 4 + 11 = 60
  const bottomCodes = ['KeyZ', 'KeyX', 'KeyC', 'KeyV', 'KeyB', 'KeyN', 'KeyM'];
  const bottomZones: FingerZone[] = ['lp', 'lr', 'lm', 'li', 'li', 'ri', 'ri'];
  const bottomRow: KeySpec[] = [
    modifierKey('ShiftLeft', 'Shift', 9, 'lp'),
    ...source.bottom.map((value, index) =>
      key(bottomCodes[index]!, letter(value), bottomZones[index]!),
    ),
    key('Comma', source.bottomTail[0]!, 'rm'),
    key('Period', source.bottomTail[1]!, 'rr'),
    key('Slash', source.bottomTail[2]!, 'rp'),
    modifierKey('ShiftRight', 'Shift', 11, 'rp'),
  ];

  // Row 5 (15u = 60 cols): 6 + 4 + 5 + 30 + 5 + 4 + 6 = 60
  const spaceRow: KeySpec[] = [
    modifierKey('ControlLeft', 'Ctrl', 6),
    spacerKey('SpacerLeft', 4),
    modifierKey('AltLeft', 'Alt', 5),
    { code: 'Space', unshifted: ' ', shifted: ' ', zone: 'thumb', span: 30, label: '' },
    modifierKey('AltRight', 'Alt', 5),
    spacerKey('SpacerRight', 4),
    modifierKey('ControlRight', 'Ctrl', 6),
  ];

  return [numberRow, topRow, homeRow, bottomRow, spaceRow];
}

function key(code: string, pair: [string, string], zone: FingerZone, home = false): KeySpec {
  return { code, unshifted: pair[0], shifted: pair[1], zone, span: 4, home };
}

function modifierKey(code: string, label: string, span: number, zone: FingerZone = 'mod'): KeySpec {
  return { code, unshifted: '', shifted: '', zone, span, label, modifier: true };
}

function spacerKey(code: string, span: number): KeySpec {
  return { code, unshifted: '', shifted: '', zone: 'mod', span, spacer: true };
}

function digitZone(index: number): FingerZone {
  const zones: FingerZone[] = ['lp', 'lr', 'lm', 'li', 'li', 'ri', 'ri', 'rm', 'rr', 'rp'];
  return zones[index] ?? 'rp';
}
