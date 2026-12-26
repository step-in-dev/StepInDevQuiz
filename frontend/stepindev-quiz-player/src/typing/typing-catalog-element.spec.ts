import { afterEach, describe, expect, it } from 'vitest';
import { TYPING_CATALOG_TAG, TYPING_TAG } from '../constants';
import { jsonResponse, stubFetch, waitFor } from '../test/player-harness';
import { defineTypingCatalogElement } from './typing-catalog-element';
import type { StudentTypingCatalogDocument, StudentTypingTextDocument } from './typing-document';
import { defineTypingElement } from './typing-element';

defineTypingElement();
defineTypingCatalogElement();

const catalog: StudentTypingCatalogDocument = {
  enabledLanguages: ['ru', 'en', 'be'],
  sections: [
    {
      key: 'custom',
      title: 'От учителя',
      language: 'ru',
      items: [{ id: 'custom-1', title: 'Контрольный текст', charCount: 180 }],
    },
    {
      key: 'warmup',
      title: 'Разминка',
      language: 'ru',
      items: [
        { id: 'ru-warmup-01', title: 'Дом и двор', charCount: 110 },
        { id: 'ru-warmup-02', title: 'Утро в школе', charCount: 102 },
      ],
    },
    {
      key: 'general',
      title: 'Тексты',
      language: 'ru',
      items: [{ id: 'ru-general-01', title: 'Тихий вечер', charCount: 240 }],
    },
    {
      key: 'informatics',
      title: 'Информатика',
      language: 'ru',
      items: [{ id: 'ru-info-01', title: 'Алгоритм', charCount: 160 }],
    },
    {
      key: 'hard',
      title: 'Сложные',
      language: 'ru',
      items: [{ id: 'ru-hard-01', title: 'Скороговорка', charCount: 90 }],
    },
    {
      key: 'warmup',
      title: 'Разминка',
      language: 'be',
      items: [{ id: 'be-warmup-01', title: 'Дом і двор', charCount: 108 }],
    },
  ],
};

const texts: Record<string, StudentTypingTextDocument> = {
  'custom-1': {
    id: 'custom-1',
    title: 'Контрольный текст',
    language: 'ru',
    body: 'дом',
  },
  'ru-warmup-01': {
    id: 'ru-warmup-01',
    title: 'Дом и двор',
    language: 'ru',
    body: 'кот',
  },
  'ru-warmup-02': {
    id: 'ru-warmup-02',
    title: 'Утро в школе',
    language: 'ru',
    body: 'пёс',
  },
  'be-warmup-01': {
    id: 'be-warmup-01',
    title: 'Дом і двор',
    language: 'be',
    body: 'мама мыла раму ля акна',
  },
};

afterEach(() => {
  document.body.innerHTML = '';
  sessionStorage.clear();
  localStorage.clear();
});

describe('stepindev-typing-catalog', () => {
  it('defaults to Russian and shows the catalog heading', async () => {
    stubCatalogFetch();
    const element = await mountCatalog();
    expect(element.shadowRoot?.querySelector('h1')?.textContent).toBe('Каталог текстов');
    expect(rowTitles(element)).toEqual([
      'Контрольный текст',
      'Дом и двор',
      'Утро в школе',
      'Тихий вечер',
      'Алгоритм',
      'Скороговорка',
    ]);
    expect(element.shadowRoot?.querySelector('.catalog-cta')).toBeNull();
    expect(element.shadowRoot?.textContent).not.toContain('Случайный текст');
    expect(element.shadowRoot?.textContent).not.toContain('Продолжить');
  });

  it('switches language and persists the choice', async () => {
    stubCatalogFetch();
    const element = await mountCatalog();
    const beTab = element.shadowRoot?.querySelector("button[data-lang='be']");
    expect(beTab).toBeInstanceOf(HTMLButtonElement);
    (beTab as HTMLButtonElement).click();
    expect(rowTitles(element)).toEqual(['Дом і двор']);
    expect(sessionStorage.getItem('stepindev-typing-language')).toBe('be');
    expect(localStorage.length).toBe(0);

    document.body.innerHTML = '';
    const remounted = await mountCatalog();
    expect(rowTitles(remounted)).toEqual(['Дом і двор']);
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
        zones: [...section.classList].filter((name) => name.startsWith('zone-')),
      }),
    );
    expect(sections).toEqual([
      { key: 'custom', title: 'От учителя', progress: '0 из 1', zones: ['zone-lr'] },
      { key: 'warmup', title: 'Разминка', progress: '0 из 2', zones: ['zone-lm'] },
      { key: 'general', title: 'Тексты', progress: '0 из 1', zones: ['zone-lp'] },
      { key: 'informatics', title: 'Информатика', progress: '0 из 1', zones: ['zone-li'] },
      { key: 'hard', title: 'Сложные', progress: '0 из 1', zones: ['zone-ri'] },
    ]);
    expect(element.shadowRoot?.querySelector('.catalog-progress-track')).toBeNull();
    expect(element.shadowRoot?.querySelector('.catalog-section-desc')).toBeNull();
    expect(element.shadowRoot?.querySelector('.catalog-cta')).toBeNull();
  });

  it('renders an unknown backend-defined section with its title and a palette zone', async () => {
    const poetrySection = {
      key: 'poetry',
      title: 'Стихи',
      language: 'ru' as const,
      items: [{ id: 'ru-poetry-01', title: 'Осень', charCount: 120 }],
    };
    stubFetch(async () => jsonResponse({ ...catalog, sections: [poetrySection] }));
    const element = await mountCatalog();
    const section = element.shadowRoot?.querySelector("[data-section='poetry']");
    expect(section?.querySelector('h2')?.textContent).toBe('Стихи');
    expect([...(section?.classList ?? [])].filter((name) => name.startsWith('zone-'))).toEqual([
      'zone-lm',
    ]);
  });

  it('numbers pending rows uniformly across custom and built-in sections', async () => {
    stubCatalogFetch();
    const element = await mountCatalog();
    expect(sectionStatuses(element, 'custom')).toEqual(['1']);
    expect(sectionStatuses(element, 'warmup')).toEqual(['1', '2']);
    expect(
      element.shadowRoot
        ?.querySelector("[data-section='custom'] .catalog-row-status")
        ?.getAttribute('aria-hidden'),
    ).toBe('true');
  });

  it('records completion and returns to a done row without a next-text action', async () => {
    stubCatalogFetch();
    const element = await mountCatalog();
    const row = element.shadowRoot?.querySelector("[data-item-id='ru-warmup-01']");
    expect(row).toBeInstanceOf(HTMLButtonElement);
    (row as HTMLButtonElement).click();
    await waitFor(() => {
      const player = element.shadowRoot?.querySelector(TYPING_TAG);
      return player?.shadowRoot?.querySelector('h1')?.textContent === 'Дом и двор';
    });

    const player = element.shadowRoot?.querySelector(TYPING_TAG);
    await completeTyping(player, ['к', 'о', 'т'], ['KeyR', 'KeyJ', 'KeyN']);
    expect(summaryButtons(player)).toEqual(['Повторить', 'К списку текстов']);
    expect(player?.shadowRoot?.textContent).not.toContain('Следующий текст');

    const back = player?.shadowRoot?.querySelector('.typing-back');
    expect(back).toBeInstanceOf(HTMLButtonElement);
    expect(back?.textContent).toBe('← К списку');
    expect(back?.getAttribute('aria-label')).toBe('К списку текстов');
    expect(player?.shadowRoot?.querySelector('.typing-header-sep')).toBeInstanceOf(HTMLElement);
    const summaryBack = [...(player?.shadowRoot?.querySelectorAll('.summary button') ?? [])].find(
      (button) => button.textContent === 'К списку текстов',
    );
    expect(summaryBack).toBeInstanceOf(HTMLButtonElement);
    (summaryBack as HTMLButtonElement).click();
    await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Каталог текстов');

    const doneRow = element.shadowRoot?.querySelector("[data-item-id='ru-warmup-01']");
    expect(doneRow?.classList.contains('is-done')).toBe(true);
    expect(doneRow?.querySelector('.catalog-row-status.is-done')?.textContent).toBe('✓');
    expect(doneRow?.querySelector('.catalog-row-status')?.getAttribute('role')).toBe('img');
    expect(doneRow?.querySelector('.catalog-row-status')?.getAttribute('aria-label')).toBe(
      'Пройдено',
    );
    expect(doneRow?.querySelector('.catalog-speed-pill')).toBeNull();
    expect(doneRow?.querySelector('.catalog-row-title')?.getAttribute('title')).toBe('Дом и двор');
    expect(
      element.shadowRoot?.querySelector("[data-section='warmup'] .catalog-section-progress")
        ?.textContent,
    ).toBe('1 из 2');
    expect(
      element.shadowRoot?.querySelector("[data-section='warmup'] .catalog-section-progress b")
        ?.textContent,
    ).toBe('1');
    expect(element.shadowRoot?.querySelector('.catalog-cta')).toBeNull();
    expect(JSON.parse(sessionStorage.getItem('stepindev-typing-progress') ?? '{}')).toHaveProperty(
      'ru-warmup-01',
    );
    expect(localStorage.length).toBe(0);
  });

  it('marks a section complete after every row is done', async () => {
    stubCatalogFetch();
    const element = await mountCatalog();
    await openAndComplete(element, 'ru-warmup-01', ['к', 'о', 'т'], ['KeyR', 'KeyJ', 'KeyN']);
    await returnToCatalog(element);
    await openAndComplete(element, 'ru-warmup-02', ['п', 'ё', 'с'], ['KeyG', 'KeyT', 'KeyC']);
    await returnToCatalog(element);

    const warmup = element.shadowRoot?.querySelector("[data-section='warmup']");
    expect(warmup?.querySelector('.catalog-section-progress')?.textContent).toBe('✓ 2 из 2');
    expect(
      warmup?.querySelector('.catalog-section-progress')?.classList.contains('is-complete'),
    ).toBe(true);
  });

  it('shows saved speed and accuracy on a completed row', async () => {
    sessionStorage.setItem(
      'stepindev-typing-progress',
      JSON.stringify({
        'ru-warmup-01': { bestCpm: 59, bestAccuracy: 94.4 },
      }),
    );
    stubCatalogFetch();
    const element = await mountCatalog();
    const doneRow = element.shadowRoot?.querySelector("[data-item-id='ru-warmup-01']");
    expect(doneRow?.classList.contains('is-done')).toBe(true);
    expect(doneRow?.querySelector('.catalog-row-status.is-done')?.textContent).toBe('✓');
    expect(doneRow?.querySelector('.catalog-row-title')?.getAttribute('title')).toBe('Дом и двор');
    const pill = doneRow?.querySelector('.catalog-speed-pill');
    expect(pill?.textContent).toBe('59 зн/мин 94%');
    expect(pill?.querySelector('.catalog-speed-acc')?.textContent).toBe('94%');
  });

  it('launches a Belarusian text and returns to the catalog', async () => {
    stubCatalogFetch();
    const element = await mountCatalog();
    clickSelector(element, "button[data-lang='be']");
    clickSelector(element, '.catalog-row');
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
    expect(rowTitles(element)).toEqual(['Дом і двор']);
  });

  it('returns to the catalog when a row fails to load', async () => {
    stubFetch(async (input) => {
      const url = String(input);
      if (url.endsWith('/texts/ru-warmup-01')) {
        return jsonResponse({ error: 'нет' }, 500);
      }
      return jsonResponse(catalog);
    });
    const element = await mountCatalog();
    const row = element.shadowRoot?.querySelector("[data-item-id='ru-warmup-01']");
    expect(row).toBeInstanceOf(HTMLButtonElement);
    (row as HTMLButtonElement).click();
    await waitFor(() => element.shadowRoot?.querySelector('.typing-error')?.textContent === 'нет');
    expect(element.shadowRoot?.querySelector('h1')?.textContent).toBe('Каталог текстов');
    expect(element.shadowRoot?.querySelectorAll('.catalog-row').length).toBeGreaterThan(0);
  });

  it('surfaces backend error on catalog boot and falls back on non-JSON error', async () => {
    stubFetch(async () => jsonResponse({ error: 'Каталог не найден.' }, 404));
    const notFound = document.createElement(TYPING_CATALOG_TAG);
    notFound.setAttribute('src', '/api/typing/catalog/MISSING');
    document.body.append(notFound);
    await waitFor(
      () =>
        notFound.shadowRoot?.querySelector('.typing-error')?.textContent === 'Каталог не найден.',
    );

    stubFetch(async () => new Response('boom', { status: 500 }));
    const failed = document.createElement(TYPING_CATALOG_TAG);
    failed.setAttribute('src', '/api/typing/catalog/FAIL');
    document.body.append(failed);
    await waitFor(
      () =>
        failed.shadowRoot?.querySelector('.typing-error')?.textContent ===
        'Не удалось загрузить каталог (500).',
    );
  });

  it('hides the reset button on a clean session', async () => {
    stubCatalogFetch();
    const element = await mountCatalog();
    expect(element.shadowRoot?.querySelector('.catalog-reset')).toBeNull();
    expect(localStorage.length).toBe(0);
  });

  it('shows the reset button after completing a text or hiding hints', async () => {
    stubCatalogFetch();
    const element = await mountCatalog();
    await openAndComplete(element, 'ru-warmup-01', ['к', 'о', 'т'], ['KeyR', 'KeyJ', 'KeyN']);
    await returnToCatalog(element);
    expect(element.shadowRoot?.querySelector('.catalog-reset')).toBeInstanceOf(HTMLButtonElement);

    document.body.innerHTML = '';
    sessionStorage.clear();
    sessionStorage.setItem('stepindev-typing-keyboard', '0');
    const hinted = await mountCatalog();
    expect(hinted.shadowRoot?.querySelector('.catalog-reset')).toBeInstanceOf(HTMLButtonElement);

    document.body.innerHTML = '';
    sessionStorage.clear();
    sessionStorage.setItem('stepindev-typing-hands', '0');
    const handsHinted = await mountCatalog();
    expect(handsHinted.shadowRoot?.querySelector('.catalog-reset')).toBeInstanceOf(
      HTMLButtonElement,
    );
    expect(localStorage.length).toBe(0);
  });

  it('asks to confirm reset and keeps progress after cancel or Escape', async () => {
    stubCatalogFetch();
    const element = await mountCatalog();
    await openAndComplete(element, 'ru-warmup-01', ['к', 'о', 'т'], ['KeyR', 'KeyJ', 'KeyN']);
    await returnToCatalog(element);

    clickSelector(element, '.catalog-reset');
    expect(element.shadowRoot?.querySelector('.catalog-reset-ok')?.textContent).toBe('Сбросить?');
    expect(element.shadowRoot?.querySelector('.catalog-reset-cancel')?.textContent).toBe('Отмена');
    expect(
      element.shadowRoot
        ?.querySelector("[data-item-id='ru-warmup-01']")
        ?.classList.contains('is-done'),
    ).toBe(true);
    expect(element.shadowRoot?.activeElement).toBe(
      element.shadowRoot?.querySelector('.catalog-reset-ok'),
    );

    clickSelector(element, '.catalog-reset-cancel');
    expect(element.shadowRoot?.querySelector('.catalog-reset')).toBeInstanceOf(HTMLButtonElement);
    expect(
      element.shadowRoot
        ?.querySelector("[data-item-id='ru-warmup-01']")
        ?.classList.contains('is-done'),
    ).toBe(true);
    expect(element.shadowRoot?.activeElement).toBe(
      element.shadowRoot?.querySelector('.catalog-reset'),
    );

    clickSelector(element, '.catalog-reset');
    const confirmOk = element.shadowRoot?.querySelector('.catalog-reset-ok');
    expect(confirmOk).toBeInstanceOf(HTMLButtonElement);
    confirmOk?.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    expect(element.shadowRoot?.querySelector('.catalog-reset')).toBeInstanceOf(HTMLButtonElement);
    expect(
      element.shadowRoot
        ?.querySelector("[data-item-id='ru-warmup-01']")
        ?.classList.contains('is-done'),
    ).toBe(true);
    expect(element.shadowRoot?.activeElement).toBe(
      element.shadowRoot?.querySelector('.catalog-reset'),
    );
    expect(sessionStorage.getItem('stepindev-typing-progress')).toContain('ru-warmup-01');
  });

  it('clears progress and restores hints while keeping the selected language', async () => {
    stubCatalogFetch();
    const element = await mountCatalog();
    await openAndComplete(element, 'ru-warmup-01', ['к', 'о', 'т'], ['KeyR', 'KeyJ', 'KeyN']);
    await returnToCatalog(element);
    sessionStorage.setItem('stepindev-typing-keyboard', '0');
    sessionStorage.setItem('stepindev-typing-hands', '0');
    clickSelector(element, "button[data-lang='be']");
    expect(rowTitles(element)).toEqual(['Дом і двор']);

    clickSelector(element, '.catalog-reset');
    clickSelector(element, '.catalog-reset-ok');
    expect(element.shadowRoot?.querySelector('.catalog-reset')).toBeNull();
    expect(rowTitles(element)).toEqual(['Дом і двор']);
    expect(
      element.shadowRoot?.querySelector("button[data-lang='be']")?.getAttribute('aria-selected'),
    ).toBe('true');
    expect(sessionStorage.getItem('stepindev-typing-progress')).toBeNull();
    expect(sessionStorage.getItem('stepindev-typing-keyboard')).toBeNull();
    expect(sessionStorage.getItem('stepindev-typing-hands')).toBeNull();
    expect(sessionStorage.getItem('stepindev-typing-language')).toBe('be');
    expect(element.shadowRoot?.activeElement).toBe(
      element.shadowRoot?.querySelector("button[data-lang='be']"),
    );

    clickSelector(element, "button[data-lang='ru']");
    const doneRow = element.shadowRoot?.querySelector("[data-item-id='ru-warmup-01']");
    expect(doneRow?.classList.contains('is-done')).toBe(false);
    expect(
      element.shadowRoot?.querySelector("[data-section='warmup'] .catalog-section-progress")
        ?.textContent,
    ).toBe('0 из 2');
    expect(localStorage.length).toBe(0);
  });

  it('closes the reset confirmation when switching language', async () => {
    stubCatalogFetch();
    const element = await mountCatalog();
    await openAndComplete(element, 'ru-warmup-01', ['к', 'о', 'т'], ['KeyR', 'KeyJ', 'KeyN']);
    await returnToCatalog(element);
    clickSelector(element, '.catalog-reset');
    expect(element.shadowRoot?.querySelector('.catalog-reset-ok')).toBeInstanceOf(
      HTMLButtonElement,
    );

    clickSelector(element, "button[data-lang='be']");
    expect(element.shadowRoot?.querySelector('.catalog-reset-confirm')).toBeNull();
    expect(element.shadowRoot?.querySelector('.catalog-reset')).toBeInstanceOf(HTMLButtonElement);
    expect(sessionStorage.getItem('stepindev-typing-progress')).toContain('ru-warmup-01');
    expect(rowTitles(element)).toEqual(['Дом і двор']);
  });

  it('closes the reset confirmation when opening a text', async () => {
    stubCatalogFetch();
    const element = await mountCatalog();
    await openAndComplete(element, 'ru-warmup-01', ['к', 'о', 'т'], ['KeyR', 'KeyJ', 'KeyN']);
    await returnToCatalog(element);
    clickSelector(element, '.catalog-reset');
    expect(element.shadowRoot?.querySelector('.catalog-reset-ok')).toBeInstanceOf(
      HTMLButtonElement,
    );

    clickSelector(element, "[data-item-id='ru-warmup-02']");
    await waitFor(() => Boolean(element.shadowRoot?.querySelector(TYPING_TAG)));
    await returnToCatalog(element);
    expect(element.shadowRoot?.querySelector('.catalog-reset-confirm')).toBeNull();
    expect(element.shadowRoot?.querySelector('.catalog-reset')).toBeInstanceOf(HTMLButtonElement);
    expect(sessionStorage.getItem('stepindev-typing-progress')).toContain('ru-warmup-01');
  });

  it('hides reset on an empty catalog even when session progress exists', async () => {
    sessionStorage.setItem(
      'stepindev-typing-progress',
      JSON.stringify({ 'ru-warmup-01': { bestCpm: 59, bestAccuracy: 94 } }),
    );
    stubFetch(async () => jsonResponse({ ...catalog, sections: [] }));
    const element = await mountCatalog();
    expect(element.shadowRoot?.querySelector('.catalog-reset')).toBeNull();
    expect(element.shadowRoot?.textContent).toContain('Учитель пока не открыл тексты в каталоге.');
  });

  it('hides reset confirmation while a text is loading', async () => {
    let releaseText: ((value: Response) => void) | undefined;
    stubFetch(async (input) => {
      const url = String(input);
      const match = /\/texts\/([^/?]+)$/.exec(url);
      if (match?.[1] === 'ru-warmup-02') {
        return await new Promise<Response>((resolve) => {
          releaseText = resolve;
        });
      }
      if (match) {
        const text = texts[decodeURIComponent(match[1]!)];
        return text ? jsonResponse(text) : jsonResponse({ error: 'нет' }, 404);
      }
      return jsonResponse(catalog);
    });
    const element = await mountCatalog();
    await openAndComplete(element, 'ru-warmup-01', ['к', 'о', 'т'], ['KeyR', 'KeyJ', 'KeyN']);
    await returnToCatalog(element);
    clickSelector(element, '.catalog-reset');
    clickSelector(element, "[data-item-id='ru-warmup-02']");
    await waitFor(() => element.shadowRoot?.querySelector('.catalog-reset-confirm') === null);
    expect(element.shadowRoot?.querySelector('h1')?.textContent).toBe('Каталог текстов');
    expect(sessionStorage.getItem('stepindev-typing-progress')).toContain('ru-warmup-01');
    expect(releaseText).toBeTypeOf('function');
    releaseText?.(jsonResponse(texts['ru-warmup-02']));
    await waitFor(() => Boolean(element.shadowRoot?.querySelector(TYPING_TAG)));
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

function rowTitles(element: HTMLElement): Array<string | null> {
  return [...(element.shadowRoot?.querySelectorAll('.catalog-row-title') ?? [])].map(
    (node) => node.textContent,
  );
}

function sectionStatuses(element: HTMLElement, section: string): Array<string | null> {
  return [
    ...(element.shadowRoot?.querySelectorAll(`[data-section='${section}'] .catalog-row-status`) ??
      []),
  ].map((node) => node.textContent);
}

function clickSelector(element: HTMLElement, selector: string): void {
  const node = element.shadowRoot?.querySelector(selector);
  expect(node).toBeInstanceOf(HTMLButtonElement);
  (node as HTMLButtonElement).click();
}

function typeKey(input: HTMLInputElement, key: string, code: string): void {
  input.dispatchEvent(new KeyboardEvent('keydown', { key, code, bubbles: true }));
}

function summaryButtons(player: Element | null | undefined): Array<string | null> {
  return [...(player?.shadowRoot?.querySelectorAll('.summary button') ?? [])].map(
    (node) => node.textContent,
  );
}

async function completeTyping(
  player: Element | null | undefined,
  keys: string[],
  codes: string[],
): Promise<void> {
  const input = player?.shadowRoot?.querySelector('.typing-input') as HTMLInputElement;
  for (const [index, key] of keys.entries()) {
    typeKey(input, key, codes[index]!);
  }
  await waitFor(
    () => player?.shadowRoot?.querySelector('.summary h2')?.textContent === 'Текст завершён',
  );
}

async function openAndComplete(
  element: HTMLElement,
  itemId: string,
  keys: string[],
  codes: string[],
): Promise<void> {
  const row = element.shadowRoot?.querySelector(`[data-item-id='${itemId}']`);
  expect(row).toBeInstanceOf(HTMLButtonElement);
  (row as HTMLButtonElement).click();
  await waitFor(() => Boolean(element.shadowRoot?.querySelector(TYPING_TAG)));
  await completeTyping(element.shadowRoot?.querySelector(TYPING_TAG), keys, codes);
}

async function returnToCatalog(element: HTMLElement): Promise<void> {
  const player = element.shadowRoot?.querySelector(TYPING_TAG);
  const back = player?.shadowRoot?.querySelector('.typing-back');
  expect(back).toBeInstanceOf(HTMLButtonElement);
  (back as HTMLButtonElement).click();
  await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Каталог текстов');
}
