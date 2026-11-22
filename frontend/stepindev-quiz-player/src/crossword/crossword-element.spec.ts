import { afterEach, describe, expect, it } from 'vitest';
import { CROSSWORD_TAG } from '../constants';
import { waitFor } from '../test/player-harness';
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

afterEach(() => {
  document.body.innerHTML = '';
  localStorage.clear();
});

describe('stepindev-crossword', () => {
  it('fetches, renders, accepts typing, and shows completion', async () => {
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async () =>
      new Response(JSON.stringify(sample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });

    try {
      const element = document.createElement(CROSSWORD_TAG);
      element.setAttribute('src', '/api/crosswords/ABCDEF');
      document.body.append(element);
      await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');

      expect(element.shadowRoot?.querySelector('.crossword')).toBeInstanceOf(HTMLElement);
      const board = element.shadowRoot?.querySelector('.board') as HTMLElement | null;
      expect(board?.querySelectorAll('.cell:not(.block)')).toHaveLength(3);
      expect(board?.style.getPropertyValue('--cols')).toBe('3');
      expect(board?.style.gridTemplateColumns).toBe('');

      for (const key of ['к', 'о', 'т']) {
        const host = element.shadowRoot?.querySelector('.crossword');
        host?.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true }));
      }

      await waitFor(
        () =>
          element.shadowRoot?.querySelector('.status:not([hidden])')?.textContent ===
          'Кроссворд разгадан!',
      );
      expect(element.shadowRoot?.querySelector('.progress')?.textContent).toBe('1 из 1 слов');
      expect(localStorage.getItem(lettersStorageKey(sample.id))).toContain('К');
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('shows an error when the document cannot be loaded', async () => {
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async () => new Response('missing', { status: 404 });

    try {
      const element = document.createElement(CROSSWORD_TAG);
      element.setAttribute('src', '/api/crosswords/ZZZZZZ');
      document.body.append(element);
      await waitFor(() =>
        Boolean(element.shadowRoot?.querySelector('.status.error')?.textContent?.includes('404')),
      );
    } finally {
      globalThis.fetch = originalFetch;
    }
  });
});
