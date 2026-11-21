import { afterEach, describe, expect, it } from 'vitest';
import { PLAYER_TAG } from '../constants';
import { parseTestDocument } from '../document';
import {
  assignMatchingFromPool,
  clearPlayerDom,
  confirmAndSubmit,
  dispatchPointer,
  matching,
  matchingMeaning,
  matchingPoolIds,
  matchingSlotIds,
  mountEmbedded,
  orderDocumentJson,
  seedOrder,
  stepIds,
  stubMatchingRects,
  stubStackedRects,
  waitFor,
} from '../test/player-harness';
import { emptyMatchingChoiceId } from './answers';
import { answersStorageKey } from './order';
import { definePlayerElement } from './player-element';

definePlayerElement();

describe('stepindev-player interaction', () => {
  afterEach(clearPlayerDom);

  it('seeds an order question with the displayed step order', async () => {
    const quiz = parseTestDocument(orderDocumentJson);
    seedOrder(quiz);
    const player = mountEmbedded(quiz);
    await waitFor(() => player.shadowRoot?.querySelector('.step') instanceof HTMLElement);

    expect(stepIds(player)).toEqual(['a', 'b', 'c']);
    expect(player.shadowRoot?.querySelector('.step-grip')?.textContent).toBe('⠿');
    expect(player.shadowRoot?.querySelector('.step-position')).toBeNull();
    expect(player.shadowRoot?.querySelector('.step-up')).toBeNull();
    expect(player.shadowRoot?.querySelector('.step-down')).toBeNull();
    expect(JSON.parse(sessionStorage.getItem(answersStorageKey(quiz))!)).toEqual({
      'q-order': { type: 'order', value: ['a', 'b', 'c'] },
    });
  });

  it('moves an order step down with the keyboard and submits that permutation', async () => {
    const quiz = parseTestDocument(orderDocumentJson);
    seedOrder(quiz);
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/order');

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      if (init?.method === 'POST') {
        const body = JSON.parse(String(init.body)) as { answers: Array<{ choiceIds?: string[] }> };
        expect(body.answers[0]?.choiceIds).toEqual(['b', 'a', 'c']);
        return new Response(
          JSON.stringify({
            correct: 0,
            total: 1,
            questions: [{ questionId: 'q-order', isCorrect: false }],
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } },
        );
      }

      expect(String(input)).toBe('/api/quizzes/order');
      return new Response(JSON.stringify(quiz), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(() => player.shadowRoot?.querySelector('.step') instanceof HTMLElement);
      const first = player.shadowRoot?.querySelector('.step') as HTMLElement;
      first.focus();
      first.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }));
      expect(stepIds(player)).toEqual(['b', 'a', 'c']);
      expect(player.shadowRoot?.querySelector('[aria-live="polite"]')?.textContent).toBe(
        'Select the sky, позиция 2 из 3',
      );
      await confirmAndSubmit(player);
      await waitFor(() =>
        (player.shadowRoot?.querySelector('.status')?.textContent ?? '').includes('Результат:'),
      );
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('reorders an order step before the drag reaches the next row midpoint', async () => {
    const quiz = parseTestDocument(orderDocumentJson);
    seedOrder(quiz);
    const player = mountEmbedded(quiz);
    await waitFor(() => player.shadowRoot?.querySelector('.step') instanceof HTMLElement);

    const first = player.shadowRoot?.querySelector('.step') as HTMLElement;
    stubStackedRects(player);
    dispatchPointer(first, 'pointerdown', 20);
    dispatchPointer(first, 'pointermove', 25);
    expect(first.classList.contains('is-dragging')).toBe(true);
    expect(player.shadowRoot?.querySelector('.step-placeholder')).toBeInstanceOf(HTMLElement);
    expect(first.style.position).toBe('absolute');
    dispatchPointer(first, 'pointermove', 55);
    expect(first.getAttribute('aria-posinset')).toBe('2');
    expect(
      player.shadowRoot?.querySelector('[data-step-id="b"]')?.getAttribute('aria-posinset'),
    ).toBe('1');
    dispatchPointer(first, 'pointermove', 48);
    expect(first.getAttribute('aria-posinset')).toBe('2');
    dispatchPointer(first, 'pointerup', 80);

    expect(player.shadowRoot?.querySelector('.step-placeholder')).toBeNull();
    expect(first.classList.contains('is-dragging')).toBe(false);
    expect(first.style.position).toBe('');
    expect(stepIds(player)).toEqual(['b', 'a', 'c']);
    expect(JSON.parse(sessionStorage.getItem(answersStorageKey(quiz))!)).toEqual({
      'q-order': { type: 'order', value: ['b', 'a', 'c'] },
    });
    expect(player.shadowRoot?.querySelector('[aria-live="polite"]')?.textContent).toBe(
      'Select the sky, позиция 2 из 3',
    );
  });

  it('starts an order drag from inline code inside a step', async () => {
    const quiz = parseTestDocument({
      ...orderDocumentJson,
      questions: [
        {
          ...orderDocumentJson.questions[0]!,
          choices: [
            { id: 'a', text: 'Read the number: `num = int(input())`' },
            { id: 'b', text: 'Print the digit: `print(d)`' },
            { id: 'c', text: 'Discard the last digit: `num = num // 10`' },
          ],
        },
      ],
    });
    seedOrder(quiz);
    const player = mountEmbedded(quiz);
    await waitFor(() => player.shadowRoot?.querySelector('.step code') instanceof HTMLElement);

    const first = player.shadowRoot?.querySelector('.step') as HTMLElement;
    const code = first.querySelector('code');
    if (!(code instanceof HTMLElement)) {
      throw new Error('Expected inline code in the first step.');
    }

    stubStackedRects(player);
    dispatchPointer(code, 'pointerdown', 20);
    dispatchPointer(code, 'pointermove', 25);
    expect(first.classList.contains('is-dragging')).toBe(true);
    dispatchPointer(code, 'pointerup', 25);
    expect(first.classList.contains('is-dragging')).toBe(false);
  });

  it('restores a saved order permutation', async () => {
    const quiz = parseTestDocument(orderDocumentJson);
    seedOrder(quiz);
    sessionStorage.setItem(
      answersStorageKey(quiz),
      JSON.stringify({ 'q-order': { type: 'order', value: ['c', 'a', 'b'] } }),
    );

    const player = mountEmbedded(quiz);
    await waitFor(() => player.shadowRoot?.querySelector('.step') instanceof HTMLElement);
    expect(stepIds(player)).toEqual(['c', 'a', 'b']);
  });

  it('does not restore a partial order answer', async () => {
    const quiz = parseTestDocument(orderDocumentJson);
    seedOrder(quiz);
    sessionStorage.setItem(
      answersStorageKey(quiz),
      JSON.stringify({ 'q-order': { type: 'order', value: ['a', 'b'] } }),
    );

    const player = mountEmbedded(quiz);
    await waitFor(() => player.shadowRoot?.querySelector('.step') instanceof HTMLElement);
    expect(stepIds(player)).toEqual(['a', 'b', 'c']);
  });

  it('does not seed a matching answer', async () => {
    seedOrder(matching);
    const player = mountEmbedded(matching);
    await waitFor(() => player.shadowRoot?.querySelector('.match-slot') instanceof HTMLElement);

    expect(matchingSlotIds(player)).toEqual(['', '', '']);
    expect(matchingPoolIds(player)).toEqual(['a', 'b', 'c']);
    expect(player.shadowRoot?.querySelector('.match-term')?.textContent).toBe('photosynthesis');
    expect(sessionStorage.getItem(answersStorageKey(matching))).toBeNull();
  });

  it('moves a pool meaning onto the first term with the keyboard', async () => {
    seedOrder(matching);
    const player = mountEmbedded(matching);
    await waitFor(() => player.shadowRoot?.querySelector('.match-slot') instanceof HTMLElement);

    const card = matchingMeaning(player, 'a');
    card.focus();
    card.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }));

    expect(matchingSlotIds(player)).toEqual(['a', '', '']);
    expect(matchingPoolIds(player)).toEqual(['b', 'c']);
    expect(player.shadowRoot?.querySelector('[aria-live="polite"]')?.textContent).toBe(
      'plants make food from light, сопоставлено с photosynthesis',
    );
    expect(JSON.parse(sessionStorage.getItem(answersStorageKey(matching))!)).toEqual({
      'q-match': { type: 'matching', value: ['a', '', ''] },
    });
  });

  it('restores a partial matching answer', async () => {
    seedOrder(matching);
    sessionStorage.setItem(
      answersStorageKey(matching),
      JSON.stringify({ 'q-match': { type: 'matching', value: ['a', '', 'c'] } }),
    );

    const player = mountEmbedded(matching);
    await waitFor(() => player.shadowRoot?.querySelector('.match-slot') instanceof HTMLElement);
    expect(matchingSlotIds(player)).toEqual(['a', '', 'c']);
    expect(matchingPoolIds(player)).toEqual(['b']);
  });

  it('restores matching Guid.Empty holes as empty slots', async () => {
    seedOrder(matching);
    sessionStorage.setItem(
      answersStorageKey(matching),
      JSON.stringify({
        'q-match': { type: 'matching', value: [emptyMatchingChoiceId, 'b', 'a'] },
      }),
    );

    const player = mountEmbedded(matching);
    await waitFor(() => player.shadowRoot?.querySelector('.match-slot') instanceof HTMLElement);
    expect(matchingSlotIds(player)).toEqual(['', 'b', 'a']);
    expect(matchingPoolIds(player)).toEqual(['c']);
  });

  it('drops a pool meaning onto the first term', async () => {
    seedOrder(matching);
    const player = mountEmbedded(matching);
    await waitFor(() => player.shadowRoot?.querySelector('.match-slot') instanceof HTMLElement);

    const card = matchingMeaning(player, 'a');
    stubMatchingRects(player);
    dispatchPointer(card, 'pointerdown', 180, 20);
    dispatchPointer(card, 'pointermove', 170, 20);
    expect(card.classList.contains('is-dragging')).toBe(true);
    expect(player.shadowRoot?.querySelector('.match-placeholder')).toBeInstanceOf(HTMLElement);
    dispatchPointer(card, 'pointermove', 20, 150);
    expect(
      player.shadowRoot?.querySelector('.match-slot')?.classList.contains('is-drop-target'),
    ).toBe(true);
    dispatchPointer(card, 'pointerup', 20, 150);

    expect(player.shadowRoot?.querySelector('.match-placeholder')).toBeNull();
    expect(card.classList.contains('is-dragging')).toBe(false);
    expect(matchingSlotIds(player)).toEqual(['a', '', '']);
    expect(matchingPoolIds(player)).toEqual(['b', 'c']);
    expect(JSON.parse(sessionStorage.getItem(answersStorageKey(matching))!)).toEqual({
      'q-match': { type: 'matching', value: ['a', '', ''] },
    });
    expect(player.shadowRoot?.querySelector('[aria-live="polite"]')?.textContent).toBe(
      'plants make food from light, сопоставлено с photosynthesis',
    );
  });

  it('swaps onto an occupied slot when dropping from the gap under a tall meaning', async () => {
    seedOrder(matching);
    sessionStorage.setItem(
      answersStorageKey(matching),
      JSON.stringify({ 'q-match': { type: 'matching', value: ['a', '', ''] } }),
    );
    const player = mountEmbedded(matching);
    await waitFor(() => player.shadowRoot?.querySelector('.match-slot') instanceof HTMLElement);

    const card = matchingMeaning(player, 'b');
    stubMatchingRects(player, { slotHeight: 80, slotGap: 12 });
    // Pointer sits just under the tall first slot (ends at y=80); nearest-slop maps to it.
    dispatchPointer(card, 'pointerdown', 180, 140);
    dispatchPointer(card, 'pointermove', 170, 140);
    expect(card.classList.contains('is-dragging')).toBe(true);
    dispatchPointer(card, 'pointermove', 82, 140);
    expect(
      player.shadowRoot?.querySelector('.match-slot')?.classList.contains('is-drop-target'),
    ).toBe(true);
    expect(player.shadowRoot?.querySelector('.match')?.classList.contains('is-drop-target')).toBe(
      true,
    );
    dispatchPointer(card, 'pointerup', 82, 140);

    expect(matchingSlotIds(player)).toEqual(['b', '', '']);
    expect(matchingPoolIds(player)).toEqual(['c', 'a']);
  });

  it('swaps meanings between two occupied slots', async () => {
    seedOrder(matching);
    sessionStorage.setItem(
      answersStorageKey(matching),
      JSON.stringify({ 'q-match': { type: 'matching', value: ['a', 'b', ''] } }),
    );
    const player = mountEmbedded(matching);
    await waitFor(() => player.shadowRoot?.querySelector('.match-slot') instanceof HTMLElement);

    const card = matchingMeaning(player, 'a');
    stubMatchingRects(player);
    dispatchPointer(card, 'pointerdown', 20, 150);
    dispatchPointer(card, 'pointermove', 30, 150);
    dispatchPointer(card, 'pointermove', 60, 150);
    expect(
      [...(player.shadowRoot?.querySelectorAll('.match-slot') ?? [])][1]?.classList.contains(
        'is-drop-target',
      ),
    ).toBe(true);
    dispatchPointer(card, 'pointerup', 60, 150);

    expect(matchingSlotIds(player)).toEqual(['b', 'a', '']);
    expect(matchingPoolIds(player)).toEqual(['c']);
  });

  it('restores the source when pointerup misses after a highlight', async () => {
    seedOrder(matching);
    sessionStorage.setItem(
      answersStorageKey(matching),
      JSON.stringify({ 'q-match': { type: 'matching', value: ['a', '', ''] } }),
    );
    const player = mountEmbedded(matching);
    await waitFor(() => player.shadowRoot?.querySelector('.match-slot') instanceof HTMLElement);

    const card = matchingMeaning(player, 'a');
    stubMatchingRects(player);
    dispatchPointer(card, 'pointerdown', 20, 150);
    dispatchPointer(card, 'pointermove', 30, 150);
    dispatchPointer(card, 'pointermove', 60, 150);
    expect(
      [...(player.shadowRoot?.querySelectorAll('.match-slot') ?? [])][1]?.classList.contains(
        'is-drop-target',
      ),
    ).toBe(true);
    dispatchPointer(card, 'pointerup', 999, 999);

    expect(matchingSlotIds(player)).toEqual(['a', '', '']);
    expect(matchingPoolIds(player)).toEqual(['b', 'c']);
  });

  it('drops onto a slot when the pointer is over the term column', async () => {
    seedOrder(matching);
    const player = mountEmbedded(matching);
    await waitFor(() => player.shadowRoot?.querySelector('.match-slot') instanceof HTMLElement);

    const card = matchingMeaning(player, 'a');
    stubMatchingRects(player);
    dispatchPointer(card, 'pointerdown', 180, 20);
    dispatchPointer(card, 'pointermove', 170, 20);
    // Term column is left of the slot (slot starts at x=120).
    dispatchPointer(card, 'pointermove', 20, 40);
    expect(
      player.shadowRoot?.querySelector('.match-slot')?.classList.contains('is-drop-target'),
    ).toBe(true);
    dispatchPointer(card, 'pointerup', 20, 40);

    expect(matchingSlotIds(player)).toEqual(['a', '', '']);
    expect(matchingPoolIds(player)).toEqual(['b', 'c']);
  });

  it('returns a slot meaning to the pool on drop', async () => {
    seedOrder(matching);
    sessionStorage.setItem(
      answersStorageKey(matching),
      JSON.stringify({ 'q-match': { type: 'matching', value: ['a', '', ''] } }),
    );
    const player = mountEmbedded(matching);
    await waitFor(() => player.shadowRoot?.querySelector('.match-slot') instanceof HTMLElement);

    const card = matchingMeaning(player, 'a');
    stubMatchingRects(player);
    dispatchPointer(card, 'pointerdown', 20, 150);
    dispatchPointer(card, 'pointermove', 30, 150);
    dispatchPointer(card, 'pointermove', 180, 40);
    expect(
      player.shadowRoot?.querySelector('.match-pool')?.classList.contains('is-drop-target'),
    ).toBe(true);
    dispatchPointer(card, 'pointerup', 180, 40);

    expect(matchingSlotIds(player)).toEqual(['', '', '']);
    expect(matchingPoolIds(player)).toEqual(['b', 'c', 'a']);
  });

  it('restores the source on pointercancel', async () => {
    seedOrder(matching);
    const player = mountEmbedded(matching);
    await waitFor(() => player.shadowRoot?.querySelector('.match-slot') instanceof HTMLElement);

    const card = matchingMeaning(player, 'a');
    stubMatchingRects(player);
    dispatchPointer(card, 'pointerdown', 180, 20);
    dispatchPointer(card, 'pointermove', 170, 20);
    dispatchPointer(card, 'pointermove', 20, 150);
    expect(
      player.shadowRoot?.querySelector('.match-slot')?.classList.contains('is-drop-target'),
    ).toBe(true);
    dispatchPointer(card, 'pointercancel', 20, 150);

    expect(matchingSlotIds(player)).toEqual(['', '', '']);
    expect(matchingPoolIds(player)).toEqual(['b', 'c', 'a']);
    expect(card.classList.contains('is-dragging')).toBe(false);
  });

  it('submits matching meaning ids in term order', async () => {
    seedOrder(matching);
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/matching');

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      if (init?.method === 'POST') {
        const body = JSON.parse(String(init.body)) as { answers: Array<{ choiceIds?: string[] }> };
        expect(body.answers[0]?.choiceIds).toEqual(['a', 'b', 'c']);
        return new Response(
          JSON.stringify({
            correct: 1,
            total: 1,
            questions: [{ questionId: 'q-match', isCorrect: true }],
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } },
        );
      }

      expect(String(input)).toBe('/api/quizzes/matching');
      return new Response(JSON.stringify(matching), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(() => player.shadowRoot?.querySelector('.match-slot') instanceof HTMLElement);
      assignMatchingFromPool(player, 'c', 3);
      assignMatchingFromPool(player, 'b', 2);
      assignMatchingFromPool(player, 'a', 1);
      expect(matchingSlotIds(player)).toEqual(['a', 'b', 'c']);
      await confirmAndSubmit(player);
      await waitFor(() =>
        (player.shadowRoot?.querySelector('.status')?.textContent ?? '').includes(
          'Результат: 1 из 1',
        ),
      );
      expect((player.shadowRoot?.querySelector('.question') as HTMLElement | null)?.hidden).toBe(
        true,
      );
      expect((player.shadowRoot?.querySelector('.actions') as HTMLElement | null)?.hidden).toBe(
        true,
      );
    } finally {
      globalThis.fetch = originalFetch;
    }
  });
});
