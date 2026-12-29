import {
  backspace,
  type CrosswordPlayState,
  moveArrow,
  nextIncompleteWord,
  toggleDirection,
  typeLetter,
} from './crossword-state';
import { normalizeTypedChar } from './crossword-text';

export const HINT_SHORTCUT_LABEL = 'Alt+H';

export function isHintShortcut(event: KeyboardEvent): boolean {
  return (
    event.altKey &&
    !event.ctrlKey &&
    !event.metaKey &&
    !event.shiftKey &&
    !event.repeat &&
    event.code === 'KeyH'
  );
}

export function typeInto(state: CrosswordPlayState, raw: string): CrosswordPlayState {
  let next = state;
  for (const ch of raw.normalize('NFC')) {
    next = typeLetter(next, ch);
  }

  return next;
}

export function sameTypedText(left: string, right: string, foldYoToE: boolean): boolean {
  const expected = typedText(left, foldYoToE);
  return expected.length > 0 && expected === typedText(right, foldYoToE);
}

function typedText(raw: string, foldYoToE: boolean): string {
  return [...raw.normalize('NFC')]
    .map((ch) => normalizeTypedChar(ch, foldYoToE))
    .filter((ch): ch is string => ch !== null)
    .join('');
}

export function handleKey(
  state: CrosswordPlayState,
  event: KeyboardEvent,
): CrosswordPlayState | null {
  if (event.altKey || event.ctrlKey || event.metaKey) {
    return null;
  }

  if (event.key === ' ') {
    return toggleDirection(state);
  }

  if (event.key === 'Backspace') {
    return backspace(state);
  }

  if (event.key === 'Tab') {
    return nextIncompleteWord(state, event.shiftKey);
  }

  if (
    event.key === 'ArrowLeft' ||
    event.key === 'ArrowRight' ||
    event.key === 'ArrowUp' ||
    event.key === 'ArrowDown'
  ) {
    return moveArrow(state, event.key);
  }

  return null;
}
