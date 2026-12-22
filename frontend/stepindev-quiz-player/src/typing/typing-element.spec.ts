import { afterEach, describe, expect, it } from 'vitest';
import { TYPING_TAG } from '../constants';
import { jsonResponse, stubFetch, waitFor } from '../test/player-harness';
import type { StudentTypingTextDocument } from './typing-document';
import { defineTypingElement } from './typing-element';

defineTypingElement();

const sample: StudentTypingTextDocument = {
  id: 'text-1',
  title: 'Кот',
  language: 'ru',
  category: null,
  body: 'кот',
  isBuiltIn: false,
};

afterEach(() => {
  document.body.innerHTML = '';
  localStorage.clear();
});

describe('stepindev-typing', () => {
  it('mounts with keyboard enabled by default, blocks mistakes, and shows the summary', async () => {
    stubFetch(async () => jsonResponse(sample));
    const element = document.createElement(TYPING_TAG);
    element.setAttribute('src', '/api/typing/texts/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');

    const keyboardWrap = element.shadowRoot?.querySelector('.keyboard-wrap') as HTMLElement;
    expect(keyboardWrap.hidden).toBe(false);
    expect(element.shadowRoot?.querySelector('.keyboard')).toBeInstanceOf(HTMLElement);
    expect(element.shadowRoot?.querySelector('.typing-caret')).toBeInstanceOf(HTMLElement);
    expect(element.shadowRoot?.querySelector('.keyboard-toggle')?.classList.contains('is-on')).toBe(
      true,
    );

    const input = element.shadowRoot?.querySelector('.typing-input');
    expect(input).toBeInstanceOf(HTMLInputElement);
    typeKey(input as HTMLInputElement, 'к', 'KeyR');
    typeKey(input as HTMLInputElement, 'и', 'KeyB');
    expect(element.shadowRoot?.querySelector('.ch.is-current')?.textContent).toBe('о');
    expect(element.shadowRoot?.querySelector('.hud')?.textContent).toContain('Ошибки: 1');

    typeKey(input as HTMLInputElement, 'о', 'KeyJ');
    typeKey(input as HTMLInputElement, 'т', 'KeyN');
    await waitFor(
      () => element.shadowRoot?.querySelector('.summary h2')?.textContent === 'Текст завершён',
    );
    expect(element.shadowRoot?.querySelector('.summary')?.textContent).toContain('зн/мин');
    expect(keyboardWrap.hidden).toBe(true);
  });

  it('highlights target key, shifted legend, and opposite Shift on the bottom letter row', async () => {
    stubFetch(async () => jsonResponse({ ...sample, body: 'В,' }));
    const element = document.createElement(TYPING_TAG);
    element.setAttribute('src', '/api/typing/texts/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');

    expect(element.shadowRoot?.querySelector('.key.is-target')?.getAttribute('data-code')).toBe(
      'KeyD',
    );
    expect(
      element.shadowRoot?.querySelector('.key.is-target-shift')?.getAttribute('data-code'),
    ).toBe('ShiftRight');

    const input = element.shadowRoot?.querySelector('.typing-input') as HTMLInputElement;
    typeKey(input, 'В', 'KeyD');

    const commaKey = element.shadowRoot?.querySelector('.key.is-target') as HTMLElement;
    expect(commaKey.dataset.code).toBe('Slash');
    expect(commaKey.classList.contains('is-dual')).toBe(true);
    expect(commaKey.classList.contains('is-shift-active')).toBe(true);
    expect(
      element.shadowRoot?.querySelector('.key.is-target-shift')?.getAttribute('data-code'),
    ).toBe('ShiftLeft');
  });

  it('shows the layout banner after two wrong-layout keys', async () => {
    stubFetch(async () => jsonResponse(sample));
    const element = document.createElement(TYPING_TAG);
    element.setAttribute('src', '/api/typing/texts/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');
    const input = element.shadowRoot?.querySelector('.typing-input') as HTMLInputElement;
    typeKey(input, 'r', 'KeyR');
    typeKey(input, 'r', 'KeyR');
    const banner = element.shadowRoot?.querySelector('.layout-banner') as HTMLElement;
    expect(banner.hidden).toBe(false);
    expect(banner.textContent).toContain('раскладка EN');
    typeKey(input, 'к', 'KeyR');
    expect(banner.hidden).toBe(true);
  });

  it('ignores held-key repeats', async () => {
    stubFetch(async () => jsonResponse({ ...sample, body: 'ккот' }));
    const element = document.createElement(TYPING_TAG);
    element.setAttribute('src', '/api/typing/texts/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');
    const input = element.shadowRoot?.querySelector('.typing-input') as HTMLInputElement;
    typeKey(input, 'к', 'KeyR');
    input.dispatchEvent(
      new KeyboardEvent('keydown', { key: 'к', code: 'KeyR', bubbles: true, repeat: true }),
    );
    expect(element.shadowRoot?.querySelector('.ch.is-current')?.textContent).toBe('к');
    expect(element.shadowRoot?.querySelector('.hud')?.textContent).toContain('Ошибки: 0');
  });

  it('keeps typing usable after toggling the keyboard off and back on', async () => {
    stubFetch(async () => jsonResponse(sample));
    const element = document.createElement(TYPING_TAG);
    element.setAttribute('src', '/api/typing/texts/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');

    const toggle = element.shadowRoot?.querySelector('.keyboard-toggle') as HTMLButtonElement;
    const keyboard = element.shadowRoot?.querySelector('.keyboard-wrap') as HTMLElement;
    expect(keyboard.hidden).toBe(false);

    toggle.click();
    expect(keyboard.hidden).toBe(true);
    expect(localStorage.getItem('stepindev-typing-keyboard')).toBe('0');

    const input = element.shadowRoot?.querySelector('.typing-input');
    expect(element.shadowRoot?.activeElement).toBe(input);
    typeKey(input as HTMLInputElement, 'к', 'KeyR');
    expect(element.shadowRoot?.querySelector('.ch.is-current')?.textContent).toBe('о');

    typeKey(input as HTMLInputElement, 'F2', 'F2');
    expect(keyboard.hidden).toBe(false);
    expect(localStorage.getItem('stepindev-typing-keyboard')).toBe('1');
  });

  it('accepts keystrokes from the page without focusing the input first', async () => {
    stubFetch(async () => jsonResponse(sample));
    const element = document.createElement(TYPING_TAG);
    element.setAttribute('src', '/api/typing/texts/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');

    const input = element.shadowRoot?.querySelector('.typing-input') as HTMLInputElement;
    input.blur();
    expect(element.shadowRoot?.activeElement).not.toBe(input);

    document.dispatchEvent(
      new KeyboardEvent('keydown', {
        key: 'к',
        code: 'KeyR',
        bubbles: true,
        cancelable: true,
        composed: true,
      }),
    );
    expect(element.shadowRoot?.querySelector('.ch.is-current')?.textContent).toBe('о');
    expect(element.shadowRoot?.activeElement).toBe(input);
  });

  it('handles a composed keydown on the focused input once', async () => {
    stubFetch(async () => jsonResponse(sample));
    const element = document.createElement(TYPING_TAG);
    element.setAttribute('src', '/api/typing/texts/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');

    const input = element.shadowRoot?.querySelector('.typing-input') as HTMLInputElement;
    input.focus();
    input.dispatchEvent(
      new KeyboardEvent('keydown', {
        key: 'к',
        code: 'KeyR',
        bubbles: true,
        cancelable: true,
        composed: true,
      }),
    );
    expect(element.shadowRoot?.querySelector('.ch.is-current')?.textContent).toBe('о');
    expect(element.shadowRoot?.querySelector('.hud')?.textContent).toContain('Ошибки: 0');
  });

  it('leaves modified shortcuts alone without stealing focus', async () => {
    stubFetch(async () => jsonResponse(sample));
    const element = document.createElement(TYPING_TAG);
    element.setAttribute('src', '/api/typing/texts/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');

    const input = element.shadowRoot?.querySelector('.typing-input') as HTMLInputElement;
    input.blur();
    const copy = new KeyboardEvent('keydown', {
      key: 'c',
      code: 'KeyC',
      ctrlKey: true,
      bubbles: true,
      cancelable: true,
      composed: true,
    });
    document.dispatchEvent(copy);
    const alt = new KeyboardEvent('keydown', {
      key: 'a',
      code: 'KeyA',
      altKey: true,
      bubbles: true,
      cancelable: true,
      composed: true,
    });
    document.dispatchEvent(alt);

    expect(copy.defaultPrevented).toBe(false);
    expect(alt.defaultPrevented).toBe(false);
    expect(element.shadowRoot?.activeElement).not.toBe(input);
    expect(element.shadowRoot?.querySelector('.ch.is-current')?.textContent).toBe('к');
    expect(element.shadowRoot?.querySelector('.hud')?.textContent).toContain('Ошибки: 0');
  });

  it('lets a focused keyboard toggle keep Space for button activation', async () => {
    stubFetch(async () => jsonResponse(sample));
    const element = document.createElement(TYPING_TAG);
    element.setAttribute('src', '/api/typing/texts/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');

    const toggle = element.shadowRoot?.querySelector('.keyboard-toggle') as HTMLButtonElement;
    toggle.focus();
    const space = new KeyboardEvent('keydown', {
      key: ' ',
      code: 'Space',
      bubbles: true,
      cancelable: true,
      composed: true,
    });
    toggle.dispatchEvent(space);

    expect(space.defaultPrevented).toBe(false);
    expect(element.shadowRoot?.querySelector('.ch.is-current')?.textContent).toBe('к');
    expect(element.shadowRoot?.querySelector('.hud')?.textContent).toContain('Ошибки: 0');
  });

  it('refocuses the input after a non-interactive click until the text is finished', async () => {
    stubFetch(async () => jsonResponse(sample));
    const element = document.createElement(TYPING_TAG);
    element.setAttribute('src', '/api/typing/texts/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');

    const input = element.shadowRoot?.querySelector('.typing-input') as HTMLInputElement;
    const hud = element.shadowRoot?.querySelector('.hud') as HTMLElement;
    input.blur();
    hud.click();
    expect(element.shadowRoot?.activeElement).toBe(input);

    typeKey(input, 'к', 'KeyR');
    typeKey(input, 'о', 'KeyJ');
    typeKey(input, 'т', 'KeyN');
    await waitFor(
      () => element.shadowRoot?.querySelector('.summary h2')?.textContent === 'Текст завершён',
    );

    input.blur();
    hud.click();
    const box = element.shadowRoot?.querySelector('.typing-box');
    expect(box).toBeInstanceOf(HTMLElement);
    (box as HTMLElement).click();
    expect(element.shadowRoot?.activeElement).not.toBe(input);
  });

  it('keeps a shadow text selection instead of refocusing the input', async () => {
    stubFetch(async () => jsonResponse(sample));
    const element = document.createElement(TYPING_TAG);
    element.setAttribute('src', '/api/typing/texts/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');

    const shadow = element.shadowRoot as ShadowRoot & { getSelection?: () => Selection | null };
    const input = shadow.querySelector('.typing-input') as HTMLInputElement;
    const hud = shadow.querySelector('.hud') as HTMLElement;
    Object.defineProperty(shadow, 'getSelection', {
      configurable: true,
      value: () => ({ isCollapsed: false }),
    });

    input.blur();
    hud.click();
    expect(shadow.activeElement).not.toBe(input);
  });

  it('stops handling document keystrokes after the player is removed', async () => {
    stubFetch(async () => jsonResponse(sample));
    const element = document.createElement(TYPING_TAG);
    element.setAttribute('src', '/api/typing/texts/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');

    element.remove();
    const leftover = new KeyboardEvent('keydown', {
      key: 'к',
      code: 'KeyR',
      bubbles: true,
      cancelable: true,
      composed: true,
    });
    document.dispatchEvent(leftover);
    expect(leftover.defaultPrevented).toBe(false);
  });

  it('ignores held F2 repeats', async () => {
    stubFetch(async () => jsonResponse(sample));
    const element = document.createElement(TYPING_TAG);
    element.setAttribute('src', '/api/typing/texts/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');
    const input = element.shadowRoot?.querySelector('.typing-input') as HTMLInputElement;
    typeKey(input, 'F2', 'F2');
    const keyboard = element.shadowRoot?.querySelector('.keyboard-wrap') as HTMLElement;
    expect(keyboard.hidden).toBe(true);
    input.dispatchEvent(
      new KeyboardEvent('keydown', { key: 'F2', code: 'F2', bubbles: true, repeat: true }),
    );
    expect(keyboard.hidden).toBe(true);
  });
});

function typeKey(input: HTMLInputElement, key: string, code: string): void {
  input.dispatchEvent(
    new KeyboardEvent('keydown', { key, code, bubbles: true, cancelable: true, composed: true }),
  );
}
