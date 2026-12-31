import { afterEach, describe, expect, it, vi } from 'vitest';
import { PLAYER_TAG } from '../constants';
import {
  clearPlayerDom,
  confirmAndSubmit,
  firstSampleChoice,
  mountEmbedded,
  sample,
  seedOrder,
  waitFor,
} from '../test/player-harness';
import { orderStorageKey } from './order';
import { definePlayerElement } from './player-element';
import { createProgressSync, PROGRESS_DEBOUNCE_MS } from './progress-sync';

definePlayerElement();

afterEach(() => {
  clearPlayerDom();
  vi.useRealTimers();
});

describe('createProgressSync', () => {
  it('debounces and coalesces to one in-flight request, then sends the latest pending', async () => {
    vi.useFakeTimers();
    const bodies: unknown[] = [];
    let latest = 1;
    let releaseFirst: (() => void) | undefined;
    const firstGate = new Promise<void>((resolve) => {
      releaseFirst = resolve;
    });
    let calls = 0;
    const fetchImpl: typeof fetch = async (_input, init) => {
      calls += 1;
      bodies.push(JSON.parse(String(init?.body)));
      if (calls === 1) {
        await firstGate;
      }

      return new Response(null, { status: 204 });
    };

    const sync = createProgressSync({
      url: '/api/quizzes/sample/progress',
      getBody: () => ({ n: latest }),
      fetchImpl,
    });

    sync.schedule();
    sync.schedule();
    await vi.advanceTimersByTimeAsync(PROGRESS_DEBOUNCE_MS - 1);
    expect(calls).toBe(0);

    await vi.advanceTimersByTimeAsync(1);
    expect(calls).toBe(1);
    expect(bodies[0]).toEqual({ n: 1 });

    latest = 2;
    sync.schedule();
    latest = 3;
    sync.schedule();
    await vi.advanceTimersByTimeAsync(PROGRESS_DEBOUNCE_MS);
    expect(calls).toBe(1);

    releaseFirst?.();
    await vi.waitFor(() => {
      expect(calls).toBe(2);
    });
    expect(bodies[1]).toEqual({ n: 3 });
  });

  it('stops further posts after 409', async () => {
    vi.useFakeTimers();
    let calls = 0;
    const fetchImpl: typeof fetch = async () => {
      calls += 1;
      return new Response(null, { status: 409 });
    };

    const sync = createProgressSync({
      url: '/progress',
      getBody: () => ({}),
      fetchImpl,
    });

    sync.schedule();
    await vi.advanceTimersByTimeAsync(PROGRESS_DEBOUNCE_MS);
    await vi.waitFor(() => {
      expect(calls).toBe(1);
    });

    sync.schedule();
    await vi.advanceTimersByTimeAsync(PROGRESS_DEBOUNCE_MS);
    await Promise.resolve();
    expect(calls).toBe(1);
  });

  it('aborts an in-flight request on stop', async () => {
    vi.useFakeTimers();
    let aborted = false;
    let release: (() => void) | undefined;
    const gate = new Promise<void>((resolve) => {
      release = resolve;
    });
    const fetchImpl: typeof fetch = async (_input, init) => {
      init?.signal?.addEventListener('abort', () => {
        aborted = true;
      });
      await gate;
      if (init?.signal?.aborted) {
        throw new DOMException('Aborted', 'AbortError');
      }

      return new Response(null, { status: 204 });
    };

    const sync = createProgressSync({
      url: '/progress',
      getBody: () => ({}),
      fetchImpl,
    });

    sync.schedule();
    await vi.advanceTimersByTimeAsync(PROGRESS_DEBOUNCE_MS);
    await Promise.resolve();
    sync.stop();
    expect(aborted).toBe(true);
    release?.();
    await Promise.resolve();
  });

  it('ignores network errors without stopping later posts', async () => {
    vi.useFakeTimers();
    let calls = 0;
    const fetchImpl: typeof fetch = async () => {
      calls += 1;
      if (calls === 1) {
        throw new Error('offline');
      }

      return new Response(null, { status: 204 });
    };

    const sync = createProgressSync({
      url: '/progress',
      getBody: () => ({}),
      fetchImpl,
    });

    sync.schedule();
    await vi.advanceTimersByTimeAsync(PROGRESS_DEBOUNCE_MS);
    await vi.waitFor(() => {
      expect(calls).toBe(1);
    });

    sync.schedule();
    await vi.advanceTimersByTimeAsync(PROGRESS_DEBOUNCE_MS);
    await vi.waitFor(() => {
      expect(calls).toBe(2);
    });
  });
});

describe('stepindev-player progress', () => {
  const attemptId = '11111111-1111-1111-1111-111111111111';

  it('posts /progress, not /submit, after an answer change', async () => {
    seedOrder(sample);
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');
    player.setAttribute('attempt-id', attemptId);
    player.setAttribute('full-name', 'Иванов Иван');

    const posts: Array<{ url: string; body: Record<string, unknown> }> = [];
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (init?.method === 'POST') {
        posts.push({ url, body: JSON.parse(String(init.body)) as Record<string, unknown> });
        if (url.endsWith('/progress')) {
          return new Response(null, { status: 204 });
        }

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

      vi.useFakeTimers();
      const firstChoice = player.shadowRoot?.querySelector(
        `input[value="${firstSampleChoice.id}"]`,
      ) as HTMLInputElement;
      firstChoice.checked = true;
      firstChoice.dispatchEvent(new Event('change', { bubbles: true }));

      await vi.advanceTimersByTimeAsync(PROGRESS_DEBOUNCE_MS);
      vi.useRealTimers();
      await waitFor(() => posts.some((post) => post.url.endsWith('/progress')));
      expect(posts.map((post) => post.url)).toEqual(['/api/quizzes/sample/progress']);
      expect(posts[0]?.body.attemptId).toBe(attemptId);
      expect(posts[0]?.body.fullName).toBe('Иванов Иван');
      expect(typeof posts[0]?.body.focusLossCount).toBe('number');
      expect(posts[0]?.body.focusLossCount).toBeGreaterThanOrEqual(0);
      expect(posts[0]?.body.currentQuestion).toBe(1);
      expect(posts[0]?.body).not.toHaveProperty('correct');

      await confirmAndSubmit(player);
      await waitFor(
        () => player.shadowRoot?.querySelector('.status')?.textContent === 'Результат: 0 из 2.',
      );
      expect(posts.map((post) => post.url)).toEqual([
        '/api/quizzes/sample/progress',
        '/api/quizzes/sample/submit',
      ]);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('skips progress posts for practice, embedded, and untracked mounts', async () => {
    const originalFetch = globalThis.fetch;
    const posts: string[] = [];
    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (init?.method === 'POST') {
        posts.push(url);
        return new Response(null, { status: 204 });
      }

      const body = url.includes('/practice') ? { ...sample, practice: true } : sample;
      return new Response(JSON.stringify(body), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      seedOrder(sample);
      const practice = document.createElement(PLAYER_TAG);
      practice.setAttribute('src', '/api/quizzes/practice');
      practice.setAttribute('attempt-id', attemptId);
      document.body.append(practice);
      await waitFor(() => practice.shadowRoot?.querySelector('form') instanceof HTMLFormElement);

      const untracked = document.createElement(PLAYER_TAG);
      untracked.setAttribute('src', '/api/quizzes/sample');
      document.body.append(untracked);
      await waitFor(() => untracked.shadowRoot?.querySelector('form') instanceof HTMLFormElement);

      seedOrder(sample);
      const embedded = mountEmbedded(sample);
      await waitFor(() => embedded.shadowRoot?.querySelector('form') instanceof HTMLFormElement);

      vi.useFakeTimers();
      checkFirstChoice(practice);
      checkFirstChoice(untracked);
      checkFirstChoice(embedded);

      await vi.advanceTimersByTimeAsync(PROGRESS_DEBOUNCE_MS + 50);
      expect(posts).toEqual([]);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('does not post /progress after Закончить тест', async () => {
    seedOrder(sample);
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');
    player.setAttribute('attempt-id', attemptId);

    const posts: string[] = [];
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (init?.method === 'POST') {
        posts.push(url);
        if (url.endsWith('/progress')) {
          return new Response(null, { status: 204 });
        }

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

      vi.useFakeTimers();
      checkFirstChoice(player);
      vi.useRealTimers();
      await confirmAndSubmit(player);
      await waitFor(
        () => player.shadowRoot?.querySelector('.status')?.textContent === 'Результат: 0 из 2.',
      );
      vi.useFakeTimers();
      await vi.advanceTimersByTimeAsync(PROGRESS_DEBOUNCE_MS + 50);
      expect(posts.filter((url) => url.endsWith('/progress'))).toEqual([]);
      expect(posts).toEqual(['/api/quizzes/sample/submit']);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('stops further progress posts after HTTP 409', async () => {
    seedOrder(sample);
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');
    player.setAttribute('attempt-id', attemptId);

    let posts = 0;
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      if (init?.method === 'POST') {
        posts += 1;
        return new Response(null, { status: 409 });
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

      vi.useFakeTimers();
      checkFirstChoice(player);
      await vi.advanceTimersByTimeAsync(PROGRESS_DEBOUNCE_MS);
      await vi.waitFor(() => {
        expect(posts).toBe(1);
      });

      const other = player.shadowRoot?.querySelector(
        `input[value="${sample.questions[0]!.choices[0]!.id}"]`,
      ) as HTMLInputElement;
      other.checked = true;
      other.dispatchEvent(new Event('change', { bubbles: true }));
      await vi.advanceTimersByTimeAsync(PROGRESS_DEBOUNCE_MS + 50);
      expect(posts).toBe(1);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });
});

function checkFirstChoice(player: HTMLElement): void {
  const firstChoice = player.shadowRoot?.querySelector(
    `input[value="${firstSampleChoice.id}"]`,
  ) as HTMLInputElement;
  firstChoice.checked = true;
  firstChoice.dispatchEvent(new Event('change', { bubbles: true }));
}

describe('stepindev-player question progress', () => {
  const attemptId = '11111111-1111-1111-1111-111111111111';

  it('does not post /progress on initial mount', async () => {
    seedOrder(sample);
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');
    player.setAttribute('attempt-id', attemptId);

    const posts: string[] = [];
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (init?.method === 'POST') {
        posts.push(url);
        return new Response(null, { status: 204 });
      }

      return new Response(JSON.stringify(sample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(() => player.shadowRoot?.querySelector('form') instanceof HTMLFormElement);
      vi.useFakeTimers();
      await vi.advanceTimersByTimeAsync(PROGRESS_DEBOUNCE_MS + 50);
      expect(posts).toEqual([]);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('posts currentQuestion when advancing with Далее, including skipped answers', async () => {
    seedOrder(sample);
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');
    player.setAttribute('attempt-id', attemptId);

    const posts: Array<{ url: string; body: Record<string, unknown> }> = [];
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (init?.method === 'POST') {
        posts.push({ url, body: JSON.parse(String(init.body)) as Record<string, unknown> });
        return new Response(null, { status: 204 });
      }

      return new Response(JSON.stringify(sample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(() => player.shadowRoot?.querySelector('form') instanceof HTMLFormElement);

      vi.useFakeTimers();
      const next = player.shadowRoot?.querySelector('button.next') as HTMLButtonElement;
      next.click();
      await vi.advanceTimersByTimeAsync(PROGRESS_DEBOUNCE_MS);
      vi.useRealTimers();
      await waitFor(() => posts.some((post) => post.url.endsWith('/progress')));
      expect(posts).toHaveLength(1);
      expect(posts[0]?.body.currentQuestion).toBe(2);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('includes currentQuestion on submit even when pending progress is cancelled', async () => {
    seedOrder(sample);
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');
    player.setAttribute('attempt-id', attemptId);

    const posts: Array<{ url: string; body: Record<string, unknown> }> = [];
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (init?.method === 'POST') {
        posts.push({ url, body: JSON.parse(String(init.body)) as Record<string, unknown> });
        if (url.endsWith('/progress')) {
          return new Response(null, { status: 204 });
        }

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

      const next = player.shadowRoot?.querySelector('button.next') as HTMLButtonElement;
      next.click();
      // Confirm dialog opens before the progress debounce fires; stop() cancels that pending post.
      await confirmAndSubmit(player);
      await waitFor(() => posts.some((post) => post.url.endsWith('/submit')));

      const submitPost = posts.find((post) => post.url.endsWith('/submit'));
      expect(submitPost?.body.currentQuestion).toBe(2);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('uses presented order for currentQuestion when shuffled', async () => {
    const firstPresented = sample.questions[1]!;
    const reversed = {
      questionIds: [firstPresented.id, sample.questions[0]!.id],
      choiceIdsByQuestion: Object.fromEntries(
        sample.questions.map((question) => [
          question.id,
          question.choices.map((choice) => choice.id),
        ]),
      ),
      questionShuffle: 'all' as const,
    };
    sessionStorage.setItem(orderStorageKey(sample), JSON.stringify(reversed));

    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');
    player.setAttribute('attempt-id', attemptId);

    const posts: Array<{ url: string; body: Record<string, unknown> }> = [];
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (init?.method === 'POST') {
        posts.push({ url, body: JSON.parse(String(init.body)) as Record<string, unknown> });
        return new Response(null, { status: 204 });
      }

      return new Response(JSON.stringify({ ...sample, questionShuffle: 'all' }), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(() => player.shadowRoot?.querySelector('form') instanceof HTMLFormElement);

      vi.useFakeTimers();
      const presentedChoice = player.shadowRoot?.querySelector(
        `input[value="${firstPresented.choices[0]!.id}"]`,
      ) as HTMLInputElement;
      presentedChoice.checked = true;
      presentedChoice.dispatchEvent(new Event('change', { bubbles: true }));
      await vi.advanceTimersByTimeAsync(PROGRESS_DEBOUNCE_MS);
      await vi.waitFor(() => {
        expect(posts.some((post) => post.url.endsWith('/progress'))).toBe(true);
      });
      expect(posts[0]?.body.currentQuestion).toBe(1);

      const next = player.shadowRoot?.querySelector('button.next') as HTMLButtonElement;
      next.click();
      await vi.advanceTimersByTimeAsync(PROGRESS_DEBOUNCE_MS);
      await vi.waitFor(() => {
        expect(posts.some((post) => post.body.currentQuestion === 2)).toBe(true);
      });
      expect(posts.at(-1)?.body.currentQuestion).toBe(2);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });
});
