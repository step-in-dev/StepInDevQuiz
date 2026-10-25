import { afterEach, describe, expect, it } from 'vitest';
import { PLAYER_TAG } from '../constants';
import { parseTestDocument } from '../document';
import {
  clearPlayerDom,
  firstSampleChoice,
  firstSampleQuestion,
  mountEmbedded,
  sample,
  seedOrder,
  waitFor,
} from '../test/player-harness';
import { answersStorageKey, resolveStartedAt, startedAtStorageKey } from './order';
import { definePlayerElement } from './player-element';

definePlayerElement();

const timedSample = parseTestDocument({ ...sample, timeLimitMinutes: 1 });
const timedForwardOnly = parseTestDocument({
  ...sample,
  timeLimitMinutes: 1,
  forwardOnly: true,
});

describe('stepindev-player timer', () => {
  afterEach(clearPlayerDom);

  it('resolveStartedAt stores and reuses the start timestamp', () => {
    const first = resolveStartedAt(timedSample, false, 1_000);
    expect(first).toBe(1_000);
    expect(sessionStorage.getItem(startedAtStorageKey(timedSample))).toBe('1000');

    const second = resolveStartedAt(timedSample, false, 9_999);
    expect(second).toBe(1_000);
  });

  it('shows a countdown when the document has a time limit', async () => {
    seedOrder(timedSample);
    sessionStorage.setItem(startedAtStorageKey(timedSample), String(Date.now()));
    const player = mountEmbedded(timedSample);

    await waitFor(() => {
      const timer = player.shadowRoot?.querySelector('.timer') as HTMLElement | null;
      return timer != null && !timer.hidden && /^\d{2}:\d{2}$/.test(timer.textContent ?? '');
    });
  });

  it('hides the forward-only note when the timer locks the form', async () => {
    seedOrder(timedForwardOnly);
    sessionStorage.setItem(startedAtStorageKey(timedForwardOnly), String(Date.now() - 61_000));

    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/timed-forward');

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (_input, init) => {
      if (init?.method === 'POST') {
        return new Response('boom', { status: 500 });
      }

      return new Response(JSON.stringify(timedForwardOnly), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(
        () =>
          player.shadowRoot?.querySelector('.status.error')?.textContent ===
          'Не удалось отправить ответы.',
      );
      expect(
        (player.shadowRoot?.querySelector('.forward-only-note') as HTMLElement | null)?.hidden,
      ).toBe(true);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('auto-submits when time expires and re-enables submit after a failure', async () => {
    seedOrder(timedSample);
    sessionStorage.setItem(startedAtStorageKey(timedSample), String(Date.now() - 61_000));

    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/timed');

    let postCount = 0;
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (_input, init) => {
      if (init?.method === 'POST') {
        postCount += 1;
        return new Response('boom', { status: 500 });
      }

      return new Response(JSON.stringify(timedSample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(
        () =>
          player.shadowRoot?.querySelector('.status.error')?.textContent ===
          'Не удалось отправить ответы.',
      );

      expect(postCount).toBe(1);
      expect(player.shadowRoot?.querySelector('.confirm-overlay')).toBeNull();
      expect(player.shadowRoot?.querySelector('.timer')?.textContent).toBe('00:00');
      expect(player.shadowRoot?.querySelector('.question')?.classList.contains('is-locked')).toBe(
        true,
      );
      const submit = player.shadowRoot?.querySelector(
        'button[type="submit"]',
      ) as HTMLButtonElement | null;
      expect(submit?.disabled).toBe(false);

      const fieldset = player.shadowRoot?.querySelector('fieldset');
      expect(fieldset).toBeInstanceOf(HTMLFieldSetElement);
      expect((fieldset as HTMLFieldSetElement).disabled).toBe(true);
      expect(
        player.shadowRoot?.querySelector(`input[value="${firstSampleChoice.id}"]`),
      ).not.toBeNull();

      player.shadowRoot?.querySelector('form')?.requestSubmit();
      await waitFor(() => postCount === 2);
      expect(player.shadowRoot?.querySelector('.confirm-overlay')).toBeNull();
      expect(submit?.disabled).toBe(false);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('auto-submits successfully when time has already expired on load', async () => {
    seedOrder(timedSample);
    sessionStorage.setItem(startedAtStorageKey(timedSample), String(Date.now() - 120_000));

    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/timed');

    let posted = false;
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (_input, init) => {
      if (init?.method === 'POST') {
        posted = true;
        return new Response(
          JSON.stringify({
            correct: 0,
            total: 2,
            questions: timedSample.questions.map((question) => ({
              questionId: question.id,
              isCorrect: false,
            })),
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } },
        );
      }

      return new Response(JSON.stringify(timedSample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(
        () => player.shadowRoot?.querySelector('.status')?.textContent === 'Результат: 0 из 2.',
      );
      expect(posted).toBe(true);
      expect(player.shadowRoot?.querySelector('.confirm-overlay')).toBeNull();
      expect((player.shadowRoot?.querySelector('.actions') as HTMLElement | null)?.hidden).toBe(
        true,
      );
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('keeps the current choice in the auto-submit payload after lock', async () => {
    seedOrder(timedSample);
    sessionStorage.setItem(startedAtStorageKey(timedSample), String(Date.now() - 120_000));
    sessionStorage.setItem(
      answersStorageKey(timedSample),
      JSON.stringify({
        [firstSampleQuestion.id]: { type: 'single-choice', value: firstSampleChoice.id },
      }),
    );

    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/timed');

    let postedChoiceIds: string[] | undefined;
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (_input, init) => {
      if (init?.method === 'POST') {
        const body = JSON.parse(String(init.body)) as {
          answers: Array<{ questionId: string; choiceIds?: string[] }>;
        };
        postedChoiceIds = body.answers.find(
          (answer) => answer.questionId === firstSampleQuestion.id,
        )?.choiceIds;
        return new Response(
          JSON.stringify({
            correct: 0,
            total: 2,
            questions: timedSample.questions.map((question) => ({
              questionId: question.id,
              isCorrect: false,
            })),
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } },
        );
      }

      return new Response(JSON.stringify(timedSample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(
        () => player.shadowRoot?.querySelector('.status')?.textContent === 'Результат: 0 из 2.',
      );
      expect(postedChoiceIds).toEqual([firstSampleChoice.id]);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });
});
