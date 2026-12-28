import { afterEach, describe, expect, it, vi } from 'vitest';
import { CROSSWORD_TAG } from '../constants';
import { jsonResponse, stubFetch, waitFor } from '../test/player-harness';
import type { CrosswordDocument } from './crossword-document';
import { defineCrosswordElement } from './crossword-element';

defineCrosswordElement();

const crossing: CrosswordDocument = {
  id: 'play-layout',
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

async function mountCrossing(): Promise<HTMLElement> {
  stubFetch(async () => jsonResponse(crossing));
  const element = document.createElement(CROSSWORD_TAG);
  element.setAttribute('src', '/api/crosswords/ABCDEF');
  document.body.append(element);
  await waitFor(
    () => element.shadowRoot?.querySelector('[data-action="hint"]') instanceof HTMLButtonElement,
  );
  return element;
}

describe('stepindev-crossword layout and shortcuts', () => {
  it('does not scroll when clue list does not overflow', async () => {
    const element = await mountCrossing();
    const list = element.shadowRoot?.querySelector('.clue-lists') as HTMLElement;
    const downClue = element.shadowRoot?.querySelector('[data-clue="down:2"]') as HTMLButtonElement;
    const scrollIntoView = vi.fn();
    downClue.scrollIntoView = scrollIntoView;
    Object.defineProperty(list, 'scrollHeight', { value: 0, configurable: true });
    Object.defineProperty(list, 'clientHeight', { value: 0, configurable: true });

    const downOnly = element.shadowRoot?.querySelector(
      '.cell[data-row="1"][data-column="0"]',
    ) as HTMLButtonElement;
    downOnly.click();

    expect(downClue.classList.contains('is-active')).toBe(true);
    expect(scrollIntoView).not.toHaveBeenCalled();
    expect(list.scrollTop).toBe(0);
  });

  it('scrolls clue list upward when selected clue is above viewport and skips same word', async () => {
    const element = await mountCrossing();
    const list = element.shadowRoot?.querySelector('.clue-lists') as HTMLElement;
    const downClue = element.shadowRoot?.querySelector('[data-clue="down:2"]') as HTMLButtonElement;
    Object.defineProperty(list, 'scrollHeight', { value: 400, configurable: true });
    Object.defineProperty(list, 'clientHeight', { value: 100, configurable: true });
    list.scrollTop = 120;
    list.getBoundingClientRect = () => new DOMRect(0, 50, 200, 100);
    downClue.getBoundingClientRect = () => new DOMRect(0, 20, 200, 40);

    const downOnly = element.shadowRoot?.querySelector(
      '.cell[data-row="1"][data-column="0"]',
    ) as HTMLButtonElement;
    downOnly.click();
    expect(list.scrollTop).toBe(90);

    downClue.getBoundingClientRect = () => new DOMRect(0, 300, 200, 40);
    const sameWord = element.shadowRoot?.querySelector(
      '.cell[data-row="2"][data-column="0"]',
    ) as HTMLButtonElement;
    sameWord.click();
    expect(list.scrollTop).toBe(90);
  });

  it('keeps the top of an oversized clue visible when scrolling down', async () => {
    const element = await mountCrossing();
    const list = element.shadowRoot?.querySelector('.clue-lists') as HTMLElement;
    const downClue = element.shadowRoot?.querySelector('[data-clue="down:2"]') as HTMLButtonElement;
    Object.defineProperty(list, 'scrollHeight', { value: 500, configurable: true });
    Object.defineProperty(list, 'clientHeight', { value: 100, configurable: true });
    list.getBoundingClientRect = () => new DOMRect(0, 0, 200, 100);
    downClue.getBoundingClientRect = () => new DOMRect(0, 40, 200, 200);

    const downOnly = element.shadowRoot?.querySelector(
      '.cell[data-row="1"][data-column="0"]',
    ) as HTMLButtonElement;
    downOnly.click();
    expect(list.scrollTop).toBe(40);
  });

  it('toggles clues panel aria-expanded state and keeps it open after selecting a clue', async () => {
    const element = await mountCrossing();
    const panel = element.shadowRoot?.querySelector('.clues-panel') as HTMLElement;
    const toggle = element.shadowRoot?.querySelector('.clues-toggle') as HTMLButtonElement;
    const list = element.shadowRoot?.querySelector('.clue-lists') as HTMLElement;
    const downClue = element.shadowRoot?.querySelector('[data-clue="down:2"]') as HTMLButtonElement;

    expect(toggle.textContent).toContain('Вопросы');
    expect(toggle.getAttribute('aria-expanded')).toBe('false');
    expect(toggle.getAttribute('aria-controls')).toBe(list.id);
    expect(panel.classList.contains('is-open')).toBe(false);

    toggle.click();
    expect(toggle.getAttribute('aria-expanded')).toBe('true');
    expect(panel.classList.contains('is-open')).toBe(true);

    downClue.click();
    expect(toggle.getAttribute('aria-expanded')).toBe('true');
    expect(panel.classList.contains('is-open')).toBe(true);
    expect(downClue.classList.contains('is-active')).toBe(true);

    toggle.click();
    expect(toggle.getAttribute('aria-expanded')).toBe('false');
    expect(panel.classList.contains('is-open')).toBe(false);
  });

  it('places actions inside board-and-clues between board and clues panel', async () => {
    const element = await mountCrossing();
    const layout = element.shadowRoot?.querySelector('.board-and-clues') as HTMLElement;
    const children = [...layout.children].map((node) => node.className);
    expect(children).toEqual(['board-wrap', 'actions', 'clues-panel']);
  });

  it('exposes Alt+H tooltip and triggers hint in EN and RU layouts', async () => {
    const element = await mountCrossing();
    const hintButton = element.shadowRoot?.querySelector(
      '[data-action="hint"]',
    ) as HTMLButtonElement;
    const checkButton = element.shadowRoot?.querySelector(
      '[data-action="check"]',
    ) as HTMLButtonElement;
    const input = element.shadowRoot?.querySelector('.letter-input') as HTMLInputElement;

    expect(hintButton.title).toBe('Подсказать букву (Alt+H)');
    expect(hintButton.getAttribute('aria-keyshortcuts')).toBe('Alt+H');

    const enEvent = new KeyboardEvent('keydown', {
      key: 'h',
      code: 'KeyH',
      altKey: true,
      bubbles: true,
      composed: true,
      cancelable: true,
    });
    input.dispatchEvent(enEvent);
    expect(enEvent.defaultPrevented).toBe(true);
    expect(
      element.shadowRoot?.querySelector('.cell[data-row="0"][data-column="0"] .cell-letter')
        ?.textContent,
    ).toBe('К');

    checkButton.focus();
    const ruEvent = new KeyboardEvent('keydown', {
      key: 'р',
      code: 'KeyH',
      altKey: true,
      bubbles: true,
      composed: true,
      cancelable: true,
    });
    checkButton.dispatchEvent(ruEvent);
    expect(ruEvent.defaultPrevented).toBe(true);
    expect(
      element.shadowRoot?.querySelector('.cell[data-row="0"][data-column="1"] .cell-letter')
        ?.textContent,
    ).toBe('О');
    expect(element.shadowRoot?.activeElement).toBe(input);

    const bodyEvent = new KeyboardEvent('keydown', {
      key: 'h',
      code: 'KeyH',
      altKey: true,
      bubbles: true,
      composed: true,
      cancelable: true,
    });
    document.body.dispatchEvent(bodyEvent);
    expect(bodyEvent.defaultPrevented).toBe(true);
    expect(
      element.shadowRoot?.querySelector('.cell[data-row="0"][data-column="2"] .cell-letter')
        ?.textContent,
    ).toBe('Т');
  });

  it('ignores non-matching modifiers, repeats, and external editable inputs for Alt+H', async () => {
    const element = await mountCrossing();
    const input = element.shadowRoot?.querySelector('.letter-input') as HTMLInputElement;

    for (const init of [
      { key: 'h', code: 'KeyH', ctrlKey: true },
      { key: 'h', code: 'KeyH', altKey: true, shiftKey: true },
      { key: 'h', code: 'KeyH', altKey: true, repeat: true },
      { key: 'h', code: 'KeyH' },
    ]) {
      const event = new KeyboardEvent('keydown', {
        ...init,
        bubbles: true,
        composed: true,
        cancelable: true,
      });
      input.dispatchEvent(event);
      expect(event.defaultPrevented).toBe(false);
    }

    const externalInput = document.createElement('input');
    document.body.append(externalInput);
    const externalEvent = new KeyboardEvent('keydown', {
      key: 'h',
      code: 'KeyH',
      altKey: true,
      bubbles: true,
      composed: true,
      cancelable: true,
    });
    externalInput.dispatchEvent(externalEvent);
    expect(externalEvent.defaultPrevented).toBe(false);

    expect(
      element.shadowRoot?.querySelector('.cell[data-row="0"][data-column="0"] .cell-letter')
        ?.textContent,
    ).toBe('');
  });
});
