import { afterEach, describe, expect, it } from 'vitest';
import { PLAYER_TAG, SESSION_TAG } from '../constants';
import { parseTestDocument } from '../document';
import { startedAtStorageKey } from '../player/order';
import { definePlayerElement } from '../player/player-element';
import { clearPlayerDom, sample, seedOrder, waitFor } from '../test/player-harness';
import {
  defineQuizSessionElement,
  quizCodeFromSrc,
  StepindevQuizSessionElement,
  sessionSubmittedStorageKey,
} from './quiz-session-element';

definePlayerElement();
defineQuizSessionElement();

const code = 'ABC123';
const src = `/api/quizzes/${code}`;
const attemptId = '11111111-1111-1111-1111-111111111111';

describe('quizCodeFromSrc', () => {
  it('uses the last path segment', () => {
    expect(quizCodeFromSrc('/api/quizzes/ABC123')).toBe('ABC123');
    expect(quizCodeFromSrc('/api/quizzes/ABC123/')).toBe('ABC123');
  });
});

describe('stepindev-quiz-session', () => {
  afterEach(clearPlayerDom);

  it('mounts the player without attempt-id when collection is off', async () => {
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input) => {
      const url = String(input);
      if (url.endsWith('/taking')) {
        return jsonResponse({ collectStudentInfo: false });
      }

      if (url === src) {
        return jsonResponse(sample);
      }

      throw new Error(`Unexpected fetch: ${url}`);
    };

    try {
      const session = mountSession(src);
      await waitFor(() => session.querySelector(PLAYER_TAG) !== null);
      const player = session.querySelector(PLAYER_TAG)!;
      expect(player.getAttribute('src')).toBe(src);
      expect(player.getAttribute('attempt-id')).toBeNull();
      expect(session.shadowRoot?.querySelector('slot')).not.toBeNull();
      expect(session.shadowRoot?.querySelector('style[data-host-base]')?.textContent).toContain(
        'display: block',
      );
      await waitFor(() => player.shadowRoot?.querySelector('h1')?.textContent === sample.title);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('locks the tab after an untracked submission on reload', async () => {
    sessionStorage.setItem(sessionSubmittedStorageKey(code), '1');
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input) => {
      const url = String(input);
      if (url.endsWith('/taking')) {
        return jsonResponse({ collectStudentInfo: false });
      }

      throw new Error(`Unexpected fetch: ${url}`);
    };

    try {
      const session = mountSession(src);
      await waitFor(
        () =>
          session.shadowRoot?.querySelector('.status')?.textContent ===
          'Вы уже отправили ответы по этой попытке. Чтобы пройти тест ещё раз, откройте его в новой вкладке.',
      );
      expect(session.querySelector(PLAYER_TAG)).toBeNull();
      expect(sessionStorage.getItem(sessionSubmittedStorageKey(code))).toBe('1');
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('locks the tab after untracked timed auto-submit on reload', async () => {
    const timed = parseTestDocument({ ...sample, timeLimitMinutes: 1 });
    seedOrder(timed);
    sessionStorage.setItem(startedAtStorageKey(timed), String(Date.now() - 120_000));

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (url.endsWith('/taking')) {
        return jsonResponse({ collectStudentInfo: false });
      }

      if (init?.method === 'POST' && url.endsWith('/submit')) {
        return jsonResponse({
          correct: 0,
          total: timed.questions.length,
          questions: timed.questions.map((question) => ({
            questionId: question.id,
            isCorrect: false,
          })),
        });
      }

      if (url === src) {
        return jsonResponse(timed);
      }

      throw new Error(`Unexpected fetch: ${url}`);
    };

    try {
      const session = mountSession(src);
      await waitFor(() => session.querySelector(PLAYER_TAG) !== null);
      const player = session.querySelector(PLAYER_TAG)!;
      await waitFor(
        () => player.shadowRoot?.querySelector('.status')?.textContent === 'Результат: 0 из 2.',
      );
      expect(sessionStorage.getItem(sessionSubmittedStorageKey(code))).toBe('1');

      session.remove();
      const reloaded = mountSession(src);
      await waitFor(
        () =>
          reloaded.shadowRoot?.querySelector('.status')?.textContent ===
          'Вы уже отправили ответы по этой попытке. Чтобы пройти тест ещё раз, откройте его в новой вкладке.',
      );
      expect(reloaded.querySelector(PLAYER_TAG)).toBeNull();
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('locks the tab when a tracked attempt leftover exists and collection is off', async () => {
    sessionStorage.setItem(`stepindev.attempt:${code}`, attemptId);
    sessionStorage.setItem(`stepindev.fullName:${code}`, 'Иванов Иван');
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input) => {
      const url = String(input);
      if (url.endsWith('/taking')) {
        return jsonResponse({ collectStudentInfo: false });
      }

      throw new Error(`Unexpected fetch: ${url}`);
    };

    try {
      const session = mountSession(src);
      await waitFor(
        () =>
          session.shadowRoot?.querySelector('.status')?.textContent ===
          'Вы уже отправили ответы по этой попытке. Чтобы пройти тест ещё раз, откройте его в новой вкладке.',
      );
      expect(session.querySelector(PLAYER_TAG)).toBeNull();
      expect(sessionStorage.getItem(`stepindev.attempt:${code}`)).toBe(attemptId);
      expect(sessionStorage.getItem(`stepindev.fullName:${code}`)).toBe('Иванов Иван');
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('shows the name form, creates an attempt, then mounts the player', async () => {
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (url.endsWith('/taking')) {
        return jsonResponse({ collectStudentInfo: true });
      }

      if (url.endsWith('/attempts') && init?.method === 'POST') {
        const body = JSON.parse(String(init.body)) as { fullName: string };
        expect(body.fullName).toBe('Иванов Иван');
        return jsonResponse({ attemptId, openedAt: '2026-01-01T00:00:00Z' });
      }

      if (url === src || url.startsWith(`${src}?`)) {
        return jsonResponse(sample);
      }

      throw new Error(`Unexpected fetch: ${url}`);
    };

    try {
      const session = mountSession(src);
      await waitFor(
        () => session.shadowRoot?.querySelector('input#fullName') instanceof HTMLInputElement,
      );

      const input = session.shadowRoot!.querySelector('input#fullName') as HTMLInputElement;
      const form = session.shadowRoot!.querySelector('form')!;
      input.value = 'Иванов Иван';
      form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));

      await waitFor(() => session.querySelector(PLAYER_TAG) !== null);
      const player = session.querySelector(PLAYER_TAG)!;
      expect(player.getAttribute('attempt-id')).toBe(attemptId);
      expect(player.getAttribute('full-name')).toBe('Иванов Иван');
      expect(sessionStorage.getItem(`stepindev.attempt:${code}`)).toBe(attemptId);
      expect(sessionStorage.getItem(`stepindev.fullName:${code}`)).toBe('Иванов Иван');
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('clears a prior untracked submitted flag when creating a tracked attempt', async () => {
    sessionStorage.setItem(sessionSubmittedStorageKey(code), '1');
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (url.endsWith('/taking')) {
        return jsonResponse({ collectStudentInfo: true });
      }

      if (url.endsWith('/attempts') && init?.method === 'POST') {
        return jsonResponse({ attemptId, openedAt: '2026-01-01T00:00:00Z' });
      }

      if (url === src || url.startsWith(`${src}?`)) {
        return jsonResponse(sample);
      }

      throw new Error(`Unexpected fetch: ${url}`);
    };

    try {
      const session = mountSession(src);
      await waitFor(
        () => session.shadowRoot?.querySelector('input#fullName') instanceof HTMLInputElement,
      );

      const input = session.shadowRoot!.querySelector('input#fullName') as HTMLInputElement;
      const form = session.shadowRoot!.querySelector('form')!;
      input.value = 'Иванов Иван';
      form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));

      await waitFor(() => session.querySelector(PLAYER_TAG) !== null);
      expect(sessionStorage.getItem(sessionSubmittedStorageKey(code))).toBeNull();
      expect(sessionStorage.getItem(`stepindev.attempt:${code}`)).toBe(attemptId);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('keeps the entered fullName when create-attempt returns not ready', async () => {
    const notReady = 'Тест не готов к прохождению: У вопроса 1 пустая формулировка.';
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (url.endsWith('/taking')) {
        return jsonResponse({ collectStudentInfo: true });
      }

      if (url.endsWith('/attempts') && init?.method === 'POST') {
        return new Response(
          JSON.stringify({
            error: notReady,
            issues: [{ questionId: 'q1', questionNumber: 1, message: 'empty' }],
          }),
          {
            status: 409,
            headers: { 'Content-Type': 'application/json' },
          },
        );
      }

      throw new Error(`Unexpected fetch: ${url}`);
    };

    try {
      const session = mountSession(src);
      await waitFor(
        () => session.shadowRoot?.querySelector('input#fullName') instanceof HTMLInputElement,
      );

      const input = session.shadowRoot!.querySelector('input#fullName') as HTMLInputElement;
      const form = session.shadowRoot!.querySelector('form')!;
      input.value = 'Иванов Иван';
      form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));

      await waitFor(() => session.shadowRoot?.querySelector('.error')?.textContent === notReady);
      const restored = session.shadowRoot!.querySelector('input#fullName') as HTMLInputElement;
      expect(restored.value).toBe('Иванов Иван');
      expect(session.querySelector(PLAYER_TAG)).toBeNull();
      expect(sessionStorage.getItem(`stepindev.attempt:${code}`)).toBeNull();
      expect(sessionStorage.getItem(`stepindev.fullName:${code}`)).toBeNull();
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('resumes a stored attempt and mounts the player', async () => {
    sessionStorage.setItem(`stepindev.attempt:${code}`, attemptId);
    sessionStorage.setItem(`stepindev.fullName:${code}`, 'Иванов Иван');
    const originalFetch = globalThis.fetch;
    let documentGets = 0;
    globalThis.fetch = async (input) => {
      const url = String(input);
      if (url.endsWith('/taking')) {
        return jsonResponse({ collectStudentInfo: true });
      }

      if (url.includes('attemptId=')) {
        documentGets += 1;
        return jsonResponse(sample);
      }

      if (url === src) {
        documentGets += 1;
        return jsonResponse(sample);
      }

      throw new Error(`Unexpected fetch: ${url}`);
    };

    try {
      const session = mountSession(src);
      await waitFor(() => session.querySelector(PLAYER_TAG) !== null);
      const player = session.querySelector(PLAYER_TAG)!;
      expect(player.getAttribute('attempt-id')).toBe(attemptId);
      expect(player.getAttribute('full-name')).toBe('Иванов Иван');
      // Gate probes, then the player loads again — keep today's duplicate GET.
      await waitFor(() => documentGets >= 2);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('shows the hardcoded already-submitted message on resume 409', async () => {
    sessionStorage.setItem(`stepindev.attempt:${code}`, attemptId);
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input) => {
      const url = String(input);
      if (url.endsWith('/taking')) {
        return jsonResponse({ collectStudentInfo: true });
      }

      if (url.includes('attemptId=')) {
        return new Response(JSON.stringify({ error: 'Попытка уже отправлена.' }), {
          status: 409,
          headers: { 'Content-Type': 'application/json' },
        });
      }

      throw new Error(`Unexpected fetch: ${url}`);
    };

    try {
      const session = mountSession(src);
      await waitFor(
        () =>
          session.shadowRoot?.querySelector('.status')?.textContent ===
          'Вы уже отправили ответы по этой попытке. Чтобы пройти тест ещё раз, откройте его в новой вкладке.',
      );
      expect(sessionStorage.getItem(`stepindev.attempt:${code}`)).toBe(attemptId);
      expect(sessionStorage.getItem(sessionSubmittedStorageKey(code))).toBe('1');
      expect(session.querySelector(PLAYER_TAG)).toBeNull();
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('keeps the attempt when resume returns issues', async () => {
    sessionStorage.setItem(`stepindev.attempt:${code}`, attemptId);
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input) => {
      const url = String(input);
      if (url.endsWith('/taking')) {
        return jsonResponse({ collectStudentInfo: true });
      }

      if (url.includes('attemptId=')) {
        return new Response(
          JSON.stringify({
            error: 'Тест ещё редактируется.',
            issues: [{ questionId: 'q1', questionNumber: 1, message: 'empty' }],
          }),
          { status: 400, headers: { 'Content-Type': 'application/json' } },
        );
      }

      throw new Error(`Unexpected fetch: ${url}`);
    };

    try {
      const session = mountSession(src);
      await waitFor(
        () =>
          session.shadowRoot?.querySelector('.error')?.textContent === 'Тест ещё редактируется.',
      );
      expect(sessionStorage.getItem(`stepindev.attempt:${code}`)).toBe(attemptId);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('shows the name form when an invalid attempt has no stored fullName', async () => {
    sessionStorage.setItem(`stepindev.attempt:${code}`, attemptId);
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input) => {
      const url = String(input);
      if (url.endsWith('/taking')) {
        return jsonResponse({ collectStudentInfo: true });
      }

      if (url.includes('attemptId=')) {
        return new Response(JSON.stringify({ error: 'Попытка не найдена.' }), {
          status: 400,
          headers: { 'Content-Type': 'application/json' },
        });
      }

      throw new Error(`Unexpected fetch: ${url}`);
    };

    try {
      const session = mountSession(src);
      await waitFor(
        () => session.shadowRoot?.querySelector('input#fullName') instanceof HTMLInputElement,
      );
      expect(sessionStorage.getItem(`stepindev.attempt:${code}`)).toBeNull();
      expect(session.shadowRoot?.querySelector('.error')?.textContent).toBe('Попытка не найдена.');
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('silently recreates an attempt with the stored fullName when the old one is missing', async () => {
    const newAttemptId = '22222222-2222-2222-2222-222222222222';
    sessionStorage.setItem(`stepindev.attempt:${code}`, attemptId);
    sessionStorage.setItem(`stepindev.fullName:${code}`, 'Иванов Иван');
    let createPosts = 0;
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (url.endsWith('/taking')) {
        return jsonResponse({ collectStudentInfo: true });
      }

      if (url.includes(`attemptId=${encodeURIComponent(attemptId)}`)) {
        return new Response(JSON.stringify({ error: 'Попытка не найдена.' }), {
          status: 400,
          headers: { 'Content-Type': 'application/json' },
        });
      }

      if (url.endsWith('/attempts') && init?.method === 'POST') {
        createPosts += 1;
        const body = JSON.parse(String(init.body)) as { fullName: string };
        expect(body.fullName).toBe('Иванов Иван');
        return jsonResponse({ attemptId: newAttemptId, openedAt: '2026-01-01T00:00:00Z' });
      }

      if (url === src || url.startsWith(`${src}?`)) {
        return jsonResponse(sample);
      }

      throw new Error(`Unexpected fetch: ${url}`);
    };

    try {
      const session = mountSession(src);
      await waitFor(() => session.querySelector(PLAYER_TAG) !== null);
      const player = session.querySelector(PLAYER_TAG)!;
      expect(createPosts).toBe(1);
      expect(player.getAttribute('attempt-id')).toBe(newAttemptId);
      expect(player.getAttribute('full-name')).toBe('Иванов Иван');
      expect(sessionStorage.getItem(`stepindev.attempt:${code}`)).toBe(newAttemptId);
      expect(session.shadowRoot?.querySelector('input#fullName')).toBeNull();
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('locks the tab when a missing attempt was already submitted in this tab', async () => {
    sessionStorage.setItem(`stepindev.attempt:${code}`, attemptId);
    sessionStorage.setItem(`stepindev.fullName:${code}`, 'Иванов Иван');
    sessionStorage.setItem(sessionSubmittedStorageKey(code), '1');
    let createPosts = 0;
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (url.endsWith('/taking')) {
        return jsonResponse({ collectStudentInfo: true });
      }

      if (url.includes('attemptId=')) {
        return new Response(JSON.stringify({ error: 'Попытка не найдена.' }), {
          status: 400,
          headers: { 'Content-Type': 'application/json' },
        });
      }

      if (url.endsWith('/attempts') && init?.method === 'POST') {
        createPosts += 1;
        return jsonResponse({ attemptId: '33333333-3333-3333-3333-333333333333' });
      }

      throw new Error(`Unexpected fetch: ${url}`);
    };

    try {
      const session = mountSession(src);
      await waitFor(
        () =>
          session.shadowRoot?.querySelector('.status')?.textContent ===
          'Вы уже отправили ответы по этой попытке. Чтобы пройти тест ещё раз, откройте его в новой вкладке.',
      );
      expect(createPosts).toBe(0);
      expect(sessionStorage.getItem(`stepindev.attempt:${code}`)).toBeNull();
      expect(session.querySelector(PLAYER_TAG)).toBeNull();
      expect(session.shadowRoot?.querySelector('input#fullName')).toBeNull();
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('clears leftover attempt state and mounts immediately in practice mode', async () => {
    const code = 'PRACTC';
    const practiceSrc = `/api/quizzes/${code}`;
    sessionStorage.setItem(`stepindev.attempt:${code}`, 'old-attempt');
    sessionStorage.setItem(sessionSubmittedStorageKey(code), '1');
    sessionStorage.setItem(`stepindev.fullName:${code}`, 'Иванов');

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input) => {
      const url = String(input);
      if (url.endsWith('/taking')) {
        return jsonResponse({ collectStudentInfo: false, practice: true });
      }

      if (url === practiceSrc) {
        return jsonResponse(sample);
      }

      throw new Error(`Unexpected fetch: ${url}`);
    };

    try {
      const session = mountSession(practiceSrc);
      await waitFor(() => session.querySelector(PLAYER_TAG) !== null);
      expect(sessionStorage.getItem(`stepindev.attempt:${code}`)).toBeNull();
      expect(sessionStorage.getItem(sessionSubmittedStorageKey(code))).toBeNull();
      expect(session.shadowRoot?.textContent ?? '').not.toContain('уже отправили');
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('shows an error when /taking fails', async () => {
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async () =>
      new Response('', { status: 404, headers: { 'Content-Type': 'application/json' } });

    try {
      const session = mountSession(src);
      await waitFor(
        () =>
          session.shadowRoot?.querySelector('.error')?.textContent === 'Не удалось открыть тест.',
      );
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('loads once when upgraded with src already set', async () => {
    const tag = `stepindev-quiz-session-upgrade-${crypto.randomUUID()}`;
    let takingCount = 0;
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input) => {
      const url = String(input);
      if (url.endsWith('/taking')) {
        takingCount += 1;
        return jsonResponse({ collectStudentInfo: false });
      }

      if (url === src) {
        return jsonResponse(sample);
      }

      throw new Error(`Unexpected fetch: ${url}`);
    };

    try {
      document.body.innerHTML = `<${tag} src="${src}"></${tag}>`;
      customElements.define(tag, class extends StepindevQuizSessionElement {});
      const session = document.body.querySelector(tag) as HTMLElement;
      await waitFor(() => session.querySelector(PLAYER_TAG) !== null);
      expect(takingCount).toBe(1);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('re-shows the name form when POST /attempts fails', async () => {
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (url.endsWith('/taking')) {
        return jsonResponse({ collectStudentInfo: true });
      }

      if (url.endsWith('/attempts') && init?.method === 'POST') {
        return new Response(JSON.stringify({ error: 'Имя слишком длинное.' }), {
          status: 400,
          headers: { 'Content-Type': 'application/json' },
        });
      }

      throw new Error(`Unexpected fetch: ${url}`);
    };

    try {
      const session = mountSession(src);
      await waitFor(
        () => session.shadowRoot?.querySelector('input#fullName') instanceof HTMLInputElement,
      );

      const input = session.shadowRoot!.querySelector('input#fullName') as HTMLInputElement;
      const form = session.shadowRoot!.querySelector('form')!;
      input.value = 'Иванов Иван';
      form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));

      await waitFor(
        () => session.shadowRoot?.querySelector('.error')?.textContent === 'Имя слишком длинное.',
      );
      expect(session.querySelector(PLAYER_TAG)).toBeNull();
      expect(sessionStorage.getItem(`stepindev.attempt:${code}`)).toBeNull();
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('keeps the attempt storage on resume 404', async () => {
    sessionStorage.setItem(`stepindev.attempt:${code}`, attemptId);
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input) => {
      const url = String(input);
      if (url.endsWith('/taking')) {
        return jsonResponse({ collectStudentInfo: true });
      }

      if (url.includes('attemptId=')) {
        return new Response(JSON.stringify({ error: 'Тест не найден.' }), {
          status: 404,
          headers: { 'Content-Type': 'application/json' },
        });
      }

      throw new Error(`Unexpected fetch: ${url}`);
    };

    try {
      const session = mountSession(src);
      await waitFor(
        () => session.shadowRoot?.querySelector('.error')?.textContent === 'Тест не найден.',
      );
      expect(sessionStorage.getItem(`stepindev.attempt:${code}`)).toBe(attemptId);
      expect(session.querySelector(PLAYER_TAG)).toBeNull();
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('ignores a stale boot when src changes before /taking returns', async () => {
    const otherSrc = '/api/quizzes/OTHER1';
    let releaseTaking!: () => void;
    const takingGate = new Promise<void>((resolve) => {
      releaseTaking = resolve;
    });
    let takingCalls = 0;
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input) => {
      const url = String(input);
      if (url.endsWith('/taking')) {
        takingCalls += 1;
        if (url.startsWith(src)) {
          await takingGate;
          return jsonResponse({ collectStudentInfo: false });
        }

        return jsonResponse({ collectStudentInfo: false });
      }

      if (url === otherSrc || url === src) {
        return jsonResponse(sample);
      }

      throw new Error(`Unexpected fetch: ${url}`);
    };

    try {
      const session = mountSession(src);
      session.setAttribute('src', otherSrc);
      releaseTaking();
      await waitFor(() => session.querySelector(PLAYER_TAG) !== null);
      const player = session.querySelector(PLAYER_TAG)!;
      expect(player.getAttribute('src')).toBe(otherSrc);
      expect(takingCalls).toBeGreaterThanOrEqual(2);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });
});

function mountSession(sessionSrc: string): HTMLElement {
  const session = document.createElement(SESSION_TAG);
  session.setAttribute('src', sessionSrc);
  document.body.append(session);
  return session;
}

function jsonResponse(body: unknown): Response {
  return new Response(JSON.stringify(body), {
    status: 200,
    headers: { 'Content-Type': 'application/json' },
  });
}
