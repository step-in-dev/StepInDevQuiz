import { afterEach, describe, expect, it } from 'vitest';
import { PLAYER_TAG } from '../constants';
import { clearPlayerDom, mixed, sample, seedOrder, waitFor } from '../test/player-harness';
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
        () => player.shadowRoot?.querySelector('.status')?.textContent === 'Ответы уже отправлены.',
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
      expect(
        (player.shadowRoot?.querySelector('button.submit') as HTMLButtonElement | null)?.disabled,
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
});
