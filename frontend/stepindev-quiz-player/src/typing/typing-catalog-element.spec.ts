import { afterEach, describe, expect, it } from 'vitest';
import { TYPING_CATALOG_TAG, TYPING_TAG } from '../constants';
import { jsonResponse, stubFetch, waitFor } from '../test/player-harness';
import { defineTypingCatalogElement } from './typing-catalog-element';
import type { StudentTypingCatalogDocument, StudentTypingTextDocument } from './typing-document';
import { defineTypingElement } from './typing-element';

defineTypingElement();
defineTypingCatalogElement();

const catalog: StudentTypingCatalogDocument = {
  code: 'ABCDEF',
  enabledLanguages: ['ru', 'en', 'be'],
  items: [
    {
      id: 'custom-1',
      title: 'Контрольный текст',
      language: 'ru',
      category: null,
      charCount: 180,
      isBuiltIn: false,
    },
    {
      id: 'ru-warmup-01',
      title: 'Дом и двор',
      language: 'ru',
      category: 'warmup',
      charCount: 110,
      isBuiltIn: true,
    },
    {
      id: 'ru-warmup-02',
      title: 'Утро в школе',
      language: 'ru',
      category: 'warmup',
      charCount: 102,
      isBuiltIn: true,
    },
    {
      id: 'ru-general-01',
      title: 'Тихий вечер',
      language: 'ru',
      category: 'general',
      charCount: 240,
      isBuiltIn: true,
    },
    {
      id: 'ru-info-01',
      title: 'Алгоритм',
      language: 'ru',
      category: 'informatics',
      charCount: 160,
      isBuiltIn: true,
    },
    {
      id: 'ru-hard-01',
      title: 'Скороговорка',
      language: 'ru',
      category: 'hard',
      charCount: 90,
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

const texts: Record<string, StudentTypingTextDocument> = {
  'custom-1': {
    id: 'custom-1',
    title: 'Контрольный текст',
    language: 'ru',
    category: null,
    body: 'дом',
    isBuiltIn: false,
  },
  'ru-warmup-01': {
    id: 'ru-warmup-01',
    title: 'Дом и двор',
    language: 'ru',
    category: 'warmup',
    body: 'кот',
    isBuiltIn: true,
  },
  'ru-warmup-02': {
    id: 'ru-warmup-02',
    title: 'Утро в школе',
    language: 'ru',
    category: 'warmup',
    body: 'пёс',
    isBuiltIn: true,
  },
  'be-warmup-01': {
    id: 'be-warmup-01',
    title: 'Дом і двор',
    language: 'be',
    category: 'warmup',
    body: 'мама мыла раму ля акна',
    isBuiltIn: true,
  },
};

afterEach(() => {
  document.body.innerHTML = '';
  localStorage.clear();
});

describe('stepindev-typing-catalog', () => {
  it('defaults to Russian and shows the catalog heading', async () => {
    stubCatalogFetch();
    const element = await mountCatalog();
    expect(element.shadowRoot?.querySelector('h1')?.textContent).toBe('Каталог текстов');
    expect(cardTitles(element)).toEqual([
      'Контрольный текст',
      'Дом и двор',
      'Утро в школе',
      'Тихий вечер',
      'Алгоритм',
      'Скороговорка',
    ]);
    expect(element.shadowRoot?.querySelector('.catalog-cta')?.textContent).toBe(
      'Случайный текст →',
    );
  });

  it('switches language and persists the choice', async () => {
    stubCatalogFetch();
    const element = await mountCatalog();
    const beTab = element.shadowRoot?.querySelector("button[data-lang='be']");
    expect(beTab).toBeInstanceOf(HTMLButtonElement);
    (beTab as HTMLButtonElement).click();
    expect(cardTitles(element)).toEqual(['Дом і двор']);
    expect(localStorage.getItem('stepindev-typing-language')).toBe('be');

    document.body.innerHTML = '';
    const remounted = await mountCatalog();
    expect(cardTitles(remounted)).toEqual(['Дом і двор']);
    expect(
      remounted.shadowRoot?.querySelector("button[data-lang='be']")?.getAttribute('aria-selected'),
    ).toBe('true');
  });

  it('groups items into ordered sections with progress counters', async () => {
    stubCatalogFetch();
    const element = await mountCatalog();
    const sections = [...(element.shadowRoot?.querySelectorAll('.catalog-section') ?? [])].map(
      (section) => ({
        key: (section as HTMLElement).dataset.section,
        title: section.querySelector('h2')?.textContent,
        progress: section.querySelector('.catalog-section-progress')?.textContent,
      }),
    );
    expect(sections).toEqual([
      { key: 'custom', title: 'От учителя', progress: '0 из 1' },
      { key: 'warmup', title: 'Разминка', progress: '0 из 2' },
      { key: 'general', title: 'Тексты', progress: '0 из 1' },
      { key: 'informatics', title: 'Информатика', progress: '0 из 1' },
      { key: 'hard', title: 'Сложные', progress: '0 из 1' },
    ]);
    expect(element.shadowRoot?.querySelector('.catalog-section-desc')).toBeNull();
  });

  it('records completion, updates the card, and continues with the next text', async () => {
    stubCatalogFetch();
    const element = await mountCatalog();
    const card = element.shadowRoot?.querySelector("[data-item-id='ru-warmup-01']");
    expect(card).toBeInstanceOf(HTMLButtonElement);
    (card as HTMLButtonElement).click();
    await waitFor(() => {
      const player = element.shadowRoot?.querySelector(TYPING_TAG);
      return player?.shadowRoot?.querySelector('h1')?.textContent === 'Дом и двор';
    });

    const player = element.shadowRoot?.querySelector(TYPING_TAG);
    const input = player?.shadowRoot?.querySelector('.typing-input') as HTMLInputElement;
    typeKey(input, 'к', 'KeyR');
    typeKey(input, 'о', 'KeyJ');
    typeKey(input, 'т', 'KeyN');
    await waitFor(
      () => player?.shadowRoot?.querySelector('.summary h2')?.textContent === 'Текст завершён',
    );

    const back = player?.shadowRoot?.querySelector('.typing-back');
    expect(back).toBeInstanceOf(HTMLButtonElement);
    expect(back?.textContent).toBe('← К списку');
    expect(back?.getAttribute('aria-label')).toBe('К списку текстов');
    expect(player?.shadowRoot?.querySelector('.typing-header-sep')).toBeInstanceOf(HTMLElement);
    (back as HTMLButtonElement).click();
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Каталог текстов');

    const doneCard = element.shadowRoot?.querySelector("[data-item-id='ru-warmup-01']");
    expect(doneCard?.classList.contains('is-done')).toBe(true);
    expect(doneCard?.querySelector('.catalog-done-badge')?.textContent).toBe('✓');
    expect(
      element.shadowRoot?.querySelector("[data-section='warmup'] .catalog-section-progress")
        ?.textContent,
    ).toBe('1 из 2');
    expect(element.shadowRoot?.querySelector('.catalog-cta')?.textContent).toBe('Продолжить →');
    expect(JSON.parse(localStorage.getItem('stepindev-typing-progress') ?? '{}')).toHaveProperty(
      'ru-warmup-01',
    );

    clickSelector(element, '.catalog-cta');
    await waitFor(() => {
      const nextPlayer = element.shadowRoot?.querySelector(TYPING_TAG);
      return nextPlayer?.shadowRoot?.querySelector('h1')?.textContent === 'Контрольный текст';
    });
  });

  it('launches a Belarusian text and returns to the catalog', async () => {
    stubCatalogFetch();
    const element = await mountCatalog();
    clickSelector(element, "button[data-lang='be']");
    clickSelector(element, '.catalog-card');
    await waitFor(() => {
      const player = element.shadowRoot?.querySelector(TYPING_TAG);
      return player?.shadowRoot?.querySelector('h1')?.textContent === 'Дом і двор';
    });
    const player = element.shadowRoot?.querySelector(TYPING_TAG);
    const back = player?.shadowRoot?.querySelector('.typing-back');
    expect(back).toBeInstanceOf(HTMLButtonElement);
    expect(back?.textContent).toBe('← К списку');
    expect(back?.getAttribute('aria-label')).toBe('К списку текстов');
    expect(player?.shadowRoot?.querySelector('.typing-header-sep')).toBeInstanceOf(HTMLElement);
    (back as HTMLButtonElement).click();
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Каталог текстов');
    expect(cardTitles(element)).toEqual(['Дом і двор']);
  });

  it('returns to the catalog when a card fails to load', async () => {
    stubFetch(async (input) => {
      const url = String(input);
      if (url.endsWith('/texts/ru-warmup-01')) {
        return jsonResponse({ error: 'нет' }, 500);
      }
      return jsonResponse(catalog);
    });
    const element = await mountCatalog();
    const card = element.shadowRoot?.querySelector("[data-item-id='ru-warmup-01']");
    expect(card).toBeInstanceOf(HTMLButtonElement);
    (card as HTMLButtonElement).click();
    await waitFor(() =>
      Boolean(element.shadowRoot?.querySelector('.typing-error')?.textContent?.includes('500')),
    );
    expect(element.shadowRoot?.querySelector('h1')?.textContent).toBe('Каталог текстов');
    expect(element.shadowRoot?.querySelectorAll('.catalog-card').length).toBeGreaterThan(0);
  });
});

function stubCatalogFetch(): void {
  stubFetch(async (input) => {
    const url = String(input);
    const match = /\/texts\/([^/?]+)$/.exec(url);
    if (match) {
      const text = texts[decodeURIComponent(match[1]!)];
      return text ? jsonResponse(text) : jsonResponse({ error: 'нет' }, 404);
    }
    return jsonResponse(catalog);
  });
}

async function mountCatalog(): Promise<HTMLElement> {
  const element = document.createElement(TYPING_CATALOG_TAG);
  element.setAttribute('src', '/api/typing/catalog/ABCDEF');
  document.body.append(element);
  await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Каталог текстов');
  return element;
}

function cardTitles(element: HTMLElement): Array<string | null> {
  return [...(element.shadowRoot?.querySelectorAll('.catalog-card-title') ?? [])].map(
    (node) => node.textContent,
  );
}

function clickSelector(element: HTMLElement, selector: string): void {
  const node = element.shadowRoot?.querySelector(selector);
  expect(node).toBeInstanceOf(HTMLButtonElement);
  (node as HTMLButtonElement).click();
}

function typeKey(input: HTMLInputElement, key: string, code: string): void {
  input.dispatchEvent(new KeyboardEvent('keydown', { key, code, bubbles: true }));
}
