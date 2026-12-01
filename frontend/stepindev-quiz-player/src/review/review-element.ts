import { REVIEW_TAG } from '../constants';
import { type RenderPlayerHandle, renderPlayer } from '../player/render';
import type { ReviewOverlay } from '../player/review-overlay';
import { submittedAttemptsSample } from './copy';
import reviewStyles from './review.css';
import { buildCorrectOverlay, buildWrongOverlay, toPracticeDocument } from './review-document';
import {
  parseReviewReport,
  type ReviewQuestion,
  type ReviewReport,
  type ReviewSort,
} from './review-types';

type OverlayMode = 'wrong' | 'correct' | null;

const refreshIconPath =
  'M12 4.5a7.5 7.5 0 1 1-7.42 8.62 .75 .75 0 0 1 1.49-.24A6 6 0 1 0 7.2 8.4H9a.75.75 0 0 1 0 1.5H5.25A.75.75 0 0 1 4.5 9.15V5.25a.75.75 0 0 1 1.5 0V7.4A7.47 7.47 0 0 1 12 4.5Z';

const fullscreenEnterPath =
  'M4.5 5.75A1.25 1.25 0 0 1 5.75 4.5h3.5a.75.75 0 0 1 0 1.5h-3.5v3.5a.75.75 0 0 1-1.5 0v-3.75Zm10.25-1.25a.75.75 0 0 1 .75.75v3.5a.75.75 0 0 1-1.5 0v-3.5h-3.5a.75.75 0 0 1 0-1.5h4.25ZM4.5 18.25c0 .69.56 1.25 1.25 1.25h3.5a.75.75 0 0 0 0-1.5h-3.5v-3.5a.75.75 0 0 0-1.5 0v3.75Zm15-3.75a.75.75 0 0 0-1.5 0v3.5h-3.5a.75.75 0 0 0 0 1.5h4.25c.69 0 1.25-.56 1.25-1.25v-3.75Z';

const fullscreenExitPath =
  'M8.25 5.5a.75.75 0 0 1 .75.75v2.25h2.25a.75.75 0 0 1 0 1.5H8.25A.75.75 0 0 1 7.5 9.25V6.25a.75.75 0 0 1 .75-.75Zm7.5 0a.75.75 0 0 1 .75.75v3a.75.75 0 0 1-.75.75h-3a.75.75 0 0 1 0-1.5h2.25V6.25a.75.75 0 0 1 .75-.75ZM8.25 14a.75.75 0 0 1 .75.75v2.25h2.25a.75.75 0 0 1 0 1.5H8.25a.75.75 0 0 1-.75-.75v-3a.75.75 0 0 1 .75-.75Zm7.5 0h-3a.75.75 0 0 0 0 1.5h2.25v2.25a.75.75 0 0 0 1.5 0v-3a.75.75 0 0 0-.75-.75Z';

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
  #empty: HTMLElement | null = null;
  #playerHost: HTMLElement | null = null;
  #fullscreenButton: HTMLButtonElement | null = null;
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
        this.#selectInitialQuestion();
        this.#overlayMode = null;
      } else {
        this.#keepQuestion(currentId);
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

      this.#renderBar();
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
        this.#keepQuestion(keepId);
        this.#overlayMode =
          keepOverlay && this.#questions[this.#index]?.questionId === keepId
            ? this.#validOverlay(keepOverlay)
            : null;
      } else {
        this.#selectInitialQuestion();
        this.#overlayMode = null;
      }

      this.#ensureShell();
      this.#mountPlayer();
      this.#renderBar();
    } catch (error) {
      if (bootId !== this.#bootId) {
        return;
      }

      const message = error instanceof Error ? error.message : 'Не удалось загрузить разбор.';
      this.#renderError(message);
    }
  }

  #selectInitialQuestion(): void {
    const requested = this.getAttribute('question');
    if (!requested) {
      this.#index = 0;
      return;
    }

    const index = this.#questions.findIndex((question) => question.questionId === requested);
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

  #keepQuestion(questionId: string | undefined): void {
    if (!questionId) {
      this.#index = 0;
      return;
    }

    const index = this.#questions.findIndex((question) => question.questionId === questionId);
    this.#index = index >= 0 ? index : 0;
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
    this.#renderBar();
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
    if (!this.#fullscreenButton) {
      return;
    }

    const label = this.#fullscreenLabel();
    this.#fullscreenButton.setAttribute('aria-label', label);
    this.#fullscreenButton.title = label;
    const path = this.ownerDocument.fullscreenElement ? fullscreenExitPath : fullscreenEnterPath;
    const svgPath = this.#fullscreenButton.querySelector('path');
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
    this.#keepQuestion(currentId);
    this.#overlayMode = null;
    this.#mountPlayer();
    this.#renderBar();
  }

  #onPlayerPosition(questionId: string): void {
    const currentId = this.#questions[this.#index]?.questionId;
    if (questionId === currentId) {
      return;
    }

    this.#keepQuestion(questionId);
    this.#overlayMode = null;
    this.#renderBar();
  }

  #renderError(message: string): void {
    this.#disposePlayer();
    this.#bar = null;
    this.#empty = null;
    this.#playerHost = null;
    this.#fullscreenButton = null;
    this.#shadow.innerHTML = '';
    this.#adoptStyles();
    const error = this.ownerDocument.createElement('p');
    error.className = 'error';
    error.textContent = message;
    this.#shadow.append(error);
  }

  #ensureShell(): void {
    if (this.#bar && this.#empty && this.#playerHost && this.#shadow.querySelector('.review')) {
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
    this.#empty = empty;
    this.#playerHost = host;
  }

  #renderBar(): void {
    const bar = this.#bar;
    const report = this.#report;
    if (!bar || !report) {
      return;
    }

    bar.replaceChildren();
    const context = this.ownerDocument.createElement('div');
    context.className = 'teacher-bar-context';
    const question = this.#questions[this.#index];
    if (question) {
      context.append(this.#renderStats(question));
      if (report.submittedAttempts > 0) {
        const sample = this.ownerDocument.createElement('p');
        sample.className = 'sample';
        sample.textContent = submittedAttemptsSample(report.submittedAttempts);
        context.append(sample);
      }

      if (this.#sort === 'hardest' && question.number !== this.#index + 1) {
        context.append(badge(this.ownerDocument, `№${question.number} в тесте`));
      }

      if (question.isDeleted) {
        const deleted = badge(this.ownerDocument, 'Удалённый вопрос');
        deleted.classList.add('is-deleted');
        context.append(deleted);
      }
    } else {
      const title = this.ownerDocument.createElement('p');
      title.className = 'title';
      title.textContent = report.title;
      context.append(title);
      if (report.submittedAttempts > 0) {
        const sample = this.ownerDocument.createElement('p');
        sample.className = 'sample';
        sample.textContent = submittedAttemptsSample(report.submittedAttempts);
        context.append(sample);
      }
    }

    const controls = this.ownerDocument.createElement('div');
    controls.className = 'teacher-bar-controls';
    const hasQuestion = question != null;
    const wrong = this.#wrongOverlay();
    controls.append(
      this.#toggleButton('Частая ошибка', 'wrong', hasQuestion && wrong !== null, 'is-wrong'),
      this.#toggleButton('Верный ответ', 'correct', hasQuestion, 'is-correct'),
      this.#previousButton(hasQuestion),
      this.#nextButton(hasQuestion),
    );
    const divider = this.ownerDocument.createElement('span');
    divider.className = 'divider';
    controls.append(
      divider,
      this.#sortSelect(),
      this.#refreshButton(),
      this.#fullscreenToolButton(),
    );
    bar.append(context, controls);
  }

  #renderStats(question: ReviewQuestion): HTMLElement {
    const stats = this.ownerDocument.createElement('p');
    stats.className = 'stats';
    const percent = this.ownerDocument.createElement('span');
    const value = this.ownerDocument.createElement('strong');
    value.textContent = `${question.correctPercent}%`;
    percent.append(value, ' верно');
    stats.append(
      stat(this.ownerDocument, 'Верно ', question.correctCount),
      ' · ',
      stat(this.ownerDocument, 'Неверно ', question.wrongCount),
      ' · ',
      stat(this.ownerDocument, 'Без ответа ', question.skippedCount),
      ' · ',
      percent,
    );
    return stats;
  }

  #toggleButton(
    label: string,
    mode: 'wrong' | 'correct',
    enabled: boolean,
    tone: string,
  ): HTMLButtonElement {
    const button = this.ownerDocument.createElement('button');
    button.type = 'button';
    button.className = `toggle ${tone}`;
    button.textContent = label;
    button.disabled = !enabled;
    button.setAttribute('aria-pressed', this.#overlayMode === mode ? 'true' : 'false');
    button.addEventListener('click', () => this.#toggleOverlay(mode));
    return button;
  }

  #previousButton(enabled: boolean): HTMLButtonElement {
    const button = this.ownerDocument.createElement('button');
    button.type = 'button';
    button.className = 'previous';
    button.textContent = 'Назад';
    button.disabled = !enabled || this.#index <= 0;
    button.addEventListener('click', () => this.#playerHandle?.step(-1));
    return button;
  }

  #nextButton(enabled: boolean): HTMLButtonElement {
    const button = this.ownerDocument.createElement('button');
    button.type = 'button';
    button.className = 'next';
    button.textContent = 'Далее';
    button.disabled = !enabled || this.#index >= this.#questions.length - 1;
    button.addEventListener('click', () => this.#playerHandle?.step(1));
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
    select.value = this.#sort;
    select.addEventListener('change', () => {
      this.#setSort(select.value === 'hardest' ? 'hardest' : 'order');
    });
    return select;
  }

  #refreshButton(): HTMLButtonElement {
    return iconButton(this.ownerDocument, 'Обновить', refreshIconPath, () => {
      void this.#boot();
    });
  }

  #fullscreenToolButton(): HTMLButtonElement {
    const path = this.ownerDocument.fullscreenElement ? fullscreenExitPath : fullscreenEnterPath;
    const button = iconButton(this.ownerDocument, this.#fullscreenLabel(), path, () => {
      void this.#toggleFullscreen();
    });
    this.#fullscreenButton = button;
    return button;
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
    const { document, presentation } = toPracticeDocument(report, this.#questions, (imageId) =>
      this.#imageUrl(imageId),
    );
    this.#playerHandle = renderPlayer(playerRoot, document, {
      answers: {},
      onAnswersChange: () => undefined,
      initialQuestionId: this.#questions[this.#index]?.questionId,
      onPositionChange: (questionId) => this.#onPlayerPosition(questionId),
      presentation,
      readOnly: true,
      hideActions: true,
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
    style.textContent = reviewStyles;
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

    if (node.classList.contains('step') || node.classList.contains('match-meaning')) {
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
