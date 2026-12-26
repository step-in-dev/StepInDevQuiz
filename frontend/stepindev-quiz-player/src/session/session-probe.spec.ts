import { afterEach, describe, expect, it } from 'vitest';
import { PLAYER_TAG, SESSION_TAG } from '../constants';
import { definePlayerElement } from '../player/player-element';
import { clearPlayerDom, jsonResponse, stubFetch, waitFor } from '../test/player-harness';
import { probeAttemptDocument } from './gate-render';
import { defineQuizSessionElement, type StepindevQuizSessionElement } from './quiz-session-element';

definePlayerElement();
defineQuizSessionElement();

const COPY = {
  notReady: 'Тест не готов к прохождению.',
  notFound: 'Тест не найден.',
  loadFailed: 'Не удалось открыть тест.',
};

const code = 'ABC123';
const src = `/api/quizzes/${code}`;
const attemptId = '11111111-1111-1111-1111-111111111111';

describe('probeAttemptDocument', () => {
  afterEach(clearPlayerDom);

  it('returns ok with response on 200', async () => {
    stubFetch(async () => jsonResponse({ id: 'q1' }, 200));

    const outcome = await probeAttemptDocument(src, attemptId, COPY);
    expect(outcome.kind).toBe('ok');
    if (outcome.kind === 'ok') {
      expect(await outcome.response.json()).toEqual({ id: 'q1' });
    }
  });

  it('returns conflict on 409', async () => {
    stubFetch(async () => jsonResponse({ error: 'already submitted' }, 409));

    const outcome = await probeAttemptDocument(src, attemptId, COPY);
    expect(outcome).toEqual({ kind: 'conflict' });
  });

  it('returns error when response contains issues array', async () => {
    stubFetch(async () => jsonResponse({ error: 'Не хватает вариантов.', issues: ['a'] }, 400));

    const outcome = await probeAttemptDocument(src, attemptId, COPY);
    expect(outcome).toEqual({ kind: 'error', message: 'Не хватает вариантов.' });
  });

  it('falls back to notReady when issues array has no error message', async () => {
    stubFetch(async () => jsonResponse({ issues: ['a'] }, 400));

    const outcome = await probeAttemptDocument(src, attemptId, COPY);
    expect(outcome).toEqual({ kind: 'error', message: COPY.notReady });
  });

  it('returns error on 404 with server message or fallback', async () => {
    stubFetch(async () => jsonResponse({}, 404));
    expect(await probeAttemptDocument(src, attemptId, COPY)).toEqual({
      kind: 'error',
      message: COPY.notFound,
    });

    stubFetch(async () => jsonResponse({ error: 'Удалён.' }, 404));
    expect(await probeAttemptDocument(src, attemptId, COPY)).toEqual({
      kind: 'error',
      message: 'Удалён.',
    });
  });

  it('returns recoverable on 400 without issues', async () => {
    stubFetch(async () => jsonResponse({ error: 'Попытка удалена.' }, 400));
    expect(await probeAttemptDocument(src, attemptId, COPY)).toEqual({
      kind: 'recoverable',
      message: 'Попытка удалена.',
    });

    stubFetch(async () => jsonResponse({}, 400));
    expect(await probeAttemptDocument(src, attemptId, COPY)).toEqual({
      kind: 'recoverable',
      message: null,
    });
  });

  it('returns error on 5xx and network failure', async () => {
    stubFetch(async () => jsonResponse({ error: 'Сервер недоступен.' }, 500));
    expect(await probeAttemptDocument(src, attemptId, COPY)).toEqual({
      kind: 'error',
      message: 'Сервер недоступен.',
    });

    stubFetch(async () => {
      throw new TypeError('offline');
    });
    expect(await probeAttemptDocument(src, attemptId, COPY)).toEqual({
      kind: 'error',
      message: COPY.loadFailed,
    });
  });
});

describe('stepindev-quiz-session reload errors', () => {
  afterEach(clearPlayerDom);

  it('surfaces 500 on reload and preserves attemptKey without creating a duplicate', async () => {
    const attemptKey = `stepindev.attempt:${code}`;
    sessionStorage.setItem(attemptKey, attemptId);
    sessionStorage.setItem(`stepindev.fullName:${code}`, 'Иванов Иван');
    let postCalls = 0;

    stubFetch(async (input, init) => {
      const url = String(input);
      if (url.endsWith('/taking')) {
        return jsonResponse({ collectStudentInfo: true });
      }
      if (init?.method === 'POST') {
        postCalls++;
        return jsonResponse({ attemptId: '22222222-2222-2222-2222-222222222222' }, 201);
      }
      if (url.includes(`attemptId=${attemptId}`)) {
        return jsonResponse({ error: 'Ошибка сервера.' }, 500);
      }
      throw new Error(`Unexpected fetch: ${url}`);
    });

    const session = document.createElement(SESSION_TAG) as StepindevQuizSessionElement;
    session.setAttribute('src', src);
    document.body.append(session);

    await waitFor(
      () => session.shadowRoot?.querySelector('.error')?.textContent === 'Ошибка сервера.',
    );

    expect(postCalls).toBe(0);
    expect(sessionStorage.getItem(attemptKey)).toBe(attemptId);
    expect(session.querySelector(PLAYER_TAG)).toBeNull();
  });
});
