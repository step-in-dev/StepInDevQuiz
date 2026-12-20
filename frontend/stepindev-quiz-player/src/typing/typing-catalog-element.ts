import { TYPING_CATALOG_TAG, TYPING_TAG } from '../constants';
import themeStyles from '../theme.css';
import typingStyles from './typing.css';
import {
  categoryLabel,
  languageBadge,
  parseTypingCatalogDocument,
  parseTypingTextDocument,
  type StudentTypingCatalogDocument,
  type StudentTypingCatalogItem,
  type TypingCategory,
  type TypingLanguage,
} from './typing-document';
import { defineTypingElement, type StepindevTypingElement } from './typing-element';
import { renderTypingError } from './typing-render';

const sheet = themeStyles + typingStyles;

export class StepindevTypingCatalogElement extends HTMLElement {
  static readonly observedAttributes = ['src'];

  readonly #shadow: ShadowRoot;
  #syncedSrc: string | null | undefined;
  #bootId = 0;
  #catalog: StudentTypingCatalogDocument | null = null;
  #language: TypingLanguage | 'all' = 'all';
  #category: TypingCategory | 'all' = 'all';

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
      renderTypingError(this.#shadow, 'Не указан адрес свободного тренажёра.');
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
      this.#language = catalog.enabledLanguages.length === 1 ? catalog.enabledLanguages[0]! : 'all';
      this.#category = 'all';
      this.#renderCatalog();
    } catch (error) {
      if (bootId !== this.#bootId) {
        return;
      }
      const message = error instanceof Error ? error.message : 'Не удалось загрузить каталог.';
      renderTypingError(this.#shadow, message);
    }
  }

  #visibleItems(): StudentTypingCatalogItem[] {
    const catalog = this.#catalog;
    if (!catalog) {
      return [];
    }
    return catalog.items.filter((item) => {
      const languageOk = this.#language === 'all' || item.language === this.#language;
      const categoryOk =
        this.#category === 'all' || item.category === this.#category || item.category === null;
      return languageOk && categoryOk;
    });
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
    const title = this.#shadow.ownerDocument.createElement('h1');
    title.textContent = 'Свободный тренажёр';
    wrap.append(title);

    if (catalog.items.length === 0) {
      const empty = this.#shadow.ownerDocument.createElement('p');
      empty.className = 'catalog-empty';
      empty.textContent = 'Учитель пока не открыл тексты для свободного тренажёра.';
      wrap.append(empty);
      this.#shadow.append(style, wrap);
      return;
    }

    wrap.append(this.#languageTabs(catalog), this.#categoryChips(), this.#grid());
    this.#shadow.append(style, wrap);
  }

  #showCatalogError(message: string): void {
    this.#renderCatalog();
    const error = this.#shadow.ownerDocument.createElement('p');
    error.className = 'typing-error';
    error.textContent = message;
    this.#shadow.append(error);
  }

  #languageTabs(catalog: StudentTypingCatalogDocument): HTMLElement {
    const tabs = this.#shadow.ownerDocument.createElement('div');
    tabs.className = 'catalog-tabs';
    if (catalog.enabledLanguages.length > 1) {
      tabs.append(
        this.#filterButton('Все', this.#language === 'all', () => this.#setLanguage('all')),
      );
    }
    for (const language of catalog.enabledLanguages) {
      tabs.append(
        this.#filterButton(languageBadge(language), this.#language === language, () =>
          this.#setLanguage(language),
        ),
      );
    }
    return tabs;
  }

  #categoryChips(): HTMLElement {
    const chips = this.#shadow.ownerDocument.createElement('div');
    chips.className = 'catalog-chips';
    const categories: Array<TypingCategory | 'all'> = [
      'all',
      'warmup',
      'general',
      'informatics',
      'hard',
    ];
    for (const category of categories) {
      const label = category === 'all' ? 'Все' : categoryLabel(category);
      chips.append(
        this.#filterButton(label, this.#category === category, () => this.#setCategory(category)),
      );
    }
    return chips;
  }

  #grid(): HTMLElement {
    const grid = this.#shadow.ownerDocument.createElement('div');
    grid.className = 'catalog-grid';
    const items = this.#visibleItems();
    if (items.length === 0) {
      const empty = this.#shadow.ownerDocument.createElement('p');
      empty.className = 'catalog-empty';
      empty.textContent = 'Нет текстов по выбранным фильтрам.';
      grid.append(empty);
      return grid;
    }
    for (const item of items) {
      const card = this.#shadow.ownerDocument.createElement('button');
      card.type = 'button';
      card.className = 'catalog-card';
      card.dataset.itemId = item.id;
      const name = this.#shadow.ownerDocument.createElement('strong');
      name.textContent = item.title;
      const meta = this.#shadow.ownerDocument.createElement('span');
      const category = categoryLabel(item.category);
      meta.textContent = `${languageBadge(item.language)}${category ? ` · ${category}` : ''} · ~${item.charCount} зн.`;
      card.append(name, meta);
      card.addEventListener('click', () => void this.#openItem(item.id));
      grid.append(card);
    }
    return grid;
  }

  #filterButton(label: string, active: boolean, onClick: () => void): HTMLButtonElement {
    const button = this.#shadow.ownerDocument.createElement('button');
    button.type = 'button';
    button.className = active ? 'chip is-active' : 'chip';
    button.textContent = label;
    button.addEventListener('click', onClick);
    return button;
  }

  #setLanguage(language: TypingLanguage | 'all'): void {
    this.#language = language;
    this.#renderCatalog();
  }

  #setCategory(category: TypingCategory | 'all'): void {
    this.#category = category;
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
    const items = this.#visibleItems();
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
