import { afterEach, describe, expect, it, vi } from 'vitest';
import { CROSSWORD_TAG } from '../constants';
import { jsonResponse, stubFetch, waitFor } from '../test/player-harness';
import type { CrosswordDocument } from './crossword-document';
import { defineCrosswordElement } from './crossword-element';
import { lettersStorageKey } from './crossword-state';

defineCrosswordElement();

const sample: CrosswordDocument = {
  id: 'play-cat',
  title: 'Кот',
  rows: 1,
  columns: 3,
  across: [{ number: 1, row: 0, column: 0, answer: 'КОТ', clue: 'животное' }],
  down: [],
};

const crossing: CrosswordDocument = {
  id: 'play-cross',
  title: 'Пересечение',
  rows: 3,
  columns: 3,
  across: [{ number: 1, row: 0, column: 0, answer: 'КОТ', clue: 'животное' }],
  down: [{ number: 2, row: 0, column: 0, answer: 'КИТ', clue: 'млекопитающее' }],
};

afterEach(() => {
  document.body.innerHTML = '';
  sessionStorage.clear();
  localStorage.clear();
});

describe('stepindev-crossword', () => {
  it('fetches, renders, accepts typing, and shows completion', async () => {
    stubFetch(async () => jsonResponse(sample));

    const element = document.createElement(CROSSWORD_TAG);
    element.setAttribute('src', '/api/crosswords/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');

    expect(element.shadowRoot?.querySelector('.crossword')).toBeInstanceOf(HTMLElement);
    expect(element.shadowRoot?.querySelector('.letter-input')).toBeInstanceOf(HTMLInputElement);
    const board = element.shadowRoot?.querySelector('.board') as HTMLElement | null;
    expect(board?.querySelectorAll('.cell:not(.block)')).toHaveLength(3);
    expect(board?.style.getPropertyValue('--cols')).toBe('3');
    const lists = element.shadowRoot?.querySelector('.clue-lists');

    typeLetters(element.shadowRoot, ['к', 'о', 'т']);

    await waitFor(
      () =>
        element.shadowRoot?.querySelector('.status:not([hidden])')?.textContent ===
        'Кроссворд разгадан!',
    );
    expect(element.shadowRoot?.querySelector('.clue-lists')).toBe(lists);
    expect(sessionStorage.getItem(lettersStorageKey(sample.id))).toContain('К');
    expect(localStorage.getItem(lettersStorageKey(sample.id))).toBeNull();
  });

  it('types a letter once when keydown bubbles from the input', async () => {
    stubFetch(async () => jsonResponse(sample));

    const element = document.createElement(CROSSWORD_TAG);
    element.setAttribute('src', '/api/crosswords/ABCDEF');
    document.body.append(element);
    await waitFor(
      () => element.shadowRoot?.querySelector('.letter-input') instanceof HTMLInputElement,
    );

    const input = element.shadowRoot?.querySelector('.letter-input');
    input?.dispatchEvent(
      new KeyboardEvent('keydown', { key: 'к', bubbles: true, cancelable: true }),
    );
    input?.dispatchEvent(
      new InputEvent('beforeinput', {
        inputType: 'insertText',
        data: 'к',
        bubbles: true,
        cancelable: true,
      }),
    );

    const letters = [...(element.shadowRoot?.querySelectorAll('.cell-letter') ?? [])].map(
      (node) => node.textContent,
    );
    expect(letters).toEqual(['К', '', '']);
  });

  it('does not type twice when beforeinput data and input.value both carry the letter', async () => {
    stubFetch(async () => jsonResponse(sample));

    const element = document.createElement(CROSSWORD_TAG);
    element.setAttribute('src', '/api/crosswords/ABCDEF');
    document.body.append(element);
    await waitFor(
      () => element.shadowRoot?.querySelector('.letter-input') instanceof HTMLInputElement,
    );

    const input = element.shadowRoot?.querySelector('.letter-input') as HTMLInputElement;
    input.value = 'к';
    input.dispatchEvent(
      new InputEvent('beforeinput', {
        inputType: 'insertText',
        data: 'к',
        bubbles: true,
        cancelable: true,
      }),
    );
    input.dispatchEvent(new InputEvent('input', { inputType: 'insertText', bubbles: true }));

    const letters = [...(element.shadowRoot?.querySelectorAll('.cell-letter') ?? [])].map(
      (node) => node.textContent,
    );
    expect(letters).toEqual(['К', '', '']);
  });

  it('accepts a later input.value insert after a canceled beforeinput with no input event', async () => {
    stubFetch(async () => jsonResponse(sample));

    const element = document.createElement(CROSSWORD_TAG);
    element.setAttribute('src', '/api/crosswords/ABCDEF');
    document.body.append(element);
    await waitFor(
      () => element.shadowRoot?.querySelector('.letter-input') instanceof HTMLInputElement,
    );

    const input = element.shadowRoot?.querySelector('.letter-input') as HTMLInputElement;
    input.dispatchEvent(
      new InputEvent('beforeinput', {
        inputType: 'insertText',
        data: 'к',
        bubbles: true,
        cancelable: true,
      }),
    );
    await Promise.resolve();
    input.value = 'о';
    input.dispatchEvent(new InputEvent('input', { inputType: 'insertText', bubbles: true }));

    const letters = [...(element.shadowRoot?.querySelectorAll('.cell-letter') ?? [])].map(
      (node) => node.textContent,
    );
    expect(letters).toEqual(['К', 'О', '']);
  });

  it('does not type twice when a delayed input carries the same beforeinput letter', async () => {
    stubFetch(async () => jsonResponse(sample));

    const element = document.createElement(CROSSWORD_TAG);
    element.setAttribute('src', '/api/crosswords/ABCDEF');
    document.body.append(element);
    await waitFor(
      () => element.shadowRoot?.querySelector('.letter-input') instanceof HTMLInputElement,
    );

    const input = element.shadowRoot?.querySelector('.letter-input') as HTMLInputElement;
    input.dispatchEvent(
      new InputEvent('beforeinput', {
        inputType: 'insertText',
        data: 'к',
        bubbles: true,
        cancelable: true,
      }),
    );
    await Promise.resolve();
    input.value = 'к';
    input.dispatchEvent(new InputEvent('input', { inputType: 'insertText', bubbles: true }));

    const letters = [...(element.shadowRoot?.querySelectorAll('.cell-letter') ?? [])].map(
      (node) => node.textContent,
    );
    expect(letters).toEqual(['К', '', '']);
  });

  it('ignores a late input echo after the next beforeinput has already replaced the guard', async () => {
    stubFetch(async () => jsonResponse(sample));

    const element = document.createElement(CROSSWORD_TAG);
    element.setAttribute('src', '/api/crosswords/ABCDEF');
    document.body.append(element);
    await waitFor(
      () => element.shadowRoot?.querySelector('.letter-input') instanceof HTMLInputElement,
    );

    const input = element.shadowRoot?.querySelector('.letter-input') as HTMLInputElement;
    input.dispatchEvent(
      new InputEvent('beforeinput', {
        inputType: 'insertText',
        data: 'к',
        bubbles: true,
        cancelable: true,
      }),
    );
    input.dispatchEvent(
      new InputEvent('beforeinput', {
        inputType: 'insertText',
        data: 'о',
        bubbles: true,
        cancelable: true,
      }),
    );
    await Promise.resolve();
    input.value = 'к';
    input.dispatchEvent(new InputEvent('input', { inputType: 'insertText', bubbles: true }));
    input.value = 'о';
    input.dispatchEvent(new InputEvent('input', { inputType: 'insertText', bubbles: true }));

    const letters = [...(element.shadowRoot?.querySelectorAll('.cell-letter') ?? [])].map(
      (node) => node.textContent,
    );
    expect(letters).toEqual(['К', 'О', '']);
  });

  it('types each character from a swipe beforeinput', async () => {
    stubFetch(async () => jsonResponse(sample));

    const element = document.createElement(CROSSWORD_TAG);
    element.setAttribute('src', '/api/crosswords/ABCDEF');
    document.body.append(element);
    await waitFor(
      () => element.shadowRoot?.querySelector('.letter-input') instanceof HTMLInputElement,
    );

    const input = element.shadowRoot?.querySelector('.letter-input');
    input?.dispatchEvent(
      new InputEvent('beforeinput', {
        inputType: 'insertText',
        data: 'кот',
        bubbles: true,
        cancelable: true,
      }),
    );

    const letters = [...(element.shadowRoot?.querySelectorAll('.cell-letter') ?? [])].map(
      (node) => node.textContent,
    );
    expect(letters).toEqual(['К', 'О', 'Т']);
  });

  it('does not toggle direction when the overlay is clicked to focus', async () => {
    stubFetch(async () => jsonResponse(crossing));

    const element = document.createElement(CROSSWORD_TAG);
    element.setAttribute('src', '/api/crosswords/ABCDEF');
    document.body.append(element);
    await waitFor(
      () => element.shadowRoot?.querySelector('.letter-input') instanceof HTMLInputElement,
    );

    const checkButton = element.shadowRoot?.querySelector(
      '[data-action="check"]',
    ) as HTMLButtonElement;
    const input = element.shadowRoot?.querySelector('.letter-input') as HTMLInputElement;
    checkButton.focus();
    input.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }));
    input.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true }));

    expect(element.shadowRoot?.querySelector('.clue-banner-meta')?.textContent).toContain(
      'по горизонтали',
    );
  });

  it('scrolls the clue list container without calling scrollIntoView', async () => {
    stubFetch(async () => jsonResponse(crossing));

    const element = document.createElement(CROSSWORD_TAG);
    element.setAttribute('src', '/api/crosswords/ABCDEF');
    document.body.append(element);
    await waitFor(
      () => element.shadowRoot?.querySelector('[data-clue="down:2"]') instanceof HTMLButtonElement,
    );

    const list = element.shadowRoot?.querySelector('.clue-lists') as HTMLElement;
    const downClue = element.shadowRoot?.querySelector('[data-clue="down:2"]') as HTMLButtonElement;
    const scrollIntoView = vi.fn();
    downClue.scrollIntoView = scrollIntoView;
    Object.defineProperty(list, 'scrollHeight', { value: 400, configurable: true });
    Object.defineProperty(list, 'clientHeight', { value: 100, configurable: true });
    list.getBoundingClientRect = () => new DOMRect(0, 0, 200, 100);
    downClue.getBoundingClientRect = () => new DOMRect(0, 140, 200, 40);

    const downOnly = element.shadowRoot?.querySelector(
      '.cell[data-row="1"][data-column="0"]',
    ) as HTMLButtonElement;
    downOnly.click();

    expect(downClue.classList.contains('is-active')).toBe(true);
    expect(scrollIntoView).not.toHaveBeenCalled();
    expect(list.scrollTop).toBe(80);
  });

  it('toggles direction when the focused overlay is clicked again', async () => {
    stubFetch(async () => jsonResponse(crossing));

    const element = document.createElement(CROSSWORD_TAG);
    element.setAttribute('src', '/api/crosswords/ABCDEF');
    document.body.append(element);
    await waitFor(
      () => element.shadowRoot?.querySelector('.letter-input') instanceof HTMLInputElement,
    );

    const input = element.shadowRoot?.querySelector('.letter-input') as HTMLInputElement;
    input.focus();
    input.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }));
    input.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true }));

    expect(element.shadowRoot?.querySelector('.clue-banner-meta')?.textContent).toContain(
      'по вертикали',
    );
  });

  it('deletes a letter once when Backspace keydown and beforeinput both fire', async () => {
    stubFetch(async () => jsonResponse(sample));

    const element = document.createElement(CROSSWORD_TAG);
    element.setAttribute('src', '/api/crosswords/ABCDEF');
    document.body.append(element);
    await waitFor(
      () => element.shadowRoot?.querySelector('.letter-input') instanceof HTMLInputElement,
    );

    typeLetters(element.shadowRoot, ['к', 'о']);
    const input = element.shadowRoot?.querySelector('.letter-input');
    input?.dispatchEvent(
      new KeyboardEvent('keydown', { key: 'Backspace', bubbles: true, cancelable: true }),
    );
    input?.dispatchEvent(
      new InputEvent('beforeinput', {
        inputType: 'deleteContentBackward',
        bubbles: true,
        cancelable: true,
      }),
    );

    const letters = [...(element.shadowRoot?.querySelectorAll('.cell-letter') ?? [])].map(
      (node) => node.textContent,
    );
    expect(letters).toEqual(['К', '', '']);
  });

  it('types from input.value when beforeinput has no data', async () => {
    stubFetch(async () => jsonResponse(sample));

    const element = document.createElement(CROSSWORD_TAG);
    element.setAttribute('src', '/api/crosswords/ABCDEF');
    document.body.append(element);
    await waitFor(
      () => element.shadowRoot?.querySelector('.letter-input') instanceof HTMLInputElement,
    );

    const input = element.shadowRoot?.querySelector('.letter-input') as HTMLInputElement;
    input.value = 'к';
    input.dispatchEvent(new InputEvent('input', { inputType: 'insertText', bubbles: true }));

    const letters = [...(element.shadowRoot?.querySelectorAll('.cell-letter') ?? [])].map(
      (node) => node.textContent,
    );
    expect(letters).toEqual(['К', '', '']);
    expect(input.value).toBe('');
  });

  it('repositions the letter overlay when the board is resized', async () => {
    const originalResizeObserver = globalThis.ResizeObserver;
    let notify: (() => void) | undefined;
    class FakeResizeObserver {
      constructor(private readonly callback: ResizeObserverCallback) {}

      observe(): void {
        notify = () => {
          this.callback([], this);
        };
      }

      unobserve(): void {}

      disconnect(): void {
        notify = undefined;
      }
    }

    stubFetch(async () => jsonResponse(sample));
    globalThis.ResizeObserver = FakeResizeObserver as typeof ResizeObserver;

    try {
      const element = document.createElement(CROSSWORD_TAG);
      element.setAttribute('src', '/api/crosswords/ABCDEF');
      document.body.append(element);
      await waitFor(
        () => element.shadowRoot?.querySelector('.letter-input') instanceof HTMLInputElement,
      );

      const input = element.shadowRoot?.querySelector('.letter-input') as HTMLInputElement;
      const cell = element.shadowRoot?.querySelector('.cell.cursor') as HTMLElement;
      input.style.left = '40px';
      input.style.top = '40px';
      notify?.();
      expect(input.style.left).toBe(`${cell.offsetLeft}px`);
      expect(input.style.top).toBe(`${cell.offsetTop}px`);
      const banner = element.shadowRoot?.querySelector('.clue-banner') as HTMLElement;
      const clearance = Math.ceil(banner.getBoundingClientRect().height) + 8;
      expect(cell.style.scrollMarginTop).toBe(`${clearance}px`);
    } finally {
      globalThis.ResizeObserver = originalResizeObserver;
    }
  });

  it('scrolls the cursor out from under the sticky banner when scroll-margin is ignored', async () => {
    const scrollBy = vi.spyOn(globalThis, 'scrollBy').mockImplementation(() => undefined);
    const rects = vi.spyOn(Element.prototype, 'getBoundingClientRect').mockImplementation(function (
      this: Element,
    ) {
      if (this.classList.contains('clue-banner')) {
        return new DOMRect(0, 0, 300, 80);
      }

      if (this.classList.contains('cell')) {
        return new DOMRect(0, 20, 32, 32);
      }

      return new DOMRect();
    });
    stubFetch(async () => jsonResponse(sample));

    try {
      const element = document.createElement(CROSSWORD_TAG);
      element.setAttribute('src', '/api/crosswords/ABCDEF');
      document.body.append(element);
      await waitFor(
        () => element.shadowRoot?.querySelector('.letter-input') instanceof HTMLInputElement,
      );

      typeLetters(element.shadowRoot, ['к']);
      expect(scrollBy).toHaveBeenCalledWith(0, -68);
    } finally {
      scrollBy.mockRestore();
      rects.mockRestore();
    }
  });

  it('types from beforeinput on the hidden field', async () => {
    stubFetch(async () => jsonResponse(sample));

    const element = document.createElement(CROSSWORD_TAG);
    element.setAttribute('src', '/api/crosswords/ABCDEF');
    document.body.append(element);
    await waitFor(
      () => element.shadowRoot?.querySelector('.letter-input') instanceof HTMLInputElement,
    );

    const input = element.shadowRoot?.querySelector('.letter-input');
    input?.dispatchEvent(
      new InputEvent('beforeinput', { inputType: 'insertText', data: 'к', bubbles: true }),
    );
    await waitFor(() => element.shadowRoot?.querySelector('.cell-letter')?.textContent === 'К');
  });

  it('restores letters from sessionStorage on a second mount', async () => {
    stubFetch(async () => jsonResponse(sample));

    const first = document.createElement(CROSSWORD_TAG);
    first.setAttribute('src', '/api/crosswords/ABCDEF');
    document.body.append(first);
    await waitFor(() => first.shadowRoot?.querySelector('h1')?.textContent === 'Кот');
    typeLetters(first.shadowRoot, ['к']);
    await waitFor(
      () => sessionStorage.getItem(lettersStorageKey(sample.id))?.includes('К') === true,
    );

    first.remove();
    const second = document.createElement(CROSSWORD_TAG);
    second.setAttribute('src', '/api/crosswords/ABCDEF');
    document.body.append(second);
    await waitFor(() => second.shadowRoot?.querySelector('.cell-letter')?.textContent === 'К');
  });

  it('keeps the current word highlighted after cells are marked correct or wrong', async () => {
    stubFetch(async () => jsonResponse(sample));

    const element = document.createElement(CROSSWORD_TAG);
    element.setAttribute('src', '/api/crosswords/ABCDEF');
    document.body.append(element);
    await waitFor(
      () => element.shadowRoot?.querySelector('[data-action="check"]') instanceof HTMLButtonElement,
    );

    typeLetters(element.shadowRoot, ['к', 'х']);
    const checkButton = element.shadowRoot?.querySelector(
      '[data-action="check"]',
    ) as HTMLButtonElement;
    checkButton.click();

    const cells = [...(element.shadowRoot?.querySelectorAll('.cell:not(.block)') ?? [])];
    expect(cells[0]?.classList.contains('correct')).toBe(true);
    expect(cells[0]?.classList.contains('active-word')).toBe(true);
    expect(cells[1]?.classList.contains('wrong')).toBe(true);
    expect(cells[1]?.classList.contains('active-word')).toBe(true);
    expect(cells[2]?.classList.contains('active-word')).toBe(true);
    expect(cells[2]?.classList.contains('correct')).toBe(false);
    expect(cells[2]?.classList.contains('wrong')).toBe(false);
  });

  it('marks a hinted letter correct after leaving the word', async () => {
    stubFetch(async () => jsonResponse(crossing));

    const element = document.createElement(CROSSWORD_TAG);
    element.setAttribute('src', '/api/crosswords/ABCDEF');
    document.body.append(element);
    await waitFor(
      () => element.shadowRoot?.querySelector('[data-action="hint"]') instanceof HTMLButtonElement,
    );

    const acrossOnly = element.shadowRoot?.querySelector(
      '.cell[data-row="0"][data-column="1"]',
    ) as HTMLButtonElement;
    acrossOnly.click();
    const hintButton = element.shadowRoot?.querySelector(
      '[data-action="hint"]',
    ) as HTMLButtonElement;
    hintButton.click();
    expect(acrossOnly.classList.contains('correct')).toBe(true);
    expect(acrossOnly.classList.contains('active-word')).toBe(true);

    const downOnly = element.shadowRoot?.querySelector(
      '.cell[data-row="1"][data-column="0"]',
    ) as HTMLButtonElement;
    downOnly.click();
    expect(acrossOnly.classList.contains('correct')).toBe(true);
    expect(acrossOnly.classList.contains('active-word')).toBe(false);
    expect(acrossOnly.querySelector('.cell-letter')?.textContent).toBe('О');
  });

  it('keeps action buttons focused after check', async () => {
    stubFetch(async () => jsonResponse(sample));

    const element = document.createElement(CROSSWORD_TAG);
    element.setAttribute('src', '/api/crosswords/ABCDEF');
    document.body.append(element);
    await waitFor(
      () => element.shadowRoot?.querySelector('[data-action="check"]') instanceof HTMLButtonElement,
    );

    const checkButton = element.shadowRoot?.querySelector(
      '[data-action="check"]',
    ) as HTMLButtonElement;
    checkButton.focus();
    checkButton.click();
    expect(element.shadowRoot?.activeElement).toBe(checkButton);
  });

  it('shows an error when the document cannot be loaded', async () => {
    stubFetch(async () => new Response('missing', { status: 404 }));

    const element = document.createElement(CROSSWORD_TAG);
    element.setAttribute('src', '/api/crosswords/ZZZZZZ');
    document.body.append(element);
    await waitFor(() =>
      Boolean(element.shadowRoot?.querySelector('.status.error')?.textContent?.includes('404')),
    );
  });

  it('leaves a pipe table in a clue as plain text', async () => {
    const tableClue = '| A | B |\n| --- | --- |\n| 1 | 0 |';
    const withTableClue: CrosswordDocument = {
      ...sample,
      across: [{ number: 1, row: 0, column: 0, answer: 'КОТ', clue: tableClue }],
    };
    stubFetch(async () => jsonResponse(withTableClue));

    const element = document.createElement(CROSSWORD_TAG);
    element.setAttribute('src', '/api/crosswords/ABCDEF');
    document.body.append(element);
    await waitFor(
      () =>
        element.shadowRoot?.querySelector('[data-clue="across:1"]') instanceof HTMLButtonElement,
    );

    const item = element.shadowRoot?.querySelector('[data-clue="across:1"]');
    expect(item?.querySelector('table')).toBeNull();
    expect(item?.textContent).toContain(tableClue);
  });

  it('styles inline code in crossword clues', async () => {
    const withInline: CrosswordDocument = {
      ...sample,
      across: [{ number: 1, row: 0, column: 0, answer: 'КОТ', clue: 'животное `КОТ`' }],
    };
    stubFetch(async () => jsonResponse(withInline));

    const element = document.createElement(CROSSWORD_TAG);
    element.setAttribute('src', '/api/crosswords/ABCDEF');
    document.body.append(element);
    await waitFor(
      () => element.shadowRoot?.querySelector('.prompt code.inline') instanceof HTMLElement,
    );

    const code = element.shadowRoot?.querySelector('.prompt code.inline');
    expect(code?.textContent).toBe('КОТ');
    const sheet = element.shadowRoot?.querySelector('style')?.textContent ?? '';
    expect(sheet).toContain('.inline');
    expect(sheet).toContain('--inline-bg');
  });
});

function typeLetters(root: ShadowRoot | null | undefined, keys: string[]): void {
  const input = root?.querySelector('.letter-input');
  for (const key of keys) {
    input?.dispatchEvent(
      new InputEvent('beforeinput', {
        inputType: 'insertText',
        data: key,
        bubbles: true,
        cancelable: true,
      }),
    );
  }
}
