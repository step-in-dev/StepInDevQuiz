import { afterEach, describe, expect, it } from 'vitest';
import type { CrosswordDocument } from '../crossword/crossword-document';
import { defineCrosswordElement } from '../crossword/crossword-element';
import { mountCrossword, readCrosswordLetters, typeLetters } from '../test/crossword-harness';
import { clearPlayerDom, waitFor } from '../test/player-harness';

defineCrosswordElement();

afterEach(clearPlayerDom);

describe('stepindev-crossword multilingual input', () => {
  it('commits dead-key accented vowel once without echoing trailing input', async () => {
    const doc: CrosswordDocument = {
      id: 'es-deadkey',
      title: 'Código',
      rows: 1,
      columns: 3,
      across: [{ number: 1, row: 0, column: 0, answer: 'CON', clue: 'preposición' }],
      down: [],
    };
    const { root, input } = await mountCrossword(doc);

    input.dispatchEvent(new Event('compositionstart', { bubbles: true }));
    input.dispatchEvent(
      new InputEvent('beforeinput', {
        inputType: 'insertCompositionText',
        data: '´',
        isComposing: true,
        bubbles: true,
        cancelable: true,
      }),
    );
    input.value = '´';
    input.dispatchEvent(
      new InputEvent('input', {
        inputType: 'insertCompositionText',
        data: '´',
        isComposing: true,
        bubbles: true,
      }),
    );
    input.dispatchEvent(
      new InputEvent('beforeinput', {
        inputType: 'insertCompositionText',
        data: 'ó',
        isComposing: true,
        bubbles: true,
        cancelable: true,
      }),
    );
    input.value = 'ó';
    input.dispatchEvent(new CompositionEvent('compositionend', { data: 'ó', bubbles: true }));
    // Trailing echo input event should be suppressed by pending insert tracking.
    input.value = 'ó';
    input.dispatchEvent(new Event('input', { bubbles: true }));

    expect(readCrosswordLetters(root)).toEqual(['O', '', '']);
  });

  it('commits dead-key Ñ once', async () => {
    const doc: CrosswordDocument = {
      id: 'es-ene',
      title: 'Diseño',
      rows: 1,
      columns: 2,
      across: [{ number: 1, row: 0, column: 0, answer: 'ÑA', clue: 'test' }],
      down: [],
    };
    const { root, input } = await mountCrossword(doc);

    input.dispatchEvent(new Event('compositionstart', { bubbles: true }));
    input.dispatchEvent(
      new InputEvent('beforeinput', {
        inputType: 'insertCompositionText',
        data: '~',
        isComposing: true,
        bubbles: true,
      }),
    );
    input.dispatchEvent(new CompositionEvent('compositionend', { data: 'ñ', bubbles: true }));
    input.value = 'ñ';
    input.dispatchEvent(new Event('input', { bubbles: true }));

    expect(readCrosswordLetters(root)).toEqual(['Ñ', '']);
  });

  it('ignores Backspace, Space, and navigation keys during active composition', async () => {
    const doc: CrosswordDocument = {
      id: 'ime-guard',
      title: 'IME',
      rows: 3,
      columns: 3,
      across: [{ number: 1, row: 0, column: 0, answer: 'КОТ', clue: 'животное' }],
      down: [{ number: 2, row: 0, column: 0, answer: 'КИТ', clue: 'млекопитающее' }],
    };
    const { root, input } = await mountCrossword(doc);

    typeLetters(root, ['к']);
    expect(readCrosswordLetters(root).slice(0, 3)).toEqual(['К', '', '']);

    input.dispatchEvent(new Event('compositionstart', { bubbles: true }));
    for (const key of ['Backspace', ' ', 'ArrowRight', 'Tab']) {
      const event = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true });
      input.dispatchEvent(event);
      expect(event.defaultPrevented).toBe(false);
    }

    const processEvent = new KeyboardEvent('keydown', {
      key: 'Process',
      bubbles: true,
      cancelable: true,
    });
    input.dispatchEvent(processEvent);
    expect(processEvent.defaultPrevented).toBe(false);

    input.value = 'а';
    input.dispatchEvent(new CompositionEvent('compositionend', { data: '', bubbles: true }));

    expect(readCrosswordLetters(root).slice(0, 3)).toEqual(['К', '', '']);
    const cursor = root.querySelector('.cell.cursor') as HTMLElement | null;
    expect(cursor?.dataset.row).toBe('0');
    expect(cursor?.dataset.column).toBe('1');
  });

  it('normalizes NFD-decomposed text before typing', async () => {
    const doc: CrosswordDocument = {
      id: 'nfd-es',
      title: 'Diseño',
      rows: 1,
      columns: 2,
      across: [{ number: 1, row: 0, column: 0, answer: 'ÑO', clue: 'test' }],
      down: [],
    };
    const { root } = await mountCrossword(doc);

    typeLetters(root, ['n\u0303o\u0301']);

    expect(readCrosswordLetters(root)).toEqual(['Ñ', 'O']);
  });

  it('skips pre-filled apostrophe cell seamlessly when typing', async () => {
    const doc: CrosswordDocument = {
      id: 'be-apos',
      title: 'Беларускі',
      rows: 1,
      columns: 9,
      across: [{ number: 1, row: 0, column: 0, answer: "КАМП'ЮТАР", clue: 'прылада' }],
      down: [],
    };
    const { root } = await mountCrossword(doc);

    const aposCell = root.querySelector('.cell[data-row="0"][data-column="4"]');
    expect(aposCell?.classList.contains('fixed')).toBe(true);
    expect(aposCell?.querySelector('.cell-letter')?.textContent).toBe("'");

    typeLetters(root, ['к', 'а', 'м', 'п', 'ю', 'т', 'а', 'р']);

    await waitFor(
      () => root.querySelector('.status:not([hidden])')?.textContent === 'Кроссворд разгадан!',
    );
    expect(readCrosswordLetters(root)).toEqual(['К', 'А', 'М', 'П', "'", 'Ю', 'Т', 'А', 'Р']);
  });
});
