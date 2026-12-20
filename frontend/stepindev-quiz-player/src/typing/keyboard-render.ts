import { findKeyForChar, KEYBOARD_LAYOUTS, type KeyHit, type KeySpec } from './keyboard-layouts';
import type { TypingLanguage } from './typing-document';
import type { TypingState } from './typing-engine';

export function renderKeyboard(
  container: HTMLElement,
  language: TypingLanguage,
  state: TypingState,
): void {
  container.replaceChildren();
  const expected = state.document.body[state.index] ?? '';
  const hit = expected.length > 0 ? findKeyForChar(language, expected) : null;
  const keyboard = container.ownerDocument.createElement('div');
  keyboard.className = 'keyboard';
  keyboard.setAttribute('aria-hidden', 'true');

  for (const row of KEYBOARD_LAYOUTS[language]) {
    const rowEl = container.ownerDocument.createElement('div');
    rowEl.className = 'keyboard-row';
    for (const spec of row) {
      rowEl.append(createKey(container.ownerDocument, spec, hit, state.lastErrorCode));
    }
    keyboard.append(rowEl);
  }

  container.append(keyboard);
}

export function flashWrongKey(container: HTMLElement, code: string | null): void {
  if (!code) {
    return;
  }
  const key = container.querySelector(`[data-code="${cssEscape(code)}"]`);
  if (!(key instanceof HTMLElement)) {
    return;
  }
  key.classList.add('is-wrong');
  window.setTimeout(() => key.classList.remove('is-wrong'), 220);
}

function createKey(
  ownerDocument: Document,
  spec: KeySpec,
  hit: KeyHit | null,
  lastErrorCode: string | null,
): HTMLDivElement {
  const keyEl = ownerDocument.createElement('div');
  keyEl.className = `key zone-${spec.zone}`;
  keyEl.dataset.code = spec.code;
  if (spec.width) {
    keyEl.style.flexGrow = String(spec.width);
  }
  if (spec.home) {
    keyEl.classList.add('is-home');
  }
  markTarget(keyEl, spec, hit);
  if (lastErrorCode && spec.code === lastErrorCode) {
    keyEl.classList.add('is-wrong');
  }
  keyEl.textContent = spec.label ?? spec.unshifted;
  return keyEl;
}

function markTarget(keyEl: HTMLElement, spec: KeySpec, hit: KeyHit | null): void {
  if (!hit) {
    return;
  }
  if (spec.code === hit.code) {
    keyEl.classList.add('is-target');
  }
  if (hit.needsShift && hit.shiftSide === 'left' && spec.code === 'ShiftLeft') {
    keyEl.classList.add('is-target-shift');
  }
  if (hit.needsShift && hit.shiftSide === 'right' && spec.code === 'ShiftRight') {
    keyEl.classList.add('is-target-shift');
  }
}

function cssEscape(value: string): string {
  if (typeof CSS !== 'undefined' && typeof CSS.escape === 'function') {
    return CSS.escape(value);
  }
  return value.replace(/"/g, '\\"');
}
