import { afterEach, describe, expect, it } from 'vitest';
import sampleJson from '../fixtures/sample-document.json';
import { PLAYER_TAG, TEST_DOCUMENT_SCRIPT_ID } from './constants';
import { parseTestDocument } from './document';
import { definePlayerElement } from './player-element';

const sample = parseTestDocument(sampleJson);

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

  it('loads from src when hosted on HTTP', async () => {
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/tests/sample');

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
