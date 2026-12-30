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
  body: 'кот',
};

afterEach(() => {
  document.body.innerHTML = '';
  sessionStorage.clear();
  localStorage.clear();
});

describe('stepindev-typing', () => {
  it('renders a unified HUD card without catalog back navigation', async () => {
    stubFetch(async () => jsonResponse(sample));
    const element = document.createElement(TYPING_TAG);
    element.setAttribute('src', '/api/typing/texts/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');

    const hud = element.shadowRoot?.querySelector('.hud');
    expect(hud?.querySelector('.typing-header')).toBeInstanceOf(HTMLElement);
    expect(hud?.querySelector('.hud-stats')).toBeInstanceOf(HTMLElement);
    expect(hud?.querySelector('.typing-header .keyboard-toggle')).toBeInstanceOf(HTMLButtonElement);
    expect(hud?.querySelector('.typing-header .hands-toggle')).toBeInstanceOf(HTMLButtonElement);
    expect(hud?.querySelector('.typing-heading .lang-badge')?.textContent).toBe('RU');
    expect(hud?.querySelector('.typing-back')).toBeNull();
    expect(hud?.querySelector('.typing-header-sep')).toBeNull();
  });

  it('reserves HUD metric widths without polluting live text', async () => {
    stubFetch(async () => jsonResponse(sample));
    const element = document.createElement(TYPING_TAG);
    element.setAttribute('src', '/api/typing/texts/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');

    const stats = [...(element.shadowRoot?.querySelectorAll('.hud-stat') ?? [])];
    expect(stats.map((stat) => (stat as HTMLElement).dataset.reserve)).toEqual([
      'Скорость: 000 зн/мин',
      'Точность: 99.9%',
      'Ошибки: 000',
    ]);

    const hud = element.shadowRoot?.querySelector('.hud');
    expect(hud?.textContent).toContain('Ошибки: 0');
    expect(hud?.textContent).not.toContain('Ошибки: 000');
    expect(hud?.textContent).not.toContain('Скорость: 000 зн/мин');
    expect(hud?.textContent).not.toContain('Точность: 99.9%');

    const input = element.shadowRoot?.querySelector('.typing-input') as HTMLInputElement;
    typeKey(input, 'к', 'KeyR');
    typeKey(input, 'и', 'KeyB');
    expect(hud?.textContent).toContain('Ошибки: 1');
    expect(hud?.textContent).not.toContain('Ошибки: 0');
    expect(hud?.textContent).not.toContain('Ошибки: 000');
  });

  it('shows speed in зн/мин without WPM for English texts', async () => {
    const englishSample: StudentTypingTextDocument = {
      ...sample,
      title: 'Cat',
      language: 'en',
      body: 'cat',
    };
    stubFetch(async () => jsonResponse(englishSample));
    const element = document.createElement(TYPING_TAG);
    element.setAttribute('src', '/api/typing/texts/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Cat');

    const hud = element.shadowRoot?.querySelector('.hud');
    expect(hud?.textContent).toContain('зн/мин');
    expect(hud?.textContent).not.toContain('WPM');

    const input = element.shadowRoot?.querySelector('.typing-input') as HTMLInputElement;
    typeKey(input, 'c', 'KeyC');
    typeKey(input, 'a', 'KeyA');
    typeKey(input, 't', 'KeyT');
    await waitFor(
      () => element.shadowRoot?.querySelector('.summary h2')?.textContent === 'Текст завершён',
    );
    expect(hud?.textContent).toContain('зн/мин');
    expect(hud?.textContent).not.toContain('WPM');
    expect(element.shadowRoot?.querySelector('.summary')?.textContent).not.toContain('WPM');
  });

  it('mounts with keyboard enabled by default, blocks mistakes, and shows the summary', async () => {
    stubFetch(async () => jsonResponse(sample));
    const element = document.createElement(TYPING_TAG);
    element.setAttribute('src', '/api/typing/texts/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');

    const stage = element.shadowRoot?.querySelector('.typing-stage') as HTMLElement;
    const keyboardWrap = element.shadowRoot?.querySelector('.keyboard-wrap') as HTMLElement;
    const leftHand = element.shadowRoot?.querySelector('.hand-left') as HTMLElement;
    const rightHand = element.shadowRoot?.querySelector('.hand-right') as HTMLElement;
    expect(stage.hidden).toBe(false);
    expect(keyboardWrap.hidden).toBe(false);
    expect(leftHand.hidden).toBe(false);
    expect(rightHand.hidden).toBe(false);
    expect(element.shadowRoot?.querySelector('.keyboard')).toBeInstanceOf(HTMLElement);
    expect(leftHand.querySelector('.hand-svg')).toBeInstanceOf(SVGSVGElement);
    expect(rightHand.querySelector('.hand-svg')).toBeInstanceOf(SVGSVGElement);
    expect(element.shadowRoot?.querySelector('.hand-dot.is-active')).toBeInstanceOf(SVGElement);
    expect(element.shadowRoot?.querySelector('.typing-caret')).toBeInstanceOf(HTMLElement);
    expect(element.shadowRoot?.querySelector('.keyboard-toggle')?.classList.contains('is-on')).toBe(
      true,
    );
    expect(element.shadowRoot?.querySelector('.hands-toggle')?.classList.contains('is-on')).toBe(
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
    expect(stage.hidden).toBe(true);
    expect(keyboardWrap.hidden).toBe(true);
    expect(leftHand.hidden).toBe(true);
    expect(rightHand.hidden).toBe(true);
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

  it('shows the layout banner immediately on a wrong-layout press without counting an error', async () => {
    stubFetch(async () => jsonResponse(sample));
    const element = document.createElement(TYPING_TAG);
    element.setAttribute('src', '/api/typing/texts/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');
    const input = element.shadowRoot?.querySelector('.typing-input') as HTMLInputElement;
    const banner = element.shadowRoot?.querySelector('.layout-banner') as HTMLElement;
    const box = element.shadowRoot?.querySelector('.typing-box') as HTMLElement;

    typeKey(input, 'r', 'KeyR');
    expect(banner.hidden).toBe(false);
    expect(banner.getAttribute('role')).toBe('status');
    expect(banner.textContent).toContain('переключите на RU');
    expect(banner.textContent).not.toContain('Alt+Shift');
    expect(banner.textContent).not.toContain('Win+Space');
    expect(element.shadowRoot?.querySelector('.hud')?.textContent).toContain('Ошибки: 0');
    expect(
      element.shadowRoot?.querySelector('.ch.is-current')?.classList.contains('is-wrong'),
    ).toBe(false);
    expect(box.classList.contains('has-error')).toBe(false);
    expect(box.classList.contains('is-shake')).toBe(false);
    expect(element.shadowRoot?.querySelector('.key.is-wrong')).toBeNull();

    typeKey(input, 'x', 'KeyX');
    expect(banner.hidden).toBe(false);
    expect(element.shadowRoot?.querySelector('.hud')?.textContent).toContain('Ошибки: 0');

    typeKey(input, 'к', 'KeyR');
    expect(banner.hidden).toBe(true);
    expect(banner.textContent).toBe('');
    expect(element.shadowRoot?.querySelector('.ch.is-current')?.textContent).toBe('о');

    typeKey(input, 'j', 'KeyJ');
    expect(banner.hidden).toBe(false);
    expect(banner.textContent).toContain('переключите на RU');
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
    expect(sessionStorage.getItem('stepindev-typing-keyboard')).toBe('0');
    expect(localStorage.getItem('stepindev-typing-keyboard')).toBeNull();

    const input = element.shadowRoot?.querySelector('.typing-input');
    expect(element.shadowRoot?.activeElement).toBe(input);
    typeKey(input as HTMLInputElement, 'к', 'KeyR');
    expect(element.shadowRoot?.querySelector('.ch.is-current')?.textContent).toBe('о');

    toggle.click();
    expect(keyboard.hidden).toBe(false);
    expect(sessionStorage.getItem('stepindev-typing-keyboard')).toBe('1');
    expect(localStorage.getItem('stepindev-typing-keyboard')).toBeNull();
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

  it('does not toggle keyboard or hands on F2 or F3', async () => {
    stubFetch(async () => jsonResponse(sample));
    const element = document.createElement(TYPING_TAG);
    element.setAttribute('src', '/api/typing/texts/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');

    const input = element.shadowRoot?.querySelector('.typing-input') as HTMLInputElement;
    const keyboard = element.shadowRoot?.querySelector('.keyboard-wrap') as HTMLElement;
    const leftHand = element.shadowRoot?.querySelector('.hand-left') as HTMLElement;
    const rightHand = element.shadowRoot?.querySelector('.hand-right') as HTMLElement;

    const f2 = new KeyboardEvent('keydown', {
      key: 'F2',
      code: 'F2',
      bubbles: true,
      cancelable: true,
      composed: true,
    });
    const f3 = new KeyboardEvent('keydown', {
      key: 'F3',
      code: 'F3',
      bubbles: true,
      cancelable: true,
      composed: true,
    });
    input.dispatchEvent(f2);
    input.dispatchEvent(f3);

    expect(f2.defaultPrevented).toBe(false);
    expect(f3.defaultPrevented).toBe(false);
    expect(keyboard.hidden).toBe(false);
    expect(leftHand.hidden).toBe(false);
    expect(rightHand.hidden).toBe(false);
  });

  it('toggles hands independently, supports hands-only mode, and hides stage when both are off', async () => {
    stubFetch(async () => jsonResponse(sample));
    const element = document.createElement(TYPING_TAG);
    element.setAttribute('src', '/api/typing/texts/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');

    const stage = element.shadowRoot?.querySelector('.typing-stage') as HTMLElement;
    const keyboard = element.shadowRoot?.querySelector('.keyboard-wrap') as HTMLElement;
    const leftHand = element.shadowRoot?.querySelector('.hand-left') as HTMLElement;
    const rightHand = element.shadowRoot?.querySelector('.hand-right') as HTMLElement;
    const keyboardBtn = element.shadowRoot?.querySelector('.keyboard-toggle') as HTMLButtonElement;
    const handsBtn = element.shadowRoot?.querySelector('.hands-toggle') as HTMLButtonElement;
    const input = element.shadowRoot?.querySelector('.typing-input') as HTMLInputElement;

    handsBtn.click();
    expect(leftHand.hidden).toBe(true);
    expect(rightHand.hidden).toBe(true);
    expect(keyboard.hidden).toBe(false);
    expect(stage.hidden).toBe(false);
    expect(sessionStorage.getItem('stepindev-typing-hands')).toBe('0');
    expect(localStorage.getItem('stepindev-typing-hands')).toBeNull();
    expect(element.shadowRoot?.activeElement).toBe(input);

    handsBtn.click();
    keyboardBtn.click();
    expect(keyboard.hidden).toBe(true);
    expect(leftHand.hidden).toBe(false);
    expect(rightHand.hidden).toBe(false);
    expect(stage.hidden).toBe(false);
    expect(stage.classList.contains('has-hands')).toBe(true);
    expect(stage.classList.contains('has-keyboard')).toBe(false);

    handsBtn.click();
    expect(stage.hidden).toBe(true);
  });

  it('lets a focused hands toggle keep Space for button activation', async () => {
    stubFetch(async () => jsonResponse(sample));
    const element = document.createElement(TYPING_TAG);
    element.setAttribute('src', '/api/typing/texts/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');

    const toggle = element.shadowRoot?.querySelector('.hands-toggle') as HTMLButtonElement;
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
});

function typeKey(input: HTMLInputElement, key: string, code: string): void {
  input.dispatchEvent(
    new KeyboardEvent('keydown', { key, code, bubbles: true, cancelable: true, composed: true }),
  );
}
