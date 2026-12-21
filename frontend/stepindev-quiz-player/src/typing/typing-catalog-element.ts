import { TYPING_CATALOG_TAG, TYPING_TAG } from '../constants';
import themeStyles from '../theme.css';
import catalogStyles from './typing-catalog.css';
import {
  type CatalogSection,
  cardMeta,
  completedCount,
  flattenCatalogSections,
  groupCatalogSections,
  pickQuickStartItem,
  progressLabel,
  quickStartLabel,
  resolveCatalogLanguage,
} from './typing-catalog-model';
import {
  languageLabel,
  parseTypingCatalogDocument,
  parseTypingTextDocument,
  type StudentTypingCatalogDocument,
  type StudentTypingCatalogItem,
  type TypingLanguage,
} from './typing-document';
import { defineTypingElement, type StepindevTypingElement } from './typing-element';
import {
  readSavedLanguage,
  readTypingProgress,
  type TypingProgressEntry,
  type TypingProgressMap,
  writeSavedLanguage,
} from './typing-progress';
import { renderTypingError } from './typing-render';

const sheet = themeStyles + catalogStyles;

export class StepindevTypingCatalogElement extends HTMLElement {
  static readonly observedAttributes = ['src'];

  readonly #shadow: ShadowRoot;
  #syncedSrc: string | null | undefined;
  #bootId = 0;
  #catalog: StudentTypingCatalogDocument | null = null;
  #language: TypingLanguage = 'ru';

  constructor() {
    super();
    this.#shadow = this.attachShadow({ mode: 'open' });
  }

  connectedCallback(): void {
    this.#syncFromAttributes();
  }

  attributeChangedCallback(name: string, oldValue: string | null, newValue: string | null): void {
    if (name === 'src' && oldValue !== newValue && this.isConnected) {
      this.#syncFromAttributes();
    }
  }

  #syncFromAttributes(): void {
    const src = this.getAttribute('src');
    if (src === this.#syncedSrc) {
      return;
    }
    this.#syncedSrc = src;
    void this.#boot();
  }

  async #boot(): Promise<void> {
    const bootId = ++this.#bootId;
    const src = this.getAttribute('src');
    if (!src) {
      renderTypingError(this.#shadow, 'Не указан адрес каталога текстов.');
      return;
    }

    try {
      const response = await fetch(src, {
        credentials: 'same-origin',
        headers: { Accept: 'application/json' },
      });
      if (!response.ok) {
        throw new Error(`Не удалось загрузить каталог (${response.status}).`);
      }
      const catalog = parseTypingCatalogDocument((await response.json()) as unknown);
      if (bootId !== this.#bootId) {
        return;
      }
      this.#catalog = catalog;
      this.#language = resolveCatalogLanguage(catalog.enabledLanguages, readSavedLanguage());
      this.#renderCatalog();
    } catch (error) {
      if (bootId !== this.#bootId) {
        return;
      }
      const message = error instanceof Error ? error.message : 'Не удалось загрузить каталог.';
      renderTypingError(this.#shadow, message);
    }
  }

  #languageItems(): StudentTypingCatalogItem[] {
    return this.#catalog?.items.filter((item) => item.language === this.#language) ?? [];
  }

  #orderedLanguageItems(): StudentTypingCatalogItem[] {
    return flattenCatalogSections(groupCatalogSections(this.#languageItems()));
  }

  #renderCatalog(): void {
    const catalog = this.#catalog;
    if (!catalog) {
      return;
    }

    this.#shadow.innerHTML = '';
    const style = this.#shadow.ownerDocument.createElement('style');
    style.textContent = sheet;
    const wrap = this.#shadow.ownerDocument.createElement('div');
    wrap.className = 'catalog';
    const orderedItems = this.#orderedLanguageItems();
    const progress = readTypingProgress();
    wrap.append(this.#buildHeader(catalog, orderedItems, progress));

    if (catalog.items.length === 0) {
      wrap.append(
        emptyMessage(this.#shadow, 'Учитель пока не открыл тексты для клавиатурного тренажёра.'),
      );
      this.#shadow.append(style, wrap);
      return;
    }

    if (orderedItems.length === 0) {
      wrap.append(emptyMessage(this.#shadow, 'Нет текстов на выбранном языке.'));
      this.#shadow.append(style, wrap);
      return;
    }

    for (const section of groupCatalogSections(this.#languageItems())) {
      wrap.append(this.#buildSection(section, progress));
    }
    this.#shadow.append(style, wrap);
  }

  #showCatalogError(message: string): void {
    this.#renderCatalog();
    const error = this.#shadow.ownerDocument.createElement('p');
    error.className = 'typing-error';
    error.textContent = message;
    const header = this.#shadow.querySelector('.catalog-header');
    if (header) {
      header.after(error);
      return;
    }
    this.#shadow.append(error);
  }

  #buildHeader(
    catalog: StudentTypingCatalogDocument,
    orderedItems: StudentTypingCatalogItem[],
    progress: TypingProgressMap,
  ): HTMLElement {
    const header = this.#shadow.ownerDocument.createElement('header');
    header.className = 'catalog-header';
    const title = this.#shadow.ownerDocument.createElement('h1');
    title.textContent = 'Клавиатурный тренажёр';
    const controls = this.#shadow.ownerDocument.createElement('div');
    controls.className = 'catalog-controls';
    if (catalog.enabledLanguages.length > 1) {
      controls.append(this.#buildLanguageSwitcher(catalog));
    }
    if (orderedItems.length > 0) {
      controls.append(this.#buildQuickStart(orderedItems, progress));
    }
    header.append(title, controls);
    return header;
  }

  #buildLanguageSwitcher(catalog: StudentTypingCatalogDocument): HTMLElement {
    const tabs = this.#shadow.ownerDocument.createElement('div');
    tabs.className = 'lang-segment';
    tabs.setAttribute('role', 'tablist');
    tabs.setAttribute('aria-label', 'Язык текстов');
    for (const language of catalog.enabledLanguages) {
      const selected = this.#language === language;
      const button = this.#shadow.ownerDocument.createElement('button');
      button.type = 'button';
      button.className = selected ? 'lang-tab is-active' : 'lang-tab';
      button.setAttribute('role', 'tab');
      button.dataset.lang = language;
      button.setAttribute('aria-selected', selected ? 'true' : 'false');
      button.textContent = languageLabel(language);
      button.addEventListener('click', () => this.#setLanguage(language));
      tabs.append(button);
    }
    return tabs;
  }

  #buildQuickStart(
    orderedItems: StudentTypingCatalogItem[],
    progress: TypingProgressMap,
  ): HTMLButtonElement {
    const button = this.#shadow.ownerDocument.createElement('button');
    button.type = 'button';
    button.className = 'catalog-cta';
    button.textContent = quickStartLabel(orderedItems, progress);
    button.addEventListener('click', () => this.#openQuickStart(orderedItems, progress));
    return button;
  }

  #buildSection(section: CatalogSection, progress: TypingProgressMap): HTMLElement {
    const root = this.#shadow.ownerDocument.createElement('section');
    root.className = 'catalog-section';
    root.dataset.section = section.key;
    const head = this.#shadow.ownerDocument.createElement('div');
    head.className = 'catalog-section-head';
    const title = this.#shadow.ownerDocument.createElement('h2');
    title.className = 'catalog-section-title';
    title.textContent = section.title;
    head.append(title);
    if (section.subtitle) {
      const desc = this.#shadow.ownerDocument.createElement('span');
      desc.className = 'catalog-section-desc';
      desc.textContent = section.subtitle;
      head.append(desc);
    }
    const done = completedCount(section.items, progress);
    const pill = this.#shadow.ownerDocument.createElement('span');
    pill.className =
      done === section.items.length
        ? 'catalog-section-progress is-complete'
        : 'catalog-section-progress';
    pill.textContent = progressLabel(done, section.items.length);
    head.append(pill);
    const grid = this.#shadow.ownerDocument.createElement('div');
    grid.className = 'catalog-grid';
    for (const item of section.items) {
      grid.append(this.#buildCard(item, progress[item.id]));
    }
    root.append(head, grid);
    return root;
  }

  #buildCard(
    item: StudentTypingCatalogItem,
    entry: TypingProgressEntry | undefined,
  ): HTMLButtonElement {
    const card = this.#shadow.ownerDocument.createElement('button');
    card.type = 'button';
    card.className = entry ? 'catalog-card is-done' : 'catalog-card';
    card.dataset.itemId = item.id;
    const head = this.#shadow.ownerDocument.createElement('div');
    head.className = 'catalog-card-head';
    const title = this.#shadow.ownerDocument.createElement('strong');
    title.className = 'catalog-card-title';
    title.textContent = item.title;
    head.append(title);
    if (entry) {
      const badge = this.#shadow.ownerDocument.createElement('span');
      badge.className = 'catalog-done-badge';
      badge.setAttribute('aria-label', 'Пройдено');
      badge.textContent = '✓';
      head.append(badge);
    }
    const meta = this.#shadow.ownerDocument.createElement('span');
    meta.className = 'catalog-card-meta';
    meta.textContent = cardMeta(item, entry);
    card.append(head, meta);
    card.addEventListener('click', () => void this.#openItem(item.id));
    return card;
  }

  #openQuickStart(orderedItems: StudentTypingCatalogItem[], progress: TypingProgressMap): void {
    const pick = pickQuickStartItem(orderedItems, progress);
    if (pick) {
      void this.#openItem(pick.id);
    }
  }

  #setLanguage(language: TypingLanguage): void {
    this.#language = language;
    writeSavedLanguage(language);
    this.#renderCatalog();
  }

  async #openItem(itemId: string): Promise<void> {
    const src = this.getAttribute('src');
    if (!src) {
      return;
    }

    try {
      const response = await fetch(`${src}/texts/${encodeURIComponent(itemId)}`, {
        credentials: 'same-origin',
        headers: { Accept: 'application/json' },
      });
      if (!response.ok) {
        throw new Error(`Не удалось загрузить текст (${response.status}).`);
      }
      const documentModel = parseTypingTextDocument((await response.json()) as unknown);
      defineTypingElement();
      this.#shadow.innerHTML = '';
      const player = this.#shadow.ownerDocument.createElement(TYPING_TAG) as StepindevTypingElement;
      this.#shadow.append(player);
      player.loadDocument(documentModel, {
        onBack: () => this.#renderCatalog(),
        onNext: () => void this.#openNext(itemId),
      });
    } catch (error) {
      const message = error instanceof Error ? error.message : 'Не удалось загрузить текст.';
      this.#showCatalogError(message);
    }
  }

  async #openNext(currentId: string): Promise<void> {
    const items = this.#orderedLanguageItems();
    if (items.length === 0) {
      this.#renderCatalog();
      return;
    }
    const index = items.findIndex((item) => item.id === currentId);
    const next = items[(index + 1) % items.length] ?? items[0]!;
    await this.#openItem(next.id);
  }
}

export function defineTypingCatalogElement(): void {
  if (!customElements.get(TYPING_CATALOG_TAG)) {
    customElements.define(TYPING_CATALOG_TAG, StepindevTypingCatalogElement);
  }
}

function emptyMessage(shadow: ShadowRoot, text: string): HTMLParagraphElement {
  const empty = shadow.ownerDocument.createElement('p');
  empty.className = 'catalog-empty';
  empty.textContent = text;
  return empty;
}
