import { TYPING_CATALOG_TAG, TYPING_TAG } from '../constants';
import themeStyles from '../theme.css';
import catalogStyles from './typing-catalog.css';
import {
  type CatalogSection,
  charCountLabel,
  completedCount,
  groupCatalogSections,
  progressLabel,
  resolveCatalogLanguage,
  sectionProgressPercent,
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
  hasTypingResettableState,
  readSavedLanguage,
  readTypingProgress,
  resetTypingSession,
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
  #confirmingReset = false;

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
    this.#confirmingReset = false;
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
    const sections = groupCatalogSections(this.#languageItems());
    const progress = readTypingProgress();
    wrap.append(this.#buildHeader(catalog, progress));

    if (catalog.items.length === 0) {
      wrap.append(emptyMessage(this.#shadow, 'Учитель пока не открыл тексты в каталоге.'));
      this.#shadow.append(style, wrap);
      return;
    }

    if (sections.length === 0) {
      wrap.append(emptyMessage(this.#shadow, 'Нет текстов на выбранном языке.'));
      this.#shadow.append(style, wrap);
      return;
    }

    for (const section of sections) {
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

  #buildHeader(catalog: StudentTypingCatalogDocument, progress: TypingProgressMap): HTMLElement {
    const header = this.#shadow.ownerDocument.createElement('header');
    header.className = 'catalog-header';
    const title = this.#shadow.ownerDocument.createElement('h1');
    title.textContent = 'Каталог текстов';
    header.append(title);
    const showReset = catalog.items.length > 0 && hasTypingResettableState(progress);
    const showLanguages = catalog.enabledLanguages.length > 1;
    if (showReset || showLanguages) {
      header.append(this.#buildHeaderActions(catalog, showReset, showLanguages));
    }
    return header;
  }

  #buildHeaderActions(
    catalog: StudentTypingCatalogDocument,
    showReset: boolean,
    showLanguages: boolean,
  ): HTMLElement {
    const actions = this.#shadow.ownerDocument.createElement('div');
    actions.className = 'catalog-header-actions';
    if (showReset) {
      actions.append(this.#buildResetControl());
    }
    if (showLanguages) {
      actions.append(this.#buildLanguageSwitcher(catalog));
    }
    return actions;
  }

  #buildResetControl(): HTMLElement {
    if (!this.#confirmingReset) {
      const button = this.#shadow.ownerDocument.createElement('button');
      button.type = 'button';
      button.className = 'catalog-reset';
      button.textContent = 'Сбросить';
      button.title = 'Сбросить прогресс и вернуть подсказки';
      button.setAttribute('aria-label', 'Сбросить прогресс и вернуть подсказки');
      button.addEventListener('click', () => this.#beginResetConfirm());
      return button;
    }

    const group = this.#shadow.ownerDocument.createElement('div');
    group.className = 'catalog-reset-confirm';
    group.setAttribute('role', 'group');
    group.setAttribute('aria-label', 'Подтверждение сброса');
    const ok = this.#shadow.ownerDocument.createElement('button');
    ok.type = 'button';
    ok.className = 'catalog-reset-ok';
    ok.textContent = 'Сбросить?';
    ok.addEventListener('click', () => this.#applyReset());
    const cancel = this.#shadow.ownerDocument.createElement('button');
    cancel.type = 'button';
    cancel.className = 'catalog-reset-cancel';
    cancel.textContent = 'Отмена';
    cancel.addEventListener('click', () => this.#cancelReset());
    group.addEventListener('keydown', (event) => {
      if (event.key === 'Escape') {
        event.preventDefault();
        this.#cancelReset();
      }
    });
    group.append(ok, cancel);
    return group;
  }

  #beginResetConfirm(): void {
    this.#confirmingReset = true;
    this.#renderCatalog();
    this.#shadow.querySelector<HTMLButtonElement>('.catalog-reset-ok')?.focus();
  }

  #applyReset(): void {
    resetTypingSession();
    this.#confirmingReset = false;
    this.#renderCatalog();
    this.#focusAfterReset();
  }

  #focusAfterReset(): void {
    const activeTab = this.#shadow.querySelector<HTMLButtonElement>('.lang-tab.is-active');
    if (activeTab) {
      activeTab.focus();
      return;
    }
    const title = this.#shadow.querySelector('h1');
    if (title instanceof HTMLElement) {
      title.tabIndex = -1;
      title.focus();
    }
  }

  #cancelReset(): void {
    this.#confirmingReset = false;
    this.#renderCatalog();
    this.#shadow.querySelector<HTMLButtonElement>('.catalog-reset')?.focus();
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

  #buildSection(section: CatalogSection, progress: TypingProgressMap): HTMLElement {
    const root = this.#shadow.ownerDocument.createElement('section');
    root.className = 'catalog-section';
    root.dataset.section = section.key;
    const done = completedCount(section.items, progress);
    const total = section.items.length;
    root.append(this.#buildSectionHead(section.title, done, total));
    const list = this.#shadow.ownerDocument.createElement('ul');
    list.className = 'catalog-list';
    for (const [index, item] of section.items.entries()) {
      const row = this.#shadow.ownerDocument.createElement('li');
      row.append(this.#buildRow(item, index + 1, progress[item.id]));
      list.append(row);
    }
    root.append(list);
    return root;
  }

  #buildSectionHead(titleText: string, done: number, total: number): HTMLElement {
    const head = this.#shadow.ownerDocument.createElement('div');
    head.className = 'catalog-section-head';
    const title = this.#shadow.ownerDocument.createElement('h2');
    title.className = 'catalog-section-title';
    title.textContent = titleText;
    const right = this.#shadow.ownerDocument.createElement('div');
    right.className = 'catalog-section-right';
    const complete = done === total;
    const track = this.#shadow.ownerDocument.createElement('div');
    track.className = 'catalog-progress-track';
    track.setAttribute('aria-hidden', 'true');
    const fill = this.#shadow.ownerDocument.createElement('div');
    fill.className = complete ? 'catalog-progress-fill is-complete' : 'catalog-progress-fill';
    fill.style.width = `${sectionProgressPercent(done, total)}%`;
    track.append(fill);
    const pill = this.#shadow.ownerDocument.createElement('span');
    pill.className = complete ? 'catalog-section-progress is-complete' : 'catalog-section-progress';
    pill.textContent = progressLabel(done, total);
    right.append(track, pill);
    head.append(title, right);
    return head;
  }

  #buildRow(
    item: StudentTypingCatalogItem,
    order: number,
    entry: TypingProgressEntry | undefined,
  ): HTMLButtonElement {
    const row = this.#shadow.ownerDocument.createElement('button');
    row.type = 'button';
    row.className = entry ? 'catalog-row is-done' : 'catalog-row';
    row.dataset.itemId = item.id;
    row.append(this.#buildRowStatus(order, entry !== undefined), this.#buildRowTitle(item.title));
    row.append(this.#buildRowMeta(item, entry));
    row.addEventListener('click', () => void this.#openItem(item.id));
    return row;
  }

  #buildRowStatus(order: number, done: boolean): HTMLSpanElement {
    const status = this.#shadow.ownerDocument.createElement('span');
    status.className = done ? 'catalog-row-status is-done' : 'catalog-row-status';
    if (done) {
      status.setAttribute('role', 'img');
      status.setAttribute('aria-label', 'Пройдено');
      status.textContent = '✓';
    } else {
      status.setAttribute('aria-hidden', 'true');
      status.textContent = String(order);
    }
    return status;
  }

  #buildRowTitle(titleText: string): HTMLSpanElement {
    const title = this.#shadow.ownerDocument.createElement('span');
    title.className = 'catalog-row-title';
    title.title = titleText;
    title.textContent = titleText;
    return title;
  }

  #buildRowMeta(
    item: StudentTypingCatalogItem,
    entry: TypingProgressEntry | undefined,
  ): HTMLSpanElement {
    const meta = this.#shadow.ownerDocument.createElement('span');
    meta.className = 'catalog-row-meta';
    const chars = this.#shadow.ownerDocument.createElement('span');
    chars.className = 'catalog-row-chars';
    chars.textContent = charCountLabel(item.charCount);
    meta.append(chars);
    if (entry && entry.bestCpm > 0) {
      meta.append(this.#buildSpeedPill(entry));
    }
    const arrow = this.#shadow.ownerDocument.createElement('span');
    arrow.className = 'catalog-row-arrow';
    arrow.setAttribute('aria-hidden', 'true');
    arrow.textContent = '→';
    meta.append(arrow);
    return meta;
  }

  #buildSpeedPill(entry: TypingProgressEntry): HTMLSpanElement {
    const pill = this.#shadow.ownerDocument.createElement('span');
    pill.className = 'catalog-speed-pill';
    pill.append(`${entry.bestCpm} зн/мин`);
    if (entry.bestAccuracy > 0) {
      const accuracy = this.#shadow.ownerDocument.createElement('span');
      accuracy.className = 'catalog-speed-acc';
      accuracy.textContent = `${Math.round(entry.bestAccuracy)}%`;
      pill.append(' ', accuracy);
    }
    return pill;
  }

  #setLanguage(language: TypingLanguage): void {
    this.#language = language;
    this.#confirmingReset = false;
    writeSavedLanguage(language);
    this.#renderCatalog();
  }

  async #openItem(itemId: string): Promise<void> {
    const src = this.getAttribute('src');
    if (!src) {
      return;
    }
    if (this.#confirmingReset) {
      this.#confirmingReset = false;
      this.#renderCatalog();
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
      });
    } catch (error) {
      const message = error instanceof Error ? error.message : 'Не удалось загрузить текст.';
      this.#showCatalogError(message);
    }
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
