import { findKeyForChar, KEYBOARD_LAYOUTS, type KeyHit, type KeySpec } from './keyboard-layouts';
import type { TypingLanguage } from './typing-document';
import type { TypingState } from './typing-engine';

const wrongTimers = new WeakMap<HTMLElement, number>();

export function renderKeyboard(
  container: HTMLElement,
  language: TypingLanguage,
  state: TypingState,
): void {
  const existing = container.firstElementChild;
  const keyboard =
    existing instanceof HTMLElement &&
    existing.classList.contains('keyboard') &&
    existing.dataset.language === language
      ? existing
      : buildKeyboard(container, language);

  const expected = state.document.body[state.index] ?? '';
  const hit = expected.length > 0 ? findKeyForChar(language, expected) : null;
  syncTargets(keyboard, hit, state.lastErrorCode === null);
}

export function flashWrongKey(container: HTMLElement, code: string | null): void {
  if (!code) {
    return;
  }
  const key = container.querySelector(`[data-code="${cssEscape(code)}"]`);
  if (!(key instanceof HTMLElement)) {
    return;
  }
  const previous = wrongTimers.get(key);
  if (previous !== undefined) {
    window.clearTimeout(previous);
  }
  key.classList.add('is-wrong');
  const timer = window.setTimeout(() => {
    key.classList.remove('is-wrong');
    wrongTimers.delete(key);
  }, 240);
  wrongTimers.set(key, timer);
}

function buildKeyboard(container: HTMLElement, language: TypingLanguage): HTMLDivElement {
  container.replaceChildren();
  const ownerDocument = container.ownerDocument;
  const keyboard = ownerDocument.createElement('div');
  keyboard.className = 'keyboard';
  keyboard.dataset.language = language;
  keyboard.setAttribute('aria-hidden', 'true');

  for (const row of KEYBOARD_LAYOUTS[language]) {
    const rowEl = ownerDocument.createElement('div');
    rowEl.className = 'keyboard-row';
    for (const spec of row) {
      rowEl.append(createKey(ownerDocument, spec));
    }
    keyboard.append(rowEl);
  }

  container.append(keyboard);
  return keyboard;
}

function createKey(ownerDocument: Document, spec: KeySpec): HTMLDivElement {
  const keyEl = ownerDocument.createElement('div');
  const span = spec.span ?? 4;
  keyEl.style.gridColumn = `span ${span}`;

  if (spec.spacer) {
    keyEl.className = 'key-spacer';
    return keyEl;
  }

  keyEl.className = spec.modifier ? 'key is-mod' : `key zone-${spec.zone}`;
  keyEl.dataset.code = spec.code;
  if (spec.code === 'Space') {
    keyEl.classList.add('is-space');
  }
  if (spec.home) {
    keyEl.classList.add('is-home');
  }
  appendLegend(ownerDocument, keyEl, spec);
  return keyEl;
}

function appendLegend(ownerDocument: Document, keyEl: HTMLElement, spec: KeySpec): void {
  if (spec.label !== undefined) {
    if (spec.label.length > 0) {
      const label = ownerDocument.createElement('span');
      label.className = 'key-label';
      label.textContent = spec.label;
      keyEl.append(label);
    }
    return;
  }

  if (isDualSymbolKey(spec)) {
    const shifted = ownerDocument.createElement('span');
    shifted.className = 'key-shift';
    shifted.textContent = spec.shifted;
    const main = ownerDocument.createElement('span');
    main.className = 'key-main';
    main.textContent = spec.unshifted;
    keyEl.classList.add('is-dual');
    keyEl.append(shifted, main);
    return;
  }

  const main = ownerDocument.createElement('span');
  main.className = 'key-main';
  main.textContent = isSingleLetterKey(spec) ? spec.shifted : spec.unshifted;
  keyEl.append(main);
}

function syncTargets(keyboard: HTMLElement, hit: KeyHit | null, clearWrong: boolean): void {
  const keys = keyboard.querySelectorAll<HTMLElement>('.key');
  for (const keyEl of keys) {
    const code = keyEl.dataset.code;
    const isTarget = hit !== null && code === hit.code;
    const isTargetShift = Boolean(
      hit?.needsShift &&
        ((hit.shiftSide === 'left' && code === 'ShiftLeft') ||
          (hit.shiftSide === 'right' && code === 'ShiftRight')),
    );

    keyEl.classList.toggle('is-target', isTarget);
    keyEl.classList.toggle('is-target-shift', isTargetShift);
    keyEl.classList.toggle('is-shift-active', isTarget && hit.needsShift);
    if (clearWrong) {
      keyEl.classList.remove('is-wrong');
    }
  }
}

function isSingleLetterKey(spec: KeySpec): boolean {
  return (
    spec.unshifted.length === 1 &&
    spec.shifted !== spec.unshifted &&
    spec.shifted === spec.unshifted.toUpperCase()
  );
}

function isDualSymbolKey(spec: KeySpec): boolean {
  return spec.unshifted.length > 0 && spec.shifted !== spec.unshifted && !isSingleLetterKey(spec);
}

function cssEscape(value: string): string {
  if (typeof CSS !== 'undefined' && typeof CSS.escape === 'function') {
    return CSS.escape(value);
  }
  return value.replace(/"/g, '\\"');
}
