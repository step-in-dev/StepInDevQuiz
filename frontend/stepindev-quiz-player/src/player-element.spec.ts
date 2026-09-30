import { afterEach, describe, expect, it } from 'vitest';
import mixedJson from '../fixtures/mixed-document.json';
import sampleJson from '../fixtures/sample-document.json';
import { PLAYER_TAG, TEST_DOCUMENT_SCRIPT_ID } from './constants';
import { parseTestDocument } from './document';
import { definePlayerElement, StepindevPlayerElement } from './player-element';

const sample = parseTestDocument(sampleJson);
const mixed = parseTestDocument(mixedJson);
const firstSampleQuestion = sample.questions[0]!;
const secondSampleQuestion = sample.questions[1]!;
const firstSampleChoice = firstSampleQuestion.choices[1]!;
const openTextQuestion = mixed.questions[2]!;

definePlayerElement();

describe('stepindev-player', () => {
  afterEach(() => {
    document.body.innerHTML = '';
    localStorage.clear();
  });

  it('renders an embedded document', async () => {
    const payload = document.createElement('script');
    payload.type = 'application/json';
    payload.id = TEST_DOCUMENT_SCRIPT_ID;
    payload.textContent = JSON.stringify(sample);

    const player = document.createElement(PLAYER_TAG);
    document.body.append(payload, player);

    await waitFor(() => player.shadowRoot?.querySelector('h1')?.textContent === sample.title);

    expect(player.shadowRoot?.querySelectorAll('fieldset')).toHaveLength(sample.questions.length);
    expect(player.shadowRoot?.querySelector('button')?.textContent).toBe('Submit');
  });

  it('renders radios, checkboxes, and a text field', async () => {
    const payload = document.createElement('script');
    payload.type = 'application/json';
    payload.id = TEST_DOCUMENT_SCRIPT_ID;
    payload.textContent = JSON.stringify(mixed);

    const player = document.createElement(PLAYER_TAG);
    document.body.append(payload, player);

    await waitFor(() => player.shadowRoot?.querySelector('h1')?.textContent === mixed.title);

    const root = player.shadowRoot!;
    expect(root.querySelectorAll('input[type="radio"]')).toHaveLength(2);
    expect(root.querySelectorAll('input[type="checkbox"]')).toHaveLength(3);
    expect(root.querySelectorAll('input[type="text"]')).toHaveLength(1);
  });

  it('does not restore a leftover choice id into an open-text question', async () => {
    localStorage.setItem(
      `stepindev.player.answers:${mixed.id}:${mixed.version}`,
      JSON.stringify({ [openTextQuestion.id]: 'df078ab3-0219-4f0f-af6a-d981e2e9912d' }),
    );

    const payload = document.createElement('script');
    payload.type = 'application/json';
    payload.id = TEST_DOCUMENT_SCRIPT_ID;
    payload.textContent = JSON.stringify(mixed);

    const player = document.createElement(PLAYER_TAG);
    document.body.append(payload, player);

    await waitFor(() => player.shadowRoot?.querySelector('input[type="text"]') instanceof HTMLInputElement);

    expect((player.shadowRoot?.querySelector('input[type="text"]') as HTMLInputElement).value).toBe('');
  });

  it('restores a typed open-text answer', async () => {
    localStorage.setItem(
      `stepindev.player.answers:${mixed.id}:${mixed.version}`,
      JSON.stringify({ [openTextQuestion.id]: { type: 'open-text', value: 'Paris' } }),
    );

    const payload = document.createElement('script');
    payload.type = 'application/json';
    payload.id = TEST_DOCUMENT_SCRIPT_ID;
    payload.textContent = JSON.stringify(mixed);

    const player = document.createElement(PLAYER_TAG);
    document.body.append(payload, player);

    await waitFor(() => player.shadowRoot?.querySelector('input[type="text"]') instanceof HTMLInputElement);

    expect((player.shadowRoot?.querySelector('input[type="text"]') as HTMLInputElement).value).toBe('Paris');
  });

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
      customElements.define(
        tag,
        class extends StepindevPlayerElement {},
      );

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

  it('keeps submit local when the document is embedded', async () => {
    const payload = document.createElement('script');
    payload.type = 'application/json';
    payload.id = TEST_DOCUMENT_SCRIPT_ID;
    payload.textContent = JSON.stringify(sample);

    const player = document.createElement(PLAYER_TAG);
    document.body.append(payload, player);
    await waitFor(() => player.shadowRoot?.querySelector('form') instanceof HTMLFormElement);

    player.shadowRoot?.querySelector('form')?.requestSubmit();

    await waitFor(() =>
      (player.shadowRoot?.querySelector('.status')?.textContent ?? '').includes(
        'This runtime does not send results',
      ),
    );
  });

  it('posts answers and shows the score', async () => {
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (init?.method === 'POST') {
        expect(url).toBe('/api/quizzes/sample/submit');
        const body = JSON.parse(String(init.body)) as {
          answers: Array<{ questionId: string; choiceIds?: string[] }>;
        };
        expect(body.answers[0]?.choiceIds).toEqual([firstSampleChoice.id]);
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

      player.shadowRoot?.querySelector('form')?.requestSubmit();

      await waitFor(() => player.shadowRoot?.querySelector('.status')?.textContent === 'You scored 1 of 2.');
      expect(
        player.shadowRoot?.querySelector(`[data-question-id="${firstSampleQuestion.id}"]`)?.classList.contains(
          'correct',
        ),
      ).toBe(true);
      expect(
        player.shadowRoot?.querySelector(`[data-question-id="${secondSampleQuestion.id}"]`)?.classList.contains(
          'incorrect',
        ),
      ).toBe(true);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });
});

describe('parseTestDocument', () => {
  it('accepts multiple-choice and open-text questions', () => {
    expect(mixed.questions.map((question) => question.type)).toEqual([
      'single-choice',
      'multiple-choice',
      'open-text',
    ]);
    expect(openTextQuestion.choices).toEqual([]);
  });

  it('rejects choices on open-text questions', () => {
    expect(() =>
      parseTestDocument({
        ...mixed,
        questions: [
          {
            id: 'q',
            prompt: 'Name?',
            type: 'open-text',
            choices: [
              { id: 'a', text: 'A' },
              { id: 'b', text: 'B' },
            ],
          },
        ],
      }),
    ).toThrow(/must not include choices/);
  });
});

async function waitFor(predicate: () => boolean, timeoutMs = 1000): Promise<void> {
  const start = Date.now();
  while (Date.now() - start < timeoutMs) {
    if (predicate()) {
      return;
    }
    await new Promise((resolve) => setTimeout(resolve, 10));
  }

  throw new Error('Timed out waiting for player to render.');
}
