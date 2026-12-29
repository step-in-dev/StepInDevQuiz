import { afterEach, describe, expect, it, vi } from 'vitest';
import { CROSSWORD_TAG } from '../constants';
import { mountCrossword, readCrosswordLetters, typeLetters } from '../test/crossword-harness';
import { clearPlayerDom, stubFetch, waitFor } from '../test/player-harness';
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

afterEach(clearPlayerDom);

describe('stepindev-crossword', () => {
  it('fetches, renders, accepts typing, and shows completion', async () => {
    const { root } = await mountCrossword(sample, '/api/crosswords/ABCDEF');

    expect(root.querySelector('h1')?.textContent).toBe('Кот');
    expect(root.querySelector('.crossword')).toBeInstanceOf(HTMLElement);
    expect(root.querySelector('.letter-input')).toBeInstanceOf(HTMLInputElement);
    const board = root.querySelector('.board') as HTMLElement | null;
    expect(board?.querySelectorAll('.cell:not(.block)')).toHaveLength(3);
    expect(board?.style.getPropertyValue('--cols')).toBe('3');
    const lists = root.querySelector('.clue-lists');

    typeLetters(root, ['к', 'о', 'т']);

    await waitFor(
      () => root.querySelector('.status:not([hidden])')?.textContent === 'Кроссворд разгадан!',
    );
    expect(root.querySelector('.clue-lists')).toBe(lists);
    expect(sessionStorage.getItem(lettersStorageKey(sample.id))).toContain('К');
    expect(localStorage.getItem(lettersStorageKey(sample.id))).toBeNull();
  });

  it('types a letter once when keydown bubbles from the input', async () => {
    const { root, input } = await mountCrossword(sample, '/api/crosswords/ABCDEF');

    input.dispatchEvent(
      new KeyboardEvent('keydown', { key: 'к', bubbles: true, cancelable: true }),
    );
    typeLetters(root, ['к']);

    expect(readCrosswordLetters(root)).toEqual(['К', '', '']);
  });

  it('does not type twice when beforeinput data and input.value both carry the letter', async () => {
    const { root, input } = await mountCrossword(sample, '/api/crosswords/ABCDEF');

    input.value = 'к';
    typeLetters(root, ['к']);
    input.dispatchEvent(new InputEvent('input', { inputType: 'insertText', bubbles: true }));

    expect(readCrosswordLetters(root)).toEqual(['К', '', '']);
  });

  it('accepts a later input.value insert after a canceled beforeinput with no input event', async () => {
    const { root, input } = await mountCrossword(sample, '/api/crosswords/ABCDEF');

    typeLetters(root, ['к']);
    await Promise.resolve();
    input.value = 'о';
    input.dispatchEvent(new InputEvent('input', { inputType: 'insertText', bubbles: true }));

    expect(readCrosswordLetters(root)).toEqual(['К', 'О', '']);
  });

  it('does not type twice when a delayed input carries the same beforeinput letter', async () => {
    const { root, input } = await mountCrossword(sample, '/api/crosswords/ABCDEF');

    typeLetters(root, ['к']);
    await Promise.resolve();
    input.value = 'к';
    input.dispatchEvent(new InputEvent('input', { inputType: 'insertText', bubbles: true }));

    expect(readCrosswordLetters(root)).toEqual(['К', '', '']);
  });

  it('ignores a late input echo after the next beforeinput has already replaced the guard', async () => {
    const { root, input } = await mountCrossword(sample, '/api/crosswords/ABCDEF');

    typeLetters(root, ['к', 'о']);
    await Promise.resolve();
    input.value = 'к';
    input.dispatchEvent(new InputEvent('input', { inputType: 'insertText', bubbles: true }));
    input.value = 'о';
    input.dispatchEvent(new InputEvent('input', { inputType: 'insertText', bubbles: true }));

    expect(readCrosswordLetters(root)).toEqual(['К', 'О', '']);
  });

  it('types each character from a swipe beforeinput', async () => {
    const { root } = await mountCrossword(sample, '/api/crosswords/ABCDEF');

    typeLetters(root, ['кот']);

    expect(readCrosswordLetters(root)).toEqual(['К', 'О', 'Т']);
  });

  it('does not toggle direction when the overlay is clicked to focus', async () => {
    const { root, input } = await mountCrossword(crossing, '/api/crosswords/ABCDEF');

    const checkButton = root.querySelector('[data-action="check"]') as HTMLButtonElement;
    checkButton.focus();
    input.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }));
    input.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true }));

    expect(root.querySelector('.clue-banner-meta')?.textContent).toContain('по горизонтали');
  });

  it('scrolls the clue list container without calling scrollIntoView', async () => {
    const { root } = await mountCrossword(crossing, '/api/crosswords/ABCDEF');

    const list = root.querySelector('.clue-lists') as HTMLElement;
    const downClue = root.querySelector('[data-clue="down:2"]') as HTMLButtonElement;
    const scrollIntoView = vi.fn();
    downClue.scrollIntoView = scrollIntoView;
    Object.defineProperty(list, 'scrollHeight', { value: 400, configurable: true });
    Object.defineProperty(list, 'clientHeight', { value: 100, configurable: true });
    list.getBoundingClientRect = () => new DOMRect(0, 0, 200, 100);
    downClue.getBoundingClientRect = () => new DOMRect(0, 140, 200, 40);

    const downOnly = root.querySelector(
      '.cell[data-row="1"][data-column="0"]',
    ) as HTMLButtonElement;
    downOnly.click();

    expect(downClue.classList.contains('is-active')).toBe(true);
    expect(scrollIntoView).not.toHaveBeenCalled();
    expect(list.scrollTop).toBe(80);
  });

  it('toggles direction when the focused overlay is clicked again', async () => {
    const { root, input } = await mountCrossword(crossing, '/api/crosswords/ABCDEF');

    input.focus();
    input.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }));
    input.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true }));

    expect(root.querySelector('.clue-banner-meta')?.textContent).toContain('по вертикали');
  });

  it('deletes a letter once when Backspace keydown and beforeinput both fire', async () => {
    const { root, input } = await mountCrossword(sample, '/api/crosswords/ABCDEF');

    typeLetters(root, ['к', 'о']);
    input.dispatchEvent(
      new KeyboardEvent('keydown', { key: 'Backspace', bubbles: true, cancelable: true }),
    );
    input.dispatchEvent(
      new InputEvent('beforeinput', {
        inputType: 'deleteContentBackward',
        bubbles: true,
        cancelable: true,
      }),
    );

    expect(readCrosswordLetters(root)).toEqual(['К', '', '']);
  });

  it('types from input.value when beforeinput has no data', async () => {
    const { root, input } = await mountCrossword(sample, '/api/crosswords/ABCDEF');

    input.value = 'к';
    input.dispatchEvent(new InputEvent('input', { inputType: 'insertText', bubbles: true }));

    expect(readCrosswordLetters(root)).toEqual(['К', '', '']);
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

    globalThis.ResizeObserver = FakeResizeObserver as typeof ResizeObserver;

    try {
      const { root, input } = await mountCrossword(sample, '/api/crosswords/ABCDEF');

      const cell = root.querySelector('.cell.cursor') as HTMLElement;
      input.style.left = '40px';
      input.style.top = '40px';
      notify?.();
      expect(input.style.left).toBe(`${cell.offsetLeft}px`);
      expect(input.style.top).toBe(`${cell.offsetTop}px`);
      const banner = root.querySelector('.clue-banner') as HTMLElement;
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

    try {
      const { root } = await mountCrossword(sample, '/api/crosswords/ABCDEF');

      typeLetters(root, ['к']);
      expect(scrollBy).toHaveBeenCalledWith(0, -68);
    } finally {
      scrollBy.mockRestore();
      rects.mockRestore();
    }
  });

  it('types from beforeinput on the hidden field', async () => {
    const { root } = await mountCrossword(sample, '/api/crosswords/ABCDEF');

    typeLetters(root, ['к']);
    await waitFor(() => root.querySelector('.cell-letter')?.textContent === 'К');
  });

  it('restores letters from sessionStorage on a second mount', async () => {
    const { element: first, root: firstRoot } = await mountCrossword(
      sample,
      '/api/crosswords/ABCDEF',
    );
    typeLetters(firstRoot, ['к']);
    await waitFor(
      () => sessionStorage.getItem(lettersStorageKey(sample.id))?.includes('К') === true,
    );

    first.remove();
    const { root: secondRoot } = await mountCrossword(sample, '/api/crosswords/ABCDEF');
    await waitFor(() => secondRoot.querySelector('.cell-letter')?.textContent === 'К');
  });

  it('keeps the current word highlighted after cells are marked correct or wrong', async () => {
    const { root } = await mountCrossword(sample, '/api/crosswords/ABCDEF');

    typeLetters(root, ['к', 'х']);
    (root.querySelector('[data-action="check"]') as HTMLButtonElement).click();

    const cells = [...root.querySelectorAll('.cell:not(.block)')];
    expect(cells[0]?.classList.contains('correct')).toBe(true);
    expect(cells[0]?.classList.contains('active-word')).toBe(true);
    expect(cells[1]?.classList.contains('wrong')).toBe(true);
    expect(cells[1]?.classList.contains('active-word')).toBe(true);
    expect(cells[2]?.classList.contains('active-word')).toBe(true);
    expect(cells[2]?.classList.contains('correct')).toBe(false);
    expect(cells[2]?.classList.contains('wrong')).toBe(false);
  });

  it('marks a hinted letter correct after leaving the word', async () => {
    const { root } = await mountCrossword(crossing, '/api/crosswords/ABCDEF');

    const acrossOnly = root.querySelector(
      '.cell[data-row="0"][data-column="1"]',
    ) as HTMLButtonElement;
    acrossOnly.click();
    (root.querySelector('[data-action="hint"]') as HTMLButtonElement).click();
    expect(acrossOnly.classList.contains('correct')).toBe(true);
    expect(acrossOnly.classList.contains('active-word')).toBe(true);

    const downOnly = root.querySelector(
      '.cell[data-row="1"][data-column="0"]',
    ) as HTMLButtonElement;
    downOnly.click();
    expect(acrossOnly.classList.contains('correct')).toBe(true);
    expect(acrossOnly.classList.contains('active-word')).toBe(false);
    expect(acrossOnly.querySelector('.cell-letter')?.textContent).toBe('О');
  });

  it('keeps action buttons focused after check', async () => {
    const { root } = await mountCrossword(sample, '/api/crosswords/ABCDEF');

    const checkButton = root.querySelector('[data-action="check"]') as HTMLButtonElement;
    checkButton.focus();
    checkButton.click();
    expect(root.activeElement).toBe(checkButton);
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
    const { root } = await mountCrossword(withTableClue, '/api/crosswords/ABCDEF');

    const item = root.querySelector('[data-clue="across:1"]');
    expect(item?.querySelector('table')).toBeNull();
    expect(item?.textContent).toContain(tableClue);
  });

  it('styles inline code in crossword clues', async () => {
    const withInline: CrosswordDocument = {
      ...sample,
      across: [{ number: 1, row: 0, column: 0, answer: 'КОТ', clue: 'животное `КОТ`' }],
    };
    const { root } = await mountCrossword(withInline, '/api/crosswords/ABCDEF');

    const code = root.querySelector('.prompt code.inline');
    expect(code?.textContent).toBe('КОТ');
    const sheet = root.querySelector('style')?.textContent ?? '';
    expect(sheet).toContain('.inline');
    expect(sheet).toContain('--inline-bg');
  });
});
