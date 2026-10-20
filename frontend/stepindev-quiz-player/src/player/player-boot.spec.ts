import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  PLAYER_HEIGHT_MESSAGE_TYPE,
  PLAYER_TAG,
  TEST_DOCUMENT_PLACEHOLDER,
  TEST_DOCUMENT_SCRIPT_ID,
} from '../constants';
import {
  clearPlayerDom,
  mixed,
  mountEmbedded,
  sample,
  seedOrder,
  waitFor,
} from '../test/player-harness';
import { submittedStorageKey } from './order';
import { definePlayerElement, StepindevPlayerElement } from './player-element';

definePlayerElement();

describe('stepindev-player boot', () => {
  afterEach(clearPlayerDom);

  it('loads from src when hosted on HTTP', async () => {
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async () =>
      new Response(JSON.stringify(sample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });

    try {
      document.body.append(player);
      await waitFor(() => player.shadowRoot?.querySelector('h1')?.textContent === sample.title);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('hides progress, questions, and actions when already submitted on boot', async () => {
    seedOrder(sample);
    sessionStorage.setItem(submittedStorageKey(sample), '1');
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async () =>
      new Response(JSON.stringify(sample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });

    try {
      document.body.append(player);
      await waitFor(
        () =>
          player.shadowRoot?.querySelector('.status')?.textContent === 'Ответы уже отправлены.',
      );
      expect((player.shadowRoot?.querySelector('.progress-header') as HTMLElement | null)?.hidden).toBe(
        true,
      );
      expect((player.shadowRoot?.querySelector('.question') as HTMLElement | null)?.hidden).toBe(
        true,
      );
      expect((player.shadowRoot?.querySelector('.actions') as HTMLElement | null)?.hidden).toBe(
        true,
      );
      expect(
        (player.shadowRoot?.querySelector('button[type="submit"]') as HTMLButtonElement | null)
          ?.disabled,
      ).toBe(true);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('loads once when the element is upgraded with src already set', async () => {
    const tag = `stepindev-player-upgrade-${crypto.randomUUID()}`;
    const src = '/api/quizzes/sample';
    let getCount = 0;

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      if (!init?.method || init.method === 'GET') {
        expect(String(input)).toBe(src);
        getCount += 1;
      }

      return new Response(JSON.stringify(sample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.innerHTML = `<${tag} src="${src}"></${tag}>`;
      customElements.define(tag, class extends StepindevPlayerElement {});

      const player = document.body.querySelector(tag);
      expect(player).toBeInstanceOf(HTMLElement);
      await waitFor(() => player?.shadowRoot?.querySelector('h1')?.textContent === sample.title);
      expect(getCount).toBe(1);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('loads once when connectedCallback runs before attributeChangedCallback', async () => {
    const src = '/api/quizzes/sample';
    let getCount = 0;

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      if (!init?.method || init.method === 'GET') {
        expect(String(input)).toBe(src);
        getCount += 1;
      }

      return new Response(JSON.stringify(sample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      const player = document.createElement(PLAYER_TAG) as StepindevPlayerElement;
      player.setAttribute('src', src);
      document.body.append(player);
      await waitFor(() => player.shadowRoot?.querySelector('h1')?.textContent === sample.title);
      expect(getCount).toBe(1);

      player.attributeChangedCallback('src', null, src);
      await new Promise((resolve) => setTimeout(resolve, 20));
      expect(getCount).toBe(1);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('reloads when src changes after connect', async () => {
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');

    const urls: string[] = [];
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input) => {
      const url = String(input);
      urls.push(url);
      const body = url.includes('mixed') ? mixed : sample;
      return new Response(JSON.stringify(body), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(() => player.shadowRoot?.querySelector('h1')?.textContent === sample.title);
      expect(urls).toEqual(['/api/quizzes/sample']);

      player.setAttribute('src', '/api/quizzes/mixed');
      await waitFor(() => player.shadowRoot?.querySelector('h1')?.textContent === mixed.title);
      expect(urls).toEqual(['/api/quizzes/sample', '/api/quizzes/mixed']);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('shows an error when the embedded document is missing', async () => {
    const player = document.createElement(PLAYER_TAG);
    document.body.append(player);

    await waitFor(
      () => player.shadowRoot?.querySelector('.status.error')?.textContent === 'Тест недоступен.',
    );
  });

  it('shows an error when the export placeholder was not replaced', async () => {
    const payload = document.createElement('script');
    payload.type = 'application/json';
    payload.id = TEST_DOCUMENT_SCRIPT_ID;
    payload.textContent = TEST_DOCUMENT_PLACEHOLDER;

    const player = document.createElement(PLAYER_TAG);
    document.body.append(payload, player);

    await waitFor(
      () => player.shadowRoot?.querySelector('.status.error')?.textContent === 'Тест недоступен.',
    );
  });

  it('shows an error when the src document cannot be loaded', async () => {
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/missing');

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async () => new Response('missing', { status: 404 });

    try {
      document.body.append(player);
      await waitFor(
        () =>
          player.shadowRoot?.querySelector('.status.error')?.textContent ===
          'Не удалось загрузить тест (404).',
      );
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('shows an error when the src document is invalid', async () => {
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/broken');

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async () =>
      new Response(JSON.stringify({}), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });

    try {
      document.body.append(player);
      await waitFor(
        () =>
          player.shadowRoot?.querySelector('.status.error')?.textContent ===
          'Нужен идентификатор документа теста.',
      );
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('does not post height when not iframed', async () => {
    const postMessage = vi.fn();
    const originalParent = window.parent;
    Object.defineProperty(window, 'parent', {
      configurable: true,
      value: window,
    });
    const parentSpy = vi.spyOn(window, 'postMessage').mockImplementation(postMessage);

    try {
      seedOrder(sample);
      mountEmbedded(sample);
      await waitFor(
        () => document.querySelector(PLAYER_TAG)?.shadowRoot?.querySelector('h1') != null,
      );
      expect(parentSpy).not.toHaveBeenCalled();
      expect(postMessage).not.toHaveBeenCalled();
    } finally {
      parentSpy.mockRestore();
      Object.defineProperty(window, 'parent', {
        configurable: true,
        value: originalParent,
      });
    }
  });

  it('posts embed height when iframed', async () => {
    const postMessage = vi.fn();
    const observed: Element[] = [];
    const originalParent = window.parent;
    const originalResizeObserver = globalThis.ResizeObserver;

    Object.defineProperty(window, 'parent', {
      configurable: true,
      value: { postMessage },
    });

    class FakeResizeObserver {
      constructor(private readonly callback: ResizeObserverCallback) {}

      observe(target: Element): void {
        observed.push(target);
        this.callback([], this);
      }

      unobserve(): void {}

      disconnect(): void {}
    }

    globalThis.ResizeObserver = FakeResizeObserver as typeof ResizeObserver;

    try {
      seedOrder(sample);
      const player = mountEmbedded(sample);
      Object.defineProperty(player, 'getBoundingClientRect', {
        configurable: true,
        value: () => ({
          x: 0,
          y: 0,
          top: 0,
          bottom: 123.4,
          left: 0,
          right: 100,
          width: 100,
          height: 123.4,
          toJSON() {
            return {};
          },
        }),
      });

      await waitFor(() => player.shadowRoot?.querySelector('h1')?.textContent === sample.title);
      await waitFor(() => postMessage.mock.calls.length > 0);

      expect(postMessage).toHaveBeenCalledWith(
        { type: PLAYER_HEIGHT_MESSAGE_TYPE, height: 124 },
        '*',
      );
      expect(observed).toContain(player);
    } finally {
      Object.defineProperty(window, 'parent', {
        configurable: true,
        value: originalParent,
      });
      globalThis.ResizeObserver = originalResizeObserver;
    }
  });
});
