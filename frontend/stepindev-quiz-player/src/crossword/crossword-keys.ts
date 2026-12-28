import {
  backspace,
  type CrosswordPlayState,
  moveArrow,
  nextIncompleteWord,
  normalizeTypedChar,
  toggleDirection,
  typeLetter,
} from './crossword-state';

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
  for (const ch of raw) {
    next = typeLetter(next, ch);
  }

  return next;
}

export function sameTypedText(left: string, right: string): boolean {
  const expected = typedText(left);
  return expected.length > 0 && expected === typedText(right);
}

function typedText(raw: string): string {
  return [...raw]
    .map((ch) => normalizeTypedChar(ch))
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
