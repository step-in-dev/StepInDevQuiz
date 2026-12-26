import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { TYPING_SESSION_TAG, TYPING_TAG } from '../constants';
import { sessionSubmittedStorageKey } from '../session-source';
import { defineTypingElement } from './typing-element';
import { defineTypingSessionElement } from './typing-session-element';

defineTypingElement();
defineTypingSessionElement();

function keyEvent(key: string, code = 'KeyA'): KeyboardEvent {
  return new KeyboardEvent('keydown', { key, code, bubbles: true, cancelable: true });
}

describe('stepindev-typing-session', () => {
  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    document.body.replaceChildren();
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('mounts practice typing directly without showing name form', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: string) => {
        if (input.endsWith('/taking')) {
          return new Response(JSON.stringify({ practice: true }), {
            status: 200,
          });
        }
        return new Response(
          JSON.stringify({ id: 't1', title: 'Практика', language: 'en', body: 'hi' }),
          { status: 200 },
        );
      }),
    );

    const host = document.createElement(TYPING_SESSION_TAG);
    host.setAttribute('src', '/api/typing/texts/ABCDE1');
    document.body.append(host);
    await vi.waitFor(() => {
      expect(host.querySelector(TYPING_TAG)).not.toBeNull();
    });
    expect(host.shadowRoot?.querySelector('form')).toBeNull();
  });

  it('completes control attempt, hides hints without mutating sessionStorage, and locks reload', async () => {
    sessionStorage.setItem('stepindev-typing-keyboard', '1');
    sessionStorage.setItem('stepindev-typing-hands', '1');
    const calls: string[] = [];
    let submitCount = 0;
    let submittedFullName: string | undefined;

    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: string, init?: RequestInit) => {
        calls.push(`${init?.method ?? 'GET'} ${input}`);
        if (input.endsWith('/taking')) {
          return new Response(JSON.stringify({ practice: false }), {
            status: 200,
          });
        }
        if (input.endsWith('/attempts')) {
          return new Response(
            JSON.stringify({ attemptId: 'att-1', openedAt: '2026-12-26T09:00:00Z' }),
            {
              status: 200,
            },
          );
        }
        if (input.includes('?attemptId=att-1')) {
          return new Response(
            JSON.stringify({
              id: 't2',
              title: 'Контроль',
              language: 'en',
              body: 'ok',
              allowHints: false,
            }),
            { status: 200 },
          );
        }
        if (input.endsWith('/progress')) {
          return new Response(null, { status: 204 });
        }
        if (input.endsWith('/submit')) {
          submitCount += 1;
          const body = JSON.parse(String(init?.body ?? '{}')) as { fullName?: string };
          submittedFullName = body.fullName;
          if (submitCount === 1) {
            return new Response(JSON.stringify({ error: 'Сеть недоступна' }), { status: 500 });
          }
          return new Response(
            JSON.stringify({
              cpm: 180,
              accuracy: 100,
              errorCount: 0,
              elapsedMs: 1000,
              weakChars: [],
            }),
            { status: 200 },
          );
        }
        return new Response(null, { status: 404 });
      }),
    );

    const host = document.createElement(TYPING_SESSION_TAG);
    host.setAttribute('src', '/api/typing/texts/CTRL12');
    document.body.append(host);

    await vi.waitFor(() => {
      expect(host.shadowRoot?.querySelector('form')).not.toBeNull();
    });
    const input = host.shadowRoot!.querySelector('input[name="fullName"]') as HTMLInputElement;
    input.value = 'Иванов Иван';
    host.shadowRoot!.querySelector('form')!.dispatchEvent(new Event('submit', { bubbles: true }));

    let typing: HTMLElement | null = null;
    await vi.waitFor(() => {
      typing = host.querySelector(TYPING_TAG);
      expect(typing?.shadowRoot?.querySelector('.typing-input')).toBeTruthy();
    });

    const toggles = typing!.shadowRoot!.querySelector('.hud-toggles') as HTMLElement;
    expect(toggles.hidden).toBe(true);
    expect((typing!.shadowRoot!.querySelector('.keyboard-wrap') as HTMLElement).hidden).toBe(true);
    expect((typing!.shadowRoot!.querySelector('.hand-left') as HTMLElement).hidden).toBe(true);
    expect((typing!.shadowRoot!.querySelector('.hand-right') as HTMLElement).hidden).toBe(true);
    expect(sessionStorage.getItem('stepindev-typing-keyboard')).toBe('1');
    expect(sessionStorage.getItem('stepindev-typing-hands')).toBe('1');

    const typingInput = typing!.shadowRoot!.querySelector('.typing-input') as HTMLInputElement;
    typingInput.dispatchEvent(keyEvent('o', 'KeyO'));
    typingInput.dispatchEvent(keyEvent('k', 'KeyK'));

    await vi.waitFor(() => {
      expect(typing!.shadowRoot?.textContent).toContain('Ошибка отправки');
    });
    const retryBtn = typing!.shadowRoot!.querySelector('.summary button') as HTMLButtonElement;
    expect(retryBtn.textContent).toBe('Отправить ещё раз');
    retryBtn.click();

    await vi.waitFor(() => {
      expect(typing!.shadowRoot?.textContent).toContain('Результат отправлен');
    });
    expect(typing!.shadowRoot?.textContent).toContain('180 зн/мин');
    expect(typing!.shadowRoot?.textContent).not.toContain('Повторить');
    expect(submittedFullName).toBe('Иванов Иван');
    expect(calls.some((call) => call.endsWith('/progress'))).toBe(true);

    // Reloading the same tab shows the plain lock screen.
    document.body.replaceChildren();
    const reloaded = document.createElement(TYPING_SESSION_TAG);
    reloaded.setAttribute('src', '/api/typing/texts/CTRL12');
    document.body.append(reloaded);
    await vi.waitFor(() => {
      expect(reloaded.shadowRoot?.textContent).toContain(
        'Вы уже отправили результат по этой попытке. Чтобы пройти ещё раз, откройте текст в новой вкладке.',
      );
    });
  });

  it('shows lock screen when server returns 409 for an existing attempt', async () => {
    sessionStorage.setItem('stepindev.typing.attempt:LOCK12', 'att-99');
    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: string) => {
        if (input.endsWith('/taking')) {
          return new Response(JSON.stringify({ practice: false }), {
            status: 200,
          });
        }
        return new Response(JSON.stringify({ error: 'already submitted' }), { status: 409 });
      }),
    );

    const host = document.createElement(TYPING_SESSION_TAG);
    host.setAttribute('src', '/api/typing/texts/LOCK12');
    document.body.append(host);
    await vi.waitFor(() => {
      expect(host.shadowRoot?.textContent).toContain('Вы уже отправили результат по этой попытке.');
    });
  });

  it('recovers when a saved attempt was deleted by the teacher', async () => {
    sessionStorage.setItem('stepindev.typing.attempt:REC123', 'deleted-att');
    sessionStorage.setItem('stepindev.typing.fullName:REC123', 'Сидоров Пётр');
    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: string) => {
        if (input.endsWith('/taking')) {
          return new Response(JSON.stringify({ practice: false }), {
            status: 200,
          });
        }
        if (input.includes('?attemptId=deleted-att')) {
          return new Response(JSON.stringify({ error: 'not found' }), { status: 400 });
        }
        if (input.endsWith('/attempts')) {
          return new Response(JSON.stringify({ attemptId: 'fresh-att' }), { status: 200 });
        }
        return new Response(
          JSON.stringify({
            id: 't3',
            title: 'Восстановление',
            language: 'en',
            body: 'abc',
            allowHints: true,
          }),
          { status: 200 },
        );
      }),
    );

    const host = document.createElement(TYPING_SESSION_TAG);
    host.setAttribute('src', '/api/typing/texts/REC123');
    document.body.append(host);
    await vi.waitFor(() => {
      expect(sessionStorage.getItem('stepindev.typing.attempt:REC123')).toBe('fresh-att');
      expect(host.querySelector(TYPING_TAG)).not.toBeNull();
    });
  });

  it('surfaces 5xx on reload without creating a duplicate attempt', async () => {
    sessionStorage.setItem('stepindev.typing.attempt:ERR500', 'old-att');
    sessionStorage.setItem('stepindev.typing.fullName:ERR500', 'Тестов Тест');
    let createCalls = 0;
    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: string) => {
        if (input.endsWith('/taking')) {
          return new Response(JSON.stringify({ practice: false }), { status: 200 });
        }
        if (input.endsWith('/attempts')) {
          createCalls += 1;
          return new Response(JSON.stringify({ attemptId: `att-${createCalls}` }), { status: 200 });
        }
        return new Response(JSON.stringify({ error: 'Сбой сервера' }), { status: 500 });
      }),
    );

    const host = document.createElement(TYPING_SESSION_TAG);
    host.setAttribute('src', '/api/typing/texts/ERR500');
    document.body.append(host);

    await vi.waitFor(() => {
      expect(host.shadowRoot?.textContent).toContain('Сбой сервера');
    });
    expect(createCalls).toBe(0);
    expect(sessionStorage.getItem('stepindev.typing.attempt:ERR500')).toBe('old-att');
  });

  it('does not loop creating attempts when GET fails right after recovery POST /attempts', async () => {
    sessionStorage.setItem('stepindev.typing.attempt:LOOP12', 'old-att');
    sessionStorage.setItem('stepindev.typing.fullName:LOOP12', 'Тестов Тест');
    let createCalls = 0;
    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: string) => {
        if (input.endsWith('/taking')) {
          return new Response(JSON.stringify({ practice: false }), { status: 200 });
        }
        if (input.endsWith('/attempts')) {
          createCalls += 1;
          return new Response(JSON.stringify({ attemptId: `att-${createCalls}` }), { status: 200 });
        }
        if (input.includes('attemptId=old-att')) {
          return new Response(JSON.stringify({ error: 'Попытка не найдена.' }), { status: 400 });
        }
        return new Response(JSON.stringify({ error: 'Сбой сервера' }), { status: 500 });
      }),
    );

    const host = document.createElement(TYPING_SESSION_TAG);
    host.setAttribute('src', '/api/typing/texts/LOOP12');
    document.body.append(host);

    await vi.waitFor(() => {
      expect(host.shadowRoot?.textContent).toContain('Сбой сервера');
    });
    expect(createCalls).toBe(1);
  });

  it('flushes trailing typing progress after a mid-passage pause', async () => {
    vi.useFakeTimers();
    try {
      const progressBodies: Array<{ typedChars: number; totalChars: number }> = [];
      vi.stubGlobal(
        'fetch',
        vi.fn(async (input: string, init?: RequestInit) => {
          if (input.endsWith('/progress')) {
            progressBodies.push(
              JSON.parse(String(init?.body ?? '{}')) as { typedChars: number; totalChars: number },
            );
            return new Response(null, { status: 204 });
          }
          return new Response(null, { status: 404 });
        }),
      );

      const { createTypingControlController } = await import('./typing-control');
      const controller = createTypingControlController({
        baseSrc: '/api/typing/texts/PRG123',
        attemptId: 'att-1',
        fullName: 'Иванов Иван',
        submittedStorageKey: 'submitted',
      });

      controller.notifyProgress(1, 20);
      expect(progressBodies).toEqual([{ attemptId: 'att-1', typedChars: 1, totalChars: 20 }]);

      controller.notifyProgress(10, 20);
      expect(progressBodies).toHaveLength(1);

      vi.advanceTimersByTime(2500);
      expect(progressBodies).toEqual([
        { attemptId: 'att-1', typedChars: 1, totalChars: 20 },
        { attemptId: 'att-1', typedChars: 10, totalChars: 20 },
      ]);
      controller.dispose();
    } finally {
      vi.useRealTimers();
    }
  });

  it('clears stale control sessionStorage keys when text is switched to practice', async () => {
    const submittedKey = sessionSubmittedStorageKey('typing:SWI123');
    sessionStorage.setItem('stepindev.typing.attempt:SWI123', 'old-att');
    sessionStorage.setItem('stepindev.typing.fullName:SWI123', 'Иванов Иван');
    sessionStorage.setItem(submittedKey, '1');
    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: string) => {
        if (input.endsWith('/taking')) {
          return new Response(JSON.stringify({ practice: true }), { status: 200 });
        }
        return new Response(
          JSON.stringify({ id: 't-sw', title: 'Практика', language: 'en', body: 'hi' }),
          { status: 200 },
        );
      }),
    );

    const host = document.createElement(TYPING_SESSION_TAG);
    host.setAttribute('src', '/api/typing/texts/SWI123');
    document.body.append(host);
    await vi.waitFor(() => {
      expect(host.querySelector(TYPING_TAG)).not.toBeNull();
    });
    expect(sessionStorage.getItem('stepindev.typing.attempt:SWI123')).toBeNull();
    expect(sessionStorage.getItem('stepindev.typing.fullName:SWI123')).toBeNull();
    expect(sessionStorage.getItem(submittedKey)).toBeNull();
  });

  it('handles 409 on submit and preserves fullName when sessionStorage fails', async () => {
    const origSetItem = Storage.prototype.setItem;
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new DOMException('Quota exceeded', 'QuotaExceededError');
    });
    let submittedFullName: string | undefined;
    try {
      vi.stubGlobal(
        'fetch',
        vi.fn(async (input: string, init?: RequestInit) => {
          if (input.endsWith('/taking')) {
            return new Response(JSON.stringify({ practice: false }), { status: 200 });
          }
          if (input.endsWith('/attempts')) {
            return new Response(JSON.stringify({ attemptId: 'att-409' }), { status: 200 });
          }
          if (input.includes('?attemptId=att-409')) {
            return new Response(
              JSON.stringify({
                id: 't-409',
                title: 'Контроль',
                language: 'en',
                body: 'ok',
                allowHints: true,
              }),
              { status: 200 },
            );
          }
          if (input.endsWith('/progress')) {
            return new Response(null, { status: 204 });
          }
          if (input.endsWith('/submit')) {
            submittedFullName = (JSON.parse(String(init?.body ?? '{}')) as { fullName?: string })
              .fullName;
            return new Response(JSON.stringify({ error: 'already submitted' }), { status: 409 });
          }
          return new Response(null, { status: 404 });
        }),
      );

      const host = document.createElement(TYPING_SESSION_TAG);
      host.setAttribute('src', '/api/typing/texts/CNF409');
      document.body.append(host);

      await vi.waitFor(() => {
        expect(host.shadowRoot?.querySelector('form')).not.toBeNull();
      });
      const input = host.shadowRoot!.querySelector('input[name="fullName"]') as HTMLInputElement;
      input.value = 'Смирнова Ольга';
      host.shadowRoot!.querySelector('form')!.dispatchEvent(new Event('submit', { bubbles: true }));

      let typing: HTMLElement | null = null;
      await vi.waitFor(() => {
        typing = host.querySelector(TYPING_TAG);
        expect(typing?.shadowRoot?.querySelector('.typing-input')).toBeTruthy();
      });
      expect((typing!.shadowRoot!.querySelector('.hud-toggles') as HTMLElement).hidden).toBe(false);
      expect(typing!.shadowRoot!.querySelector('.control-badge')?.textContent).toBe(
        'Контроль · Смирнова Ольга',
      );

      const typingInput = typing!.shadowRoot!.querySelector('.typing-input') as HTMLInputElement;
      typingInput.dispatchEvent(keyEvent('o', 'KeyO'));
      typingInput.dispatchEvent(keyEvent('k', 'KeyK'));

      await vi.waitFor(() => {
        expect(typing!.shadowRoot?.textContent).toContain('Результат уже отправлен');
      });
      expect(submittedFullName).toBe('Смирнова Ольга');
    } finally {
      Storage.prototype.setItem = origSetItem;
    }
  });

  it('keeps pending payload so retry works after a malformed 200 submit body', async () => {
    let submitCount = 0;
    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: string) => {
        if (input.endsWith('/submit')) {
          submitCount += 1;
          if (submitCount === 1) {
            return new Response('<html>bad proxy</html>', { status: 200 });
          }
          return new Response(
            JSON.stringify({
              cpm: 120,
              accuracy: 100,
              errorCount: 0,
              elapsedMs: 1000,
              weakChars: [],
            }),
            { status: 200 },
          );
        }
        return new Response(null, { status: 404 });
      }),
    );

    const { createTypingControlController } = await import('./typing-control');
    const controller = createTypingControlController({
      baseSrc: '/api/typing/texts/BAD200',
      attemptId: 'att-bad-200',
      fullName: 'Иванов Иван',
      submittedStorageKey: 'submitted-bad-200',
    });

    const first = await controller.submit(
      { elapsedMs: 1000, cpm: 120, accuracy: 100, progress: 100, weakChars: [] },
      2,
      2,
      0,
    );
    expect(first.kind).toBe('error');

    const retried = await controller.retrySubmit();
    expect(retried).toEqual({
      kind: 'submitted',
      result: { cpm: 120, accuracy: 100, errorCount: 0, elapsedMs: 1000, weakChars: [] },
    });
    expect(submitCount).toBe(2);
    expect(await controller.retrySubmit()).toBeNull();
    expect(
      await controller.submit(
        { elapsedMs: 1000, cpm: 120, accuracy: 100, progress: 100, weakChars: [] },
        2,
        2,
        0,
      ),
    ).toEqual({ kind: 'already-submitted' });
    controller.dispose();
  });

  it('rejects null and partial 200 submit JSON without locking or fabricating metrics', async () => {
    const responses = ['null', '{}', '[]', '{"cpm":100}'];
    let call = 0;
    vi.stubGlobal(
      'fetch',
      vi.fn(async () => {
        const body = responses[call++] ?? JSON.stringify({ cpm: 90, accuracy: 95 });
        return new Response(body, { status: 200 });
      }),
    );

    const { createTypingControlController } = await import('./typing-control');
    const controller = createTypingControlController({
      baseSrc: '/api/typing/texts/BADJSN',
      attemptId: 'att-bad-json',
      fullName: 'Петров Пётр',
      submittedStorageKey: 'submitted-bad-json',
    });

    const first = await controller.submit(
      { elapsedMs: 1000, cpm: 90, accuracy: 95, progress: 100, weakChars: [] },
      10,
      9,
      1,
    );
    expect(first.kind).toBe('error');
    expect(sessionStorage.getItem('submitted-bad-json')).toBeNull();

    expect((await controller.retrySubmit())?.kind).toBe('error');
    expect((await controller.retrySubmit())?.kind).toBe('error');
    expect((await controller.retrySubmit())?.kind).toBe('error');
    expect(sessionStorage.getItem('submitted-bad-json')).toBeNull();

    const ok = await controller.retrySubmit();
    expect(ok).toEqual({
      kind: 'submitted',
      result: { cpm: 90, accuracy: 95, errorCount: 1, elapsedMs: 1000, weakChars: [] },
    });
    expect(sessionStorage.getItem('submitted-bad-json')).toBe('1');
    controller.dispose();
  });

  it('cancels in-flight practice boot when stepindev-typing disconnects', async () => {
    let resolveFetch!: (value: Response) => void;
    vi.stubGlobal(
      'fetch',
      vi.fn(
        () =>
          new Promise<Response>((resolve) => {
            resolveFetch = resolve;
          }),
      ),
    );

    const el = document.createElement(TYPING_TAG);
    el.setAttribute('src', '/api/typing/texts/DISC12');
    document.body.append(el);
    el.remove();

    resolveFetch(
      new Response(JSON.stringify({ id: 't-disc', title: 'Тест', language: 'en', body: 'hi' }), {
        status: 200,
      }),
    );
    await Promise.resolve();
    await Promise.resolve();
    expect(el.shadowRoot?.querySelector('.typing-input')).toBeNull();
  });
});
