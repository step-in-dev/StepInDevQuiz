import { afterEach, describe, expect, it } from 'vitest';
import { PLAYER_TAG, TEST_DOCUMENT_SCRIPT_ID } from '../constants';
import { parseTestDocument } from '../document';
import { sessionSubmittedStorageKey } from '../session-source';
import {
  clearPlayerDom,
  confirmAndSubmit,
  firstSampleChoice,
  firstSampleQuestion,
  mixed,
  mountEmbedded,
  openTextQuestion,
  sample,
  secondSampleQuestion,
  seedOpenTextFirst,
  seedOrder,
  waitFor,
} from '../test/player-harness';
import {
  attemptStorageKey,
  fullNameStorageKey,
  startedAtStorageKey,
  submittedStorageKey,
} from './order';
import { definePlayerElement } from './player-element';

definePlayerElement();

const forwardOnlySample = parseTestDocument({ ...sample, forwardOnly: true });

describe('stepindev-player submit', () => {
  afterEach(clearPlayerDom);

  it('keeps submit local when the document is embedded', async () => {
    const payload = document.createElement('script');
    payload.type = 'application/json';
    payload.id = TEST_DOCUMENT_SCRIPT_ID;
    payload.textContent = JSON.stringify(sample);

    const player = document.createElement(PLAYER_TAG);
    document.body.append(payload, player);
    await waitFor(() => player.shadowRoot?.querySelector('form') instanceof HTMLFormElement);

    await confirmAndSubmit(player);

    await waitFor(() =>
      (player.shadowRoot?.querySelector('.status')?.textContent ?? '').includes(
        'не отправляет результаты',
      ),
    );
  });

  it('uses forward-only confirm text when questions remain', async () => {
    seedOrder(forwardOnlySample);
    const player = mountEmbedded(forwardOnlySample);
    await waitFor(() => player.shadowRoot?.querySelector('form') instanceof HTMLFormElement);

    (player.shadowRoot!.querySelector('button.submit') as HTMLButtonElement).click();
    await waitFor(
      () => player.shadowRoot?.querySelector('.confirm-overlay') instanceof HTMLElement,
    );
    expect(player.shadowRoot?.querySelector('.confirm-message')?.textContent).toBe(
      'Вопросов впереди: 1 — они останутся без ответа.',
    );
  });

  it('uses forward-only confirm text on the last question', async () => {
    seedOrder(forwardOnlySample);
    const player = mountEmbedded(forwardOnlySample);
    await waitFor(() => player.shadowRoot?.querySelector('form') instanceof HTMLFormElement);

    (player.shadowRoot!.querySelector('.next') as HTMLButtonElement).click();
    (player.shadowRoot!.querySelector('button.submit') as HTMLButtonElement).click();
    await waitFor(
      () => player.shadowRoot?.querySelector('.confirm-overlay') instanceof HTMLElement,
    );
    expect(player.shadowRoot?.querySelector('.confirm-message')?.textContent).toBe(
      'Тест будет завершён.',
    );
  });

  it('hides the forward-only note after submit', async () => {
    seedOrder(forwardOnlySample);
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/forward-only');

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      if (init?.method === 'POST') {
        return new Response(
          JSON.stringify({
            correct: 0,
            total: 2,
            questions: forwardOnlySample.questions.map((question) => ({
              questionId: question.id,
              isCorrect: false,
            })),
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } },
        );
      }

      expect(String(input)).toBe('/api/quizzes/forward-only');
      return new Response(JSON.stringify(forwardOnlySample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(
        () => player.shadowRoot?.querySelector('.forward-only-note') instanceof HTMLElement,
      );
      expect((player.shadowRoot!.querySelector('.forward-only-note') as HTMLElement).hidden).toBe(
        false,
      );

      await confirmAndSubmit(player);
      await waitFor(
        () => player.shadowRoot?.querySelector('.status')?.textContent === 'Результат: 0 из 2.',
      );
      expect((player.shadowRoot!.querySelector('.forward-only-note') as HTMLElement).hidden).toBe(
        true,
      );
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('shows a confirm panel before submit and cancels without posting', async () => {
    seedOrder(sample);
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');

    let posted = false;
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      if (init?.method === 'POST') {
        posted = true;
        return new Response(
          JSON.stringify({
            correct: 0,
            total: 2,
            questions: sample.questions.map((question) => ({
              questionId: question.id,
              isCorrect: false,
            })),
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } },
        );
      }

      expect(String(input)).toBe('/api/quizzes/sample');
      return new Response(JSON.stringify(sample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(() => player.shadowRoot?.querySelector('form') instanceof HTMLFormElement);

      const submit = player.shadowRoot?.querySelector('button.submit') as HTMLButtonElement;
      submit.click();
      await waitFor(
        () => player.shadowRoot?.querySelector('.confirm-overlay') instanceof HTMLElement,
      );
      expect(player.shadowRoot?.querySelector('.confirm-message')?.textContent).toBe(
        'После отправки изменить ответы нельзя.',
      );
      expect(player.shadowRoot?.querySelector('.confirm-count')?.textContent).toMatch(
        /Отвечено \d+ из 2\./,
      );
      expect(player.shadowRoot?.querySelector('form')?.inert).toBe(true);

      const cancel = player.shadowRoot?.querySelector('.confirm-cancel');
      expect(cancel).toBeInstanceOf(HTMLButtonElement);
      (cancel as HTMLButtonElement).click();

      await waitFor(() => player.shadowRoot?.querySelector('.confirm-overlay') === null);
      expect(posted).toBe(false);
      expect(player.shadowRoot?.querySelector('form')?.inert).toBe(false);
      expect(player.shadowRoot?.activeElement).toBe(submit);

      submit.click();
      await waitFor(
        () => player.shadowRoot?.querySelector('.confirm-overlay') instanceof HTMLElement,
      );
      document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      await waitFor(() => player.shadowRoot?.querySelector('.confirm-overlay') === null);
      expect(posted).toBe(false);
      expect(player.shadowRoot?.activeElement).toBe(submit);

      await confirmAndSubmit(player);
      await waitFor(
        () => player.shadowRoot?.querySelector('.status')?.textContent === 'Результат: 0 из 2.',
      );
      expect(posted).toBe(true);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('posts answers and shows the score', async () => {
    seedOrder(sample);
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (init?.method === 'POST') {
        expect(url).toBe('/api/quizzes/sample/submit');
        const body = JSON.parse(String(init.body)) as {
          answers: Array<{ questionId: string; choiceIds?: string[] }>;
          focusLossCount?: number;
        };
        expect(body.answers.map((answer) => answer.questionId)).toEqual([
          firstSampleQuestion.id,
          secondSampleQuestion.id,
        ]);
        expect(body.answers[0]?.choiceIds).toEqual([firstSampleChoice.id]);
        expect(body.focusLossCount).toBe(0);
        return new Response(
          JSON.stringify({
            correct: 1,
            total: 2,
            questions: [
              { questionId: firstSampleQuestion.id, isCorrect: true },
              { questionId: secondSampleQuestion.id, isCorrect: false },
            ],
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } },
        );
      }

      expect(url).toBe('/api/quizzes/sample');
      return new Response(JSON.stringify(sample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(() => player.shadowRoot?.querySelector('form') instanceof HTMLFormElement);

      const firstChoice = player.shadowRoot?.querySelector(
        `input[value="${firstSampleChoice.id}"]`,
      );
      expect(firstChoice).toBeInstanceOf(HTMLInputElement);
      (firstChoice as HTMLInputElement).checked = true;
      firstChoice?.dispatchEvent(new Event('change', { bubbles: true }));

      await confirmAndSubmit(player);

      await waitFor(
        () => player.shadowRoot?.querySelector('.status')?.textContent === 'Результат: 1 из 2.',
      );
      expect(
        (player.shadowRoot?.querySelector('.progress-header') as HTMLElement | null)?.hidden,
      ).toBe(true);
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

  it('posts answers and shows correct count with points when weighted', async () => {
    seedOrder(sample);
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (init?.method === 'POST') {
        return new Response(
          JSON.stringify({
            correct: 3,
            total: 4,
            questions: [
              { questionId: firstSampleQuestion.id, isCorrect: true },
              { questionId: secondSampleQuestion.id, isCorrect: false },
            ],
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } },
        );
      }

      expect(url).toBe('/api/quizzes/sample');
      return new Response(JSON.stringify(sample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(() => player.shadowRoot?.querySelector('form') instanceof HTMLFormElement);

      await confirmAndSubmit(player);

      await waitFor(
        () =>
          player.shadowRoot?.querySelector('.status')?.textContent ===
          'Верно: 1 из 2. Баллы: 3 из 4.',
      );
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('posts open-text answers as text fields', async () => {
    seedOpenTextFirst();
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/mixed');

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (init?.method === 'POST') {
        expect(url).toBe('/api/quizzes/mixed/submit');
        const body = JSON.parse(String(init.body)) as {
          answers: Array<{ questionId: string; text?: string; choiceIds?: string[] }>;
        };
        const openText = body.answers.find((answer) => answer.questionId === openTextQuestion.id);
        expect(openText).toEqual({ questionId: openTextQuestion.id, text: 'Paris' });
        expect(openText).not.toHaveProperty('choiceIds');
        expect(
          body.answers
            .filter((answer) => answer.questionId !== openTextQuestion.id)
            .every((answer) => Array.isArray(answer.choiceIds)),
        ).toBe(true);
        return new Response(
          JSON.stringify({
            correct: 1,
            total: 3,
            questions: mixed.questions.map((question) => ({
              questionId: question.id,
              isCorrect: question.id === openTextQuestion.id,
            })),
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } },
        );
      }

      expect(url).toBe('/api/quizzes/mixed');
      return new Response(JSON.stringify(mixed), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(
        () => player.shadowRoot?.querySelector('input[type="text"]') instanceof HTMLInputElement,
      );

      const input = player.shadowRoot!.querySelector('input[type="text"]') as HTMLInputElement;
      input.value = 'Paris';
      input.dispatchEvent(new Event('input', { bubbles: true }));

      await confirmAndSubmit(player);

      await waitFor(
        () => player.shadowRoot?.querySelector('.status')?.textContent === 'Результат: 1 из 3.',
      );
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('includes attemptId and fullName in the submit payload and hides actions after success', async () => {
    seedOrder(sample);
    const attemptId = '11111111-1111-1111-1111-111111111111';
    const fullName = 'Иванов Иван';
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');
    player.setAttribute('attempt-id', attemptId);
    player.setAttribute('full-name', fullName);

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (init?.method === 'POST') {
        expect(url).toBe('/api/quizzes/sample/submit');
        const body = JSON.parse(String(init.body)) as {
          attemptId?: string;
          fullName?: string;
          focusLossCount?: number;
          answers: unknown[];
        };
        expect(body.attemptId).toBe(attemptId);
        expect(body.fullName).toBe(fullName);
        expect(typeof body.focusLossCount).toBe('number');
        expect(body.focusLossCount).toBeGreaterThanOrEqual(0);
        return new Response(
          JSON.stringify({
            correct: 0,
            total: 2,
            questions: sample.questions.map((question) => ({
              questionId: question.id,
              isCorrect: false,
            })),
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } },
        );
      }

      expect(url).toBe(`/api/quizzes/sample?attemptId=${encodeURIComponent(attemptId)}`);
      return new Response(JSON.stringify(sample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(() => player.shadowRoot?.querySelector('form') instanceof HTMLFormElement);

      await confirmAndSubmit(player);

      await waitFor(
        () => player.shadowRoot?.querySelector('.status')?.textContent === 'Результат: 0 из 2.',
      );
      expect((player.shadowRoot?.querySelector('.actions') as HTMLElement | null)?.hidden).toBe(
        true,
      );
      expect(sessionStorage.getItem(sessionSubmittedStorageKey('sample'))).toBe('1');
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('clears stale tracked state when mounted without attempt-id', async () => {
    seedOrder(sample);
    const previousAttempt = '11111111-1111-1111-1111-111111111111';
    sessionStorage.setItem(attemptStorageKey(sample), previousAttempt);
    sessionStorage.setItem(fullNameStorageKey(sample), 'Иванов Иван');
    sessionStorage.setItem(submittedStorageKey(sample), '1');
    sessionStorage.setItem(sessionSubmittedStorageKey('sample'), '1');
    sessionStorage.setItem(startedAtStorageKey(sample), String(Date.now() - 60_000));

    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (init?.method === 'POST') {
        expect(url).toBe('/api/quizzes/sample/submit');
        const body = JSON.parse(String(init.body)) as {
          attemptId?: string;
          fullName?: string;
          answers: unknown[];
        };
        expect(body.attemptId).toBeUndefined();
        expect(body.fullName).toBeUndefined();
        return new Response(
          JSON.stringify({
            correct: 0,
            total: 2,
            questions: sample.questions.map((question) => ({
              questionId: question.id,
              isCorrect: false,
            })),
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } },
        );
      }

      expect(url).toBe('/api/quizzes/sample');
      return new Response(JSON.stringify(sample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(() => {
        const submit = player.shadowRoot?.querySelector(
          'button.submit',
        ) as HTMLButtonElement | null;
        return submit?.disabled === false;
      });

      expect(sessionStorage.getItem(attemptStorageKey(sample))).toBeNull();
      expect(sessionStorage.getItem(fullNameStorageKey(sample))).toBeNull();
      expect(sessionStorage.getItem(submittedStorageKey(sample))).toBeNull();
      expect(sessionStorage.getItem(sessionSubmittedStorageKey('sample'))).toBeNull();
      expect(sessionStorage.getItem(startedAtStorageKey(sample))).toBeNull();

      await confirmAndSubmit(player);
      await waitFor(
        () => player.shadowRoot?.querySelector('.status')?.textContent === 'Результат: 0 из 2.',
      );
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('restores stored fullName when attempt-id is set without full-name', async () => {
    seedOrder(sample);
    const attemptId = '11111111-1111-1111-1111-111111111111';
    const fullName = 'Иванов Иван';
    sessionStorage.setItem(attemptStorageKey(sample), attemptId);
    sessionStorage.setItem(fullNameStorageKey(sample), fullName);

    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');
    player.setAttribute('attempt-id', attemptId);

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (init?.method === 'POST') {
        const body = JSON.parse(String(init.body)) as {
          attemptId?: string;
          fullName?: string;
        };
        expect(body.attemptId).toBe(attemptId);
        expect(body.fullName).toBe(fullName);
        return new Response(
          JSON.stringify({
            correct: 0,
            total: 2,
            questions: sample.questions.map((question) => ({
              questionId: question.id,
              isCorrect: false,
            })),
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } },
        );
      }

      expect(url).toBe(`/api/quizzes/sample?attemptId=${encodeURIComponent(attemptId)}`);
      return new Response(JSON.stringify(sample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(() => player.shadowRoot?.querySelector('form') instanceof HTMLFormElement);
      await confirmAndSubmit(player);
      await waitFor(
        () => player.shadowRoot?.querySelector('.status')?.textContent === 'Результат: 0 из 2.',
      );
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('clears the session gate submitted flag when attempt-id changes', async () => {
    seedOrder(sample);
    const firstAttempt = '11111111-1111-1111-1111-111111111111';
    const secondAttempt = '22222222-2222-2222-2222-222222222222';
    sessionStorage.setItem(attemptStorageKey(sample), firstAttempt);
    sessionStorage.setItem(submittedStorageKey(sample), '1');
    sessionStorage.setItem(sessionSubmittedStorageKey('sample'), '1');

    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');
    player.setAttribute('attempt-id', secondAttempt);

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async () =>
      new Response(JSON.stringify(sample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });

    try {
      document.body.append(player);
      await waitFor(() => {
        const submit = player.shadowRoot?.querySelector(
          'button.submit',
        ) as HTMLButtonElement | null;
        return submit?.disabled === false;
      });
      expect(sessionStorage.getItem(submittedStorageKey(sample))).toBeNull();
      expect(sessionStorage.getItem(sessionSubmittedStorageKey('sample'))).toBeNull();
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('clears submitted state for a new attempt-id while keeping stored answers', async () => {
    seedOrder(sample);
    const firstAttempt = '11111111-1111-1111-1111-111111111111';
    const secondAttempt = '22222222-2222-2222-2222-222222222222';
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');
    player.setAttribute('attempt-id', firstAttempt);

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (_input, init) => {
      if (init?.method === 'POST') {
        return new Response(
          JSON.stringify({
            correct: 0,
            total: 2,
            questions: sample.questions.map((question) => ({
              questionId: question.id,
              isCorrect: false,
            })),
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } },
        );
      }

      return new Response(JSON.stringify(sample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(() => player.shadowRoot?.querySelector('form') instanceof HTMLFormElement);

      const firstChoice = player.shadowRoot?.querySelector(
        `input[value="${firstSampleChoice.id}"]`,
      ) as HTMLInputElement;
      firstChoice.checked = true;
      firstChoice.dispatchEvent(new Event('change', { bubbles: true }));

      await confirmAndSubmit(player);
      await waitFor(
        () => player.shadowRoot?.querySelector('.status')?.textContent === 'Результат: 0 из 2.',
      );
      const submitAfterFirst = player.shadowRoot?.querySelector(
        'button.submit',
      ) as HTMLButtonElement;
      expect(submitAfterFirst.disabled).toBe(true);

      player.setAttribute('attempt-id', secondAttempt);
      await waitFor(() => {
        const submit = player.shadowRoot?.querySelector(
          'button.submit',
        ) as HTMLButtonElement | null;
        const choice = player.shadowRoot?.querySelector(
          `input[value="${firstSampleChoice.id}"]`,
        ) as HTMLInputElement | null;
        return submit?.disabled === false && choice?.checked === true;
      });
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('keeps submit disabled after HTTP 409 already submitted', async () => {
    seedOrder(sample);
    const attemptId = '22222222-2222-2222-2222-222222222222';
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');
    player.setAttribute('attempt-id', attemptId);

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      if (init?.method === 'POST') {
        return new Response(JSON.stringify({ error: 'already' }), {
          status: 409,
          headers: { 'Content-Type': 'application/json' },
        });
      }

      expect(String(input)).toBe(`/api/quizzes/sample?attemptId=${encodeURIComponent(attemptId)}`);
      return new Response(JSON.stringify(sample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(() => player.shadowRoot?.querySelector('form') instanceof HTMLFormElement);

      const submit = player.shadowRoot?.querySelector('button.submit') as HTMLButtonElement;
      await confirmAndSubmit(player);

      await waitFor(
        () =>
          player.shadowRoot?.querySelector('.status')?.textContent ===
          'Вы уже отправили ответы по этой попытке.',
      );
      expect(submit.disabled).toBe(true);
      expect(sessionStorage.getItem(sessionSubmittedStorageKey('sample'))).toBe('1');
      expect(player.shadowRoot?.querySelector('.status.error')).toBeNull();
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('shows a submit error and re-enables the button', async () => {
    seedOrder(sample);
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      if (init?.method === 'POST') {
        return new Response('boom', { status: 500 });
      }

      expect(String(input)).toBe('/api/quizzes/sample');
      return new Response(JSON.stringify(sample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(() => player.shadowRoot?.querySelector('form') instanceof HTMLFormElement);

      const submit = player.shadowRoot?.querySelector('button.submit') as HTMLButtonElement;
      await confirmAndSubmit(player);

      await waitFor(
        () =>
          player.shadowRoot?.querySelector('.status.error')?.textContent ===
          'Не удалось отправить ответы.',
      );
      expect(submit.disabled).toBe(false);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('does not open confirm on form submit; click on Закончить тест still does', async () => {
    // jsdom does not imply-submit on Enter; guard the residual form submit path instead.
    seedOpenTextFirst();
    const player = mountEmbedded(mixed);
    await waitFor(
      () => player.shadowRoot?.querySelector('input[type="text"]') instanceof HTMLInputElement,
    );

    player.shadowRoot
      ?.querySelector('form')
      ?.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));

    expect(player.shadowRoot?.querySelector('.confirm-overlay')).toBeNull();

    (player.shadowRoot!.querySelector('button.submit') as HTMLButtonElement).click();
    await waitFor(
      () => player.shadowRoot?.querySelector('.confirm-overlay') instanceof HTMLElement,
    );
  });
});
