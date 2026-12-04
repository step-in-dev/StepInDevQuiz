import { REVIEW_TAG } from '../constants';
import { type RenderPlayerHandle, renderPlayer } from '../player/render';
import type { ReviewOverlay } from '../player/review-overlay';
import themeStyles from '../theme.css';
import { submittedAttemptsSample } from './copy';
import reviewStyles from './review.css';
import { buildCorrectOverlay, buildWrongOverlay, toReviewDocument } from './review-document';
import {
  parseReviewReport,
  type ReviewQuestion,
  type ReviewReport,
  type ReviewSort,
} from './review-types';

type OverlayMode = 'wrong' | 'correct' | null;

interface TeacherBarUi {
  stats: HTMLElement;
  title: HTMLElement;
  sample: HTMLElement;
  testNumber: HTMLElement;
  deleted: HTMLElement;
  wrongToggle: HTMLButtonElement;
  correctToggle: HTMLButtonElement;
  previous: HTMLButtonElement;
  next: HTMLButtonElement;
  sort: HTMLSelectElement;
  fullscreen: HTMLButtonElement;
}

const refreshIconPath =
  'M12 4.5a7.5 7.5 0 1 1-7.42 8.62 .75 .75 0 0 1 1.49-.24A6 6 0 1 0 7.2 8.4H9a.75.75 0 0 1 0 1.5H5.25A.75.75 0 0 1 4.5 9.15V5.25a.75.75 0 0 1 1.5 0V7.4A7.47 7.47 0 0 1 12 4.5Z';

const fullscreenEnterPath =
  'M4.5 5.75C4.5 5.05964 5.05964 4.5 5.75 4.5H7.75C8.16421 4.5 8.5 4.16421 8.5 3.75C8.5 3.33579 8.16421 3 7.75 3H5.75C4.23122 3 3 4.23122 3 5.75V7.75C3 8.16421 3.33579 8.5 3.75 8.5C4.16421 8.5 4.5 8.16421 4.5 7.75V5.75ZM4.5 18.25C4.5 18.9404 5.05964 19.5 5.75 19.5H7.75C8.16421 19.5 8.5 19.8358 8.5 20.25C8.5 20.6642 8.16421 21 7.75 21H5.75C4.23122 21 3 19.7688 3 18.25V16.25C3 15.8358 3.33579 15.5 3.75 15.5C4.16421 15.5 4.5 15.8358 4.5 16.25V18.25ZM18.25 4.5C18.9404 4.5 19.5 5.05964 19.5 5.75V7.75C19.5 8.16421 19.8358 8.5 20.25 8.5C20.6642 8.5 21 8.16421 21 7.75V5.75C21 4.23122 19.7688 3 18.25 3H16.25C15.8358 3 15.5 3.33579 15.5 3.75C15.5 4.16421 15.8358 4.5 16.25 4.5H18.25ZM19.5 18.25C19.5 18.9404 18.9404 19.5 18.25 19.5H16.25C15.8358 19.5 15.5 19.8358 15.5 20.25C15.5 20.6642 15.8358 21 16.25 21H18.25C19.7688 21 21 19.7688 21 18.25V16.25C21 15.8358 20.6642 15.5 20.25 15.5C19.8358 15.5 19.5 15.8358 19.5 16.25V18.25Z';

const fullscreenExitPath =
  'M8.5 3.75C8.5 3.33579 8.16421 3 7.75 3C7.33579 3 7 3.33579 7 3.75V6.25C7 6.66421 6.66421 7 6.25 7H3.75C3.33579 7 3 7.33579 3 7.75C3 8.16421 3.33579 8.5 3.75 8.5H6.25C7.49264 8.5 8.5 7.49264 8.5 6.25V3.75ZM8.5 20.25C8.5 20.6642 8.16421 21 7.75 21C7.33579 21 7 20.6642 7 20.25V17.75C7 17.3358 6.66421 17 6.25 17H3.75C3.33579 17 3 16.6642 3 16.25C3 15.8358 3.33579 15.5 3.75 15.5H6.25C7.49264 15.5 8.5 16.5074 8.5 17.75V20.25ZM16.25 3C15.8358 3 15.5 3.33579 15.5 3.75V6.25C15.5 7.49264 16.5074 8.5 17.75 8.5H20.25C20.6642 8.5 21 8.16421 21 7.75C21 7.33579 20.6642 7 20.25 7H17.75C17.3358 7 17 6.66421 17 6.25V3.75C17 3.33579 16.6642 3 16.25 3ZM15.5 20.25C15.5 20.6642 15.8358 21 16.25 21C16.6642 21 17 20.6642 17 20.25V17.75C17 17.3358 17.3358 17 17.75 17H20.25C20.6642 17 21 16.6642 21 16.25C21 15.8358 20.6642 15.5 20.25 15.5H17.75C16.5074 15.5 15.5 16.5074 15.5 17.75V20.25Z';

export class StepindevQuizReviewElement extends HTMLElement {
  static readonly observedAttributes = ['src', 'token', 'question', 'sort'];

  readonly #shadow: ShadowRoot;
  #syncedSrc: string | null | undefined;
  #syncedToken: string | null | undefined;
  #syncedQuestion: string | null | undefined;
  #bootId = 0;
  #report: ReviewReport | null = null;
  #questions: ReviewQuestion[] = [];
  #index = 0;
  #overlayMode: OverlayMode = null;
  #sort: ReviewSort = 'order';
  #playerHandle: RenderPlayerHandle | null = null;
  #bar: HTMLElement | null = null;
  #barUi: TeacherBarUi | null = null;
  #empty: HTMLElement | null = null;
  #playerHost: HTMLElement | null = null;
  #onKeyDown = (event: KeyboardEvent): void => this.#handleKey(event);
  #onFullscreenChange = (): void => this.#syncFullscreenLabel();

  constructor() {
    super();
    this.#shadow = this.attachShadow({ mode: 'open' });
  }

  connectedCallback(): void {
    this.#syncFromAttributes();
    this.ownerDocument.addEventListener('keydown', this.#onKeyDown);
    this.ownerDocument.addEventListener('fullscreenchange', this.#onFullscreenChange);
  }

  disconnectedCallback(): void {
    this.ownerDocument.removeEventListener('keydown', this.#onKeyDown);
    this.ownerDocument.removeEventListener('fullscreenchange', this.#onFullscreenChange);
    this.#disposePlayer();
  }

  attributeChangedCallback(): void {
    if (this.isConnected) {
      this.#syncFromAttributes();
    }
  }

  #syncFromAttributes(): void {
    const src = this.getAttribute('src');
    const token = this.getAttribute('token');
    const question = this.getAttribute('question');
    const sort = this.getAttribute('sort') === 'hardest' ? 'hardest' : 'order';
    if (src === this.#syncedSrc && token === this.#syncedToken && this.#report) {
      const questionChanged = question !== this.#syncedQuestion;
      const previousSort = this.#sort;
      this.#syncedQuestion = question;
      this.#sort = sort;
      const currentId = this.#questions[this.#index]?.questionId;
      this.#applySort();
      if (questionChanged) {
        this.#selectQuestion(question);
        this.#overlayMode = null;
      } else {
        this.#selectQuestion(currentId);
        if (previousSort !== this.#sort) {
          this.#overlayMode = null;
        }
      }

      if (previousSort !== this.#sort || !this.#playerHandle) {
        this.#mountPlayer();
      } else if (questionChanged) {
        const questionId = this.#questions[this.#index]?.questionId;
        if (questionId) {
          this.#playerHandle.goToQuestion(questionId);
        }
      }

      this.#updateBar();
      return;
    }

    this.#syncedSrc = src;
    this.#syncedToken = token;
    this.#syncedQuestion = question;
    this.#sort = sort;
    void this.#boot();
  }

  async #boot(): Promise<void> {
    const bootId = ++this.#bootId;
    const keepId = this.#questions[this.#index]?.questionId;
    const keepOverlay = this.#overlayMode;
    const src = this.getAttribute('src');
    const token = this.getAttribute('token') ?? '';
    if (!src) {
      this.#renderError('Не указан адрес отчёта.');
      return;
    }

    try {
      const response = await fetch(src, {
        credentials: 'same-origin',
        headers: {
          Accept: 'application/json',
          'X-Review-Token': token,
        },
      });
      if (!response.ok) {
        throw new Error(`Не удалось загрузить разбор (${response.status}).`);
      }

      const report = parseReviewReport((await response.json()) as unknown);
      if (bootId !== this.#bootId) {
        return;
      }

      this.#report = report;
      this.#applySort();
      if (keepId) {
        this.#selectQuestion(keepId);
        this.#overlayMode =
          keepOverlay && this.#questions[this.#index]?.questionId === keepId
            ? this.#validOverlay(keepOverlay)
            : null;
      } else {
        this.#selectQuestion(this.getAttribute('question'));
        this.#overlayMode = null;
      }

      this.#ensureShell();
      this.#mountPlayer();
      this.#updateBar();
    } catch (error) {
      if (bootId !== this.#bootId) {
        return;
      }

      const message = error instanceof Error ? error.message : 'Не удалось загрузить разбор.';
      this.#renderError(message);
    }
  }

  #selectQuestion(questionId: string | null | undefined): void {
    if (!questionId) {
      this.#index = 0;
      return;
    }

    const index = this.#questions.findIndex((question) => question.questionId === questionId);
    this.#index = index >= 0 ? index : 0;
  }

  #applySort(): void {
    const questions = this.#report?.submittedAttempts === 0 ? [] : (this.#report?.questions ?? []);
    this.#questions =
      this.#sort === 'hardest'
        ? [...questions].sort(
            (left, right) =>
              left.correctPercent - right.correctPercent ||
              right.wrongCount - left.wrongCount ||
              left.number - right.number,
          )
        : [...questions].sort((left, right) => left.number - right.number);
  }

  #validOverlay(mode: OverlayMode): OverlayMode {
    const question = this.#questions[this.#index];
    if (!question || mode === null) {
      return null;
    }

    if (mode === 'wrong' && buildWrongOverlay(question) === null) {
      return null;
    }

    return mode;
  }

  #handleKey(event: KeyboardEvent): void {
    if (event.defaultPrevented || event.ctrlKey || event.metaKey || event.altKey) {
      return;
    }

    if (shortcutBlocked(event)) {
      return;
    }

    if (event.key === 'ArrowRight') {
      event.preventDefault();
      this.#playerHandle?.step(1);
      return;
    }

    if (event.key === 'ArrowLeft') {
      event.preventDefault();
      this.#playerHandle?.step(-1);
      return;
    }

    if (event.key === ' ' || event.key === 'Enter') {
      event.preventDefault();
      this.#toggleOverlay('correct');
      return;
    }

    if (event.key === 'Escape') {
      if (this.#overlayMode !== null) {
        event.preventDefault();
        this.#setOverlayMode(null);
      }
      return;
    }

    if (event.code === 'KeyF') {
      event.preventDefault();
      void this.#toggleFullscreen();
    }
  }

  #toggleOverlay(mode: 'wrong' | 'correct'): void {
    if (this.#overlayMode === mode) {
      this.#setOverlayMode(null);
      return;
    }

    if (mode === 'wrong' && this.#wrongOverlay() === null) {
      return;
    }

    this.#setOverlayMode(mode);
  }

  #setOverlayMode(mode: OverlayMode): void {
    this.#overlayMode = mode;
    this.#playerHandle?.setReviewOverlay(this.#activeOverlay());
    this.#updateBar();
  }

  #activeOverlay(): ReviewOverlay | null {
    const question = this.#questions[this.#index];
    if (!question || this.#overlayMode === null) {
      return null;
    }

    return this.#overlayMode === 'wrong' ? this.#wrongOverlay() : buildCorrectOverlay(question);
  }

  #wrongOverlay(): ReviewOverlay | null {
    const question = this.#questions[this.#index];
    return question ? buildWrongOverlay(question) : null;
  }

  async #toggleFullscreen(): Promise<void> {
    try {
      const root = this.ownerDocument.documentElement;
      if (this.ownerDocument.fullscreenElement) {
        await this.ownerDocument.exitFullscreen();
        return;
      }

      await root.requestFullscreen();
    } catch {
      // Fullscreen can be denied (iframe, permissions policy, user gesture).
    }
  }

  #fullscreenLabel(): string {
    return this.ownerDocument.fullscreenElement ? 'Выйти из полного экрана' : 'Полный экран';
  }

  #syncFullscreenLabel(): void {
    const button = this.#barUi?.fullscreen;
    if (!button) {
      return;
    }

    const label = this.#fullscreenLabel();
    button.setAttribute('aria-label', label);
    button.title = label;
    const path = this.ownerDocument.fullscreenElement ? fullscreenExitPath : fullscreenEnterPath;
    const svgPath = button.querySelector('path');
    if (svgPath) {
      svgPath.setAttribute('d', path);
    }
  }

  #setSort(sort: ReviewSort): void {
    const attr = sort === 'hardest' ? 'hardest' : '';
    const current = this.getAttribute('sort') === 'hardest' ? 'hardest' : '';
    if (attr !== current) {
      this.setAttribute('sort', attr);
      return;
    }

    const currentId = this.#questions[this.#index]?.questionId;
    this.#sort = sort;
    this.#applySort();
    this.#selectQuestion(currentId);
    this.#overlayMode = null;
    this.#mountPlayer();
    this.#updateBar();
  }

  #onPlayerPosition(questionId: string): void {
    const currentId = this.#questions[this.#index]?.questionId;
    if (questionId === currentId) {
      return;
    }

    this.#selectQuestion(questionId);
    this.#overlayMode = null;
    this.#updateBar();
  }

  #renderError(message: string): void {
    this.#disposePlayer();
    this.#bar = null;
    this.#barUi = null;
    this.#empty = null;
    this.#playerHost = null;
    this.#shadow.innerHTML = '';
    this.#adoptStyles();
    const error = this.ownerDocument.createElement('p');
    error.className = 'error';
    error.textContent = message;
    this.#shadow.append(error);
  }

  #ensureShell(): void {
    if (
      this.#bar &&
      this.#barUi &&
      this.#empty &&
      this.#playerHost &&
      this.#shadow.querySelector('.review')
    ) {
      return;
    }

    this.#disposePlayer();
    this.#shadow.innerHTML = '';
    this.#adoptStyles();
    const root = this.ownerDocument.createElement('div');
    root.className = 'review';
    const bar = this.ownerDocument.createElement('header');
    bar.className = 'teacher-bar';
    const empty = this.ownerDocument.createElement('p');
    empty.className = 'empty';
    empty.hidden = true;
    const host = this.ownerDocument.createElement('div');
    host.className = 'review-player-host';
    host.attachShadow({ mode: 'open' });
    root.append(bar, empty, host);
    this.#shadow.append(root);
    this.#bar = bar;
    this.#barUi = this.#buildBar(bar);
    this.#empty = empty;
    this.#playerHost = host;
  }

  #buildBar(bar: HTMLElement): TeacherBarUi {
    const doc = this.ownerDocument;
    const context = doc.createElement('div');
    context.className = 'teacher-bar-context';
    const stats = doc.createElement('p');
    stats.className = 'stats';
    const title = doc.createElement('p');
    title.className = 'title';
    const sample = doc.createElement('p');
    sample.className = 'sample';
    const testNumber = badge(doc, '');
    const deleted = badge(doc, 'Удалённый вопрос');
    deleted.classList.add('is-deleted');
    context.append(stats, title, sample, testNumber, deleted);

    const controls = doc.createElement('div');
    controls.className = 'teacher-bar-controls';
    const wrongToggle = this.#toggleButton('Частая ошибка', 'wrong', 'is-wrong');
    const correctToggle = this.#toggleButton('Верный ответ', 'correct', 'is-correct');
    const previous = this.#navButton('previous', 'Назад', -1);
    const next = this.#navButton('next', 'Далее', 1);
    const divider = doc.createElement('span');
    divider.className = 'divider';
    const sort = this.#sortSelect();
    const refresh = iconButton(doc, 'Обновить', refreshIconPath, () => {
      void this.#boot();
    });
    const fullscreen = iconButton(doc, this.#fullscreenLabel(), fullscreenEnterPath, () => {
      void this.#toggleFullscreen();
    });
    controls.append(wrongToggle, correctToggle, previous, next, divider, sort, refresh, fullscreen);
    bar.append(context, controls);
    return {
      stats,
      title,
      sample,
      testNumber,
      deleted,
      wrongToggle,
      correctToggle,
      previous,
      next,
      sort,
      fullscreen,
    };
  }

  #updateBar(): void {
    const ui = this.#barUi;
    const report = this.#report;
    if (!ui || !report) {
      return;
    }

    const question = this.#questions[this.#index];
    const hasQuestion = question != null;
    ui.title.hidden = hasQuestion;
    ui.title.textContent = hasQuestion ? '' : report.title;
    if (question) {
      ui.stats.hidden = false;
      this.#fillStats(ui.stats, question);
      const showNumber = this.#sort === 'hardest' && question.number !== this.#index + 1;
      ui.testNumber.hidden = !showNumber;
      ui.testNumber.textContent = showNumber ? `№${question.number} в тесте` : '';
      ui.deleted.hidden = !question.isDeleted;
      ui.deleted.textContent = question.isDeleted ? 'Удалённый вопрос' : '';
    } else {
      ui.stats.hidden = true;
      ui.stats.replaceChildren();
      ui.testNumber.hidden = true;
      ui.testNumber.textContent = '';
      ui.deleted.hidden = true;
      ui.deleted.textContent = '';
    }

    if (report.submittedAttempts > 0) {
      ui.sample.hidden = false;
      ui.sample.textContent = submittedAttemptsSample(report.submittedAttempts);
    } else {
      ui.sample.hidden = true;
      ui.sample.textContent = '';
    }

    const wrong = this.#wrongOverlay();
    ui.wrongToggle.disabled = !hasQuestion || wrong === null;
    ui.wrongToggle.setAttribute('aria-pressed', this.#overlayMode === 'wrong' ? 'true' : 'false');
    ui.correctToggle.disabled = !hasQuestion;
    ui.correctToggle.setAttribute(
      'aria-pressed',
      this.#overlayMode === 'correct' ? 'true' : 'false',
    );
    ui.previous.disabled = !hasQuestion || this.#index <= 0;
    ui.next.disabled = !hasQuestion || this.#index >= this.#questions.length - 1;
    ui.sort.value = this.#sort;
    this.#syncFullscreenLabel();
  }

  #fillStats(stats: HTMLElement, question: ReviewQuestion): void {
    const percent = this.ownerDocument.createElement('span');
    const value = this.ownerDocument.createElement('strong');
    value.textContent = `${question.correctPercent}%`;
    percent.append(value, ' верно');
    stats.replaceChildren(
      stat(this.ownerDocument, 'Верно ', question.correctCount),
      ' · ',
      stat(this.ownerDocument, 'Неверно ', question.wrongCount),
      ' · ',
      stat(this.ownerDocument, 'Без ответа ', question.skippedCount),
      ' · ',
      percent,
    );
  }

  #toggleButton(label: string, mode: 'wrong' | 'correct', tone: string): HTMLButtonElement {
    const button = this.ownerDocument.createElement('button');
    button.type = 'button';
    button.className = `toggle ${tone}`;
    button.textContent = label;
    button.addEventListener('click', () => this.#toggleOverlay(mode));
    return button;
  }

  #navButton(className: string, label: string, delta: number): HTMLButtonElement {
    const button = this.ownerDocument.createElement('button');
    button.type = 'button';
    button.className = className;
    button.textContent = label;
    button.addEventListener('click', () => this.#playerHandle?.step(delta));
    return button;
  }

  #sortSelect(): HTMLSelectElement {
    const select = this.ownerDocument.createElement('select');
    select.setAttribute('aria-label', 'Порядок вопросов');
    const order = this.ownerDocument.createElement('option');
    order.value = 'order';
    order.textContent = 'По порядку';
    const hardest = this.ownerDocument.createElement('option');
    hardest.value = 'hardest';
    hardest.textContent = 'Сначала сложные';
    select.append(order, hardest);
    select.addEventListener('change', () => {
      this.#setSort(select.value === 'hardest' ? 'hardest' : 'order');
    });
    return select;
  }

  #mountPlayer(): void {
    const report = this.#report;
    const host = this.#playerHost;
    const empty = this.#empty;
    if (!report || !host || !empty) {
      return;
    }

    this.#disposePlayer();
    const playerRoot = host.shadowRoot;
    if (!playerRoot) {
      return;
    }

    if (report.submittedAttempts === 0 || this.#questions.length === 0) {
      host.hidden = true;
      empty.hidden = false;
      empty.textContent =
        report.submittedAttempts === 0 ? 'Пока нет завершённых попыток.' : 'В отчёте нет вопросов.';
      return;
    }

    host.hidden = false;
    empty.hidden = true;
    empty.textContent = '';
    const { document, presentation } = toReviewDocument(report, this.#questions, (imageId) =>
      this.#imageUrl(imageId),
    );
    this.#playerHandle = renderPlayer(playerRoot, document, {
      answers: {},
      onAnswersChange: () => undefined,
      initialQuestionId: this.#questions[this.#index]?.questionId,
      onPositionChange: (questionId) => this.#onPlayerPosition(questionId),
      presentation,
      readOnly: true,
    });
    const overlay = this.#activeOverlay();
    if (overlay) {
      this.#playerHandle.setReviewOverlay(overlay);
    }
  }

  #disposePlayer(): void {
    this.#playerHandle?.dispose();
    this.#playerHandle = null;
  }

  #imageUrl(imageId: string): string {
    const src = (this.getAttribute('src') ?? '').replace(/\/$/, '');
    const token = this.getAttribute('token') ?? '';
    const url = `${src}/images/${encodeURIComponent(imageId)}`;
    return token ? `${url}?token=${encodeURIComponent(token)}` : url;
  }

  #adoptStyles(): void {
    const style = this.ownerDocument.createElement('style');
    style.textContent = themeStyles + reviewStyles;
    this.#shadow.append(style);
  }
}

export function defineQuizReviewElement(): void {
  if (!customElements.get(REVIEW_TAG)) {
    customElements.define(REVIEW_TAG, StepindevQuizReviewElement);
  }
}

function shortcutBlocked(event: KeyboardEvent): boolean {
  for (const node of event.composedPath()) {
    if (!(node instanceof Element)) {
      continue;
    }

    const tag = node.tagName;
    if (tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT' || tag === 'BUTTON') {
      return true;
    }
  }

  return false;
}

function stat(document: Document, label: string, count: number): HTMLElement {
  const item = document.createElement('span');
  const value = document.createElement('strong');
  value.textContent = String(count);
  item.append(label, value);
  return item;
}

function badge(document: Document, text: string): HTMLElement {
  const item = document.createElement('span');
  item.className = 'badge';
  item.textContent = text;
  return item;
}

function iconButton(
  document: Document,
  label: string,
  pathD: string,
  onClick: () => void,
): HTMLButtonElement {
  const button = document.createElement('button');
  button.type = 'button';
  button.className = 'icon';
  button.setAttribute('aria-label', label);
  button.title = label;
  const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
  svg.setAttribute('viewBox', '0 0 24 24');
  svg.setAttribute('aria-hidden', 'true');
  svg.setAttribute('focusable', 'false');
  const path = document.createElementNS('http://www.w3.org/2000/svg', 'path');
  path.setAttribute('fill', 'currentColor');
  path.setAttribute('d', pathD);
  svg.append(path);
  button.append(svg);
  button.addEventListener('click', onClick);
  return button;
}
