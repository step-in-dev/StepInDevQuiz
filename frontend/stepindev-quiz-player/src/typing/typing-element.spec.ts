import { afterEach, describe, expect, it } from 'vitest';
import { TYPING_CATALOG_TAG, TYPING_TAG } from '../constants';
import { jsonResponse, stubFetch, waitFor } from '../test/player-harness';
import { defineTypingCatalogElement } from './typing-catalog-element';
import type { StudentTypingCatalogDocument, StudentTypingTextDocument } from './typing-document';
import { defineTypingElement } from './typing-element';

defineTypingElement();
defineTypingCatalogElement();

const sample: StudentTypingTextDocument = {
  id: 'text-1',
  title: 'Кот',
  language: 'ru',
  category: null,
  body: 'кот',
  isBuiltIn: false,
};

const catalog: StudentTypingCatalogDocument = {
  code: 'ABCDEF',
  enabledLanguages: ['ru', 'en', 'be'],
  items: [
    {
      id: 'ru-warmup-01',
      title: 'Дом и двор',
      language: 'ru',
      category: 'warmup',
      charCount: 110,
      isBuiltIn: true,
    },
    {
      id: 'be-warmup-01',
      title: 'Дом і двор',
      language: 'be',
      category: 'warmup',
      charCount: 108,
      isBuiltIn: true,
    },
  ],
};

afterEach(() => {
  document.body.innerHTML = '';
  localStorage.clear();
});

describe('stepindev-typing', () => {
  it('mounts, blocks mistakes, toggles keyboard, and shows the summary', async () => {
    stubFetch(async () => jsonResponse(sample));
    const element = document.createElement(TYPING_TAG);
    element.setAttribute('src', '/api/typing/texts/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');

    const input = element.shadowRoot?.querySelector('.typing-input');
    expect(input).toBeInstanceOf(HTMLInputElement);
    typeKey(input as HTMLInputElement, 'к', 'KeyR');
    typeKey(input as HTMLInputElement, 'и', 'KeyB');
    expect(element.shadowRoot?.querySelector('.ch.is-current')?.textContent).toBe('о');
    expect(element.shadowRoot?.querySelector('.hud')?.textContent).toContain('Ошибки: 1');

    typeKey(input as HTMLInputElement, 'F2', 'F2');
    expect(element.shadowRoot?.querySelector('.keyboard')).toBeInstanceOf(HTMLElement);

    typeKey(input as HTMLInputElement, 'о', 'KeyJ');
    typeKey(input as HTMLInputElement, 'т', 'KeyN');
    await waitFor(
      () => element.shadowRoot?.querySelector('.summary h2')?.textContent === 'Текст завершён',
    );
    expect(element.shadowRoot?.querySelector('.summary')?.textContent).toContain('зн/мин');
  });

  it('shows the layout banner after two wrong-layout keys', async () => {
    stubFetch(async () => jsonResponse(sample));
    const element = document.createElement(TYPING_TAG);
    element.setAttribute('src', '/api/typing/texts/ABCDEF');
    document.body.append(element);
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Кот');
    const input = element.shadowRoot?.querySelector('.typing-input') as HTMLInputElement;
    typeKey(input, 'r', 'KeyR');
    typeKey(input, 'r', 'KeyR');
    const banner = element.shadowRoot?.querySelector('.layout-banner') as HTMLElement;
    expect(banner.hidden).toBe(false);
    expect(banner.textContent).toContain('раскладка EN');
    typeKey(input, 'к', 'KeyR');
    expect(banner.hidden).toBe(true);
  });
});

describe('stepindev-typing-catalog', () => {
  it('filters by language and launches a text', async () => {
    stubFetch(async (input) => {
      const url = String(input);
      if (url.endsWith('/texts/be-warmup-01')) {
        return jsonResponse({
          id: 'be-warmup-01',
          title: 'Дом і двор',
          language: 'be',
          category: 'warmup',
          body: 'мама мыла раму ля акна',
          isBuiltIn: true,
        } satisfies StudentTypingTextDocument);
      }
      return jsonResponse(catalog);
    });

    const element = document.createElement(TYPING_CATALOG_TAG);
    element.setAttribute('src', '/api/typing/catalog/ABCDEF');
    document.body.append(element);
    await waitFor(
      () => element.shadowRoot?.querySelector('h1')?.textContent === 'Свободный тренажёр',
    );
    expect(element.shadowRoot?.querySelectorAll('.catalog-card')).toHaveLength(2);

    const beTab = [...(element.shadowRoot?.querySelectorAll('.chip') ?? [])].find(
      (node) => node.textContent === 'BE',
    ) as HTMLButtonElement;
    beTab.click();
    expect(element.shadowRoot?.querySelectorAll('.catalog-card')).toHaveLength(1);

    const card = element.shadowRoot?.querySelector('.catalog-card');
    expect(card).toBeInstanceOf(HTMLButtonElement);
    (card as HTMLButtonElement).click();
    await waitFor(() => {
      const player = element.shadowRoot?.querySelector(TYPING_TAG);
      return player?.shadowRoot?.querySelector('h1')?.textContent === 'Дом і двор';
    });
    const player = element.shadowRoot?.querySelector(TYPING_TAG);
    const back = [...(player?.shadowRoot?.querySelectorAll('button') ?? [])].find(
      (node) => node.textContent === '← К списку текстов',
    ) as HTMLButtonElement;
    back.click();
    await waitFor(
      () => element.shadowRoot?.querySelector('h1')?.textContent === 'Свободный тренажёр',
    );
  });
});

function typeKey(input: HTMLInputElement, key: string, code: string): void {
  input.dispatchEvent(new KeyboardEvent('keydown', { key, code, bubbles: true }));
}
