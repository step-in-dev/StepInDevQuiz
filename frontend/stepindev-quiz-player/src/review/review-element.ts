import { REVIEW_TAG } from '../constants';
import promptStyles from '../player/prompt.css';
import { appendChoiceText, createPrompt } from '../player/prompt-dom';
import { submittedAttemptsSample } from './copy';
import reviewStyles from './review.css';
import {
  parseReviewReport,
  type ReviewQuestion,
  type ReviewReport,
  type ReviewSort,
} from './review-types';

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
  #reveal = false;
  #sort: ReviewSort = 'order';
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
        this.#reveal = false;
      } else {
        this.#keepQuestion(currentId);
        if (previousSort !== this.#sort) {
          this.#reveal = false;
        }
      }

      this.#render();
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
    const keepReveal = this.#reveal && keepId != null;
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
        this.#reveal = keepReveal && this.#questions[this.#index]?.questionId === keepId;
      } else {
        this.#selectInitialQuestion();
        this.#reveal = false;
      }

      this.#render();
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

  #handleKey(event: KeyboardEvent): void {
    if (event.defaultPrevented || event.ctrlKey || event.metaKey || event.altKey) {
      return;
    }

    if (
      this.#shadow.activeElement instanceof HTMLButtonElement &&
      (event.key === ' ' || event.key === 'Enter')
    ) {
      return;
    }

    if (event.key === 'ArrowRight') {
      event.preventDefault();
      this.#move(1);
      return;
    }

    if (event.key === 'ArrowLeft') {
      event.preventDefault();
      this.#move(-1);
      return;
    }

    if (event.key === ' ' || event.key === 'Enter') {
      event.preventDefault();
      this.#toggleReveal();
      return;
    }

    if (event.code === 'KeyF') {
      event.preventDefault();
      void this.#toggleFullscreen();
    }
  }

  #move(delta: number): void {
    const next = this.#index + delta;
    if (next < 0 || next >= this.#questions.length) {
      return;
    }

    this.#index = next;
    this.#reveal = false;
    this.#render();
  }

  #toggleReveal(): void {
    this.#reveal = !this.#reveal;
    this.#render();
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
    if (this.#fullscreenButton) {
      this.#fullscreenButton.textContent = this.#fullscreenLabel();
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
    this.#reveal = false;
    this.#render();
  }

  #renderError(message: string): void {
    this.#shadow.innerHTML = '';
    this.#adoptStyles();
    const error = this.ownerDocument.createElement('p');
    error.className = 'error';
    error.textContent = message;
    this.#shadow.append(error);
  }

  #render(): void {
    this.#shadow.innerHTML = '';
    this.#adoptStyles();
    const report = this.#report;
    if (!report) {
      return;
    }

    const root = this.ownerDocument.createElement('div');
    root.className = 'review';
    root.append(this.#renderTopbar(report));

    if (report.submittedAttempts === 0 || this.#questions.length === 0) {
      const empty = this.ownerDocument.createElement('p');
      empty.className = 'empty';
      empty.textContent =
        report.submittedAttempts === 0 ? 'Пока нет завершённых попыток.' : 'В отчёте нет вопросов.';
      root.append(empty);
      this.#shadow.append(root);
      return;
    }

    const question = this.#questions[this.#index];
    if (!question) {
      return;
    }

    root.append(this.#renderSlide(question));
    this.#shadow.append(root);
  }

  #renderTopbar(report: ReviewReport): HTMLElement {
    const bar = this.ownerDocument.createElement('div');
    bar.className = 'topbar';

    const titleWrap = this.ownerDocument.createElement('div');
    titleWrap.className = 'topbar-title';
    const title = this.ownerDocument.createElement('h1');
    title.textContent = report.title;
    if (report.submittedAttempts > 0) {
      const sample = this.ownerDocument.createElement('p');
      sample.className = 'sample';
      sample.textContent = submittedAttemptsSample(report.submittedAttempts);
      titleWrap.append(title, sample);
    } else {
      titleWrap.append(title);
    }

    const actions = this.ownerDocument.createElement('div');
    actions.className = 'topbar-actions';
    actions.append(this.#sortToggle());
    const counter = this.ownerDocument.createElement('span');
    counter.className = 'counter';
    counter.textContent =
      this.#questions.length === 0 ? '0 / 0' : `${this.#index + 1} / ${this.#questions.length}`;
    actions.append(counter);
    actions.append(
      this.#toolButton('Обновить', () => {
        void this.#boot();
      }),
      this.#fullscreenToolButton(),
    );

    bar.append(titleWrap, actions);
    return bar;
  }

  #sortToggle(): HTMLElement {
    const group = this.ownerDocument.createElement('div');
    group.className = 'segment';
    group.append(
      this.#pressedButton('По порядку', this.#sort === 'order', () => this.#setSort('order')),
      this.#pressedButton('Сначала сложные', this.#sort === 'hardest', () =>
        this.#setSort('hardest'),
      ),
    );
    return group;
  }

  #renderSlide(question: ReviewQuestion): HTMLElement {
    const slide = this.ownerDocument.createElement('section');
    slide.className = 'slide';

    const meta = this.ownerDocument.createElement('p');
    meta.className = 'meta';
    meta.append(`Вопрос ${question.number}`);
    if (question.isDeleted) {
      const deleted = this.ownerDocument.createElement('span');
      deleted.className = 'deleted';
      deleted.textContent = 'Удалённый вопрос';
      meta.append(' · ', deleted);
    }

    slide.append(meta);
    slide.append(createPrompt(this.ownerDocument, question.prompt, { lineNumbers: true }));
    if (question.image) {
      const image = this.ownerDocument.createElement('img');
      image.className = 'prompt-image';
      image.alt = '';
      image.width = question.image.width;
      image.height = question.image.height;
      image.src = this.#imageUrl(question.image.id);
      slide.append(image);
    }

    slide.append(this.#renderStats(question));
    slide.append(this.#renderDistribution(question));
    slide.append(this.#renderNav());
    return slide;
  }

  #renderStats(question: ReviewQuestion): HTMLElement {
    const stats = this.ownerDocument.createElement('p');
    stats.className = 'stats';
    stats.append(
      stat(this.ownerDocument, 'Верно ', question.correctCount),
      stat(this.ownerDocument, 'Неверно ', question.wrongCount),
      stat(this.ownerDocument, 'Без ответа ', question.skippedCount),
    );
    const percent = this.ownerDocument.createElement('span');
    const value = this.ownerDocument.createElement('strong');
    value.textContent = `${question.correctPercent}%`;
    percent.append(value, ' верно');
    stats.append(percent);
    return stats;
  }

  #renderDistribution(question: ReviewQuestion): HTMLElement {
    const bars = this.ownerDocument.createElement('div');
    bars.className = 'bars';
    if (question.choices && question.choices.length > 0) {
      for (const choice of question.choices) {
        const row = this.#barRow(choice.text, choice.count, choice.percent, {
          correct: choice.isCorrect,
          rich: true,
        });
        bars.append(row);
      }
    } else if (question.openText) {
      if (this.#reveal) {
        const accepted = this.ownerDocument.createElement('p');
        accepted.className = 'accepted';
        accepted.textContent = `Верный ответ: ${question.openText.acceptedAnswer}`;
        bars.append(accepted);
      }

      for (const item of question.openText.wrongAnswers) {
        bars.append(
          this.#barRow(`«${item.text}»`, item.count, percent(item.count, question.seenCount)),
        );
      }

      if (question.openText.otherWrongCount > 0) {
        bars.append(
          this.#barRow(
            'Другие ответы',
            question.openText.otherWrongCount,
            percent(question.openText.otherWrongCount, question.seenCount),
          ),
        );
      }
    } else if (question.matching) {
      for (const term of question.matching.terms) {
        const group = this.ownerDocument.createElement('div');
        group.className = 'matching-group';
        const label = this.#reveal ? `${term.term} → ${term.expectedMatch}` : term.term;
        group.append(
          this.#barRow(label, term.correctCount, percent(term.correctCount, question.seenCount), {
            correct: true,
            countText: `${term.correctCount} верно · ${term.wrongCount} неверно`,
          }),
        );
        if (this.#reveal) {
          for (const wrong of term.wrongMatches) {
            const row = this.#barRow(
              `«${wrong.text}»`,
              wrong.count,
              percent(wrong.count, question.seenCount),
              { correct: false },
            );
            row.classList.add('is-subrow');
            group.append(row);
          }
        }

        bars.append(group);
      }
    } else if (question.order) {
      if (this.#reveal) {
        const correct = this.ownerDocument.createElement('p');
        correct.className = 'correct-seq';
        correct.textContent = `Верный порядок: ${question.order.correctSequence.join(' → ')}`;
        bars.append(correct);
      }

      for (const item of question.order.wrongSequences) {
        bars.append(
          this.#barRow(
            item.sequence.join(' → '),
            item.count,
            percent(item.count, question.seenCount),
          ),
        );
      }
    }

    if (question.skippedCount > 0) {
      bars.append(
        this.#barRow(
          'Без ответа',
          question.skippedCount,
          percent(question.skippedCount, question.seenCount),
          {
            skip: true,
          },
        ),
      );
    }

    return bars;
  }

  #barRow(
    label: string,
    count: number,
    percentValue: number,
    options?: { correct?: boolean; skip?: boolean; rich?: boolean; countText?: string },
  ): HTMLElement {
    const row = this.ownerDocument.createElement('div');
    row.className = 'bar-row';
    if (this.#reveal && options?.correct) {
      row.classList.add('is-correct');
    } else if (this.#reveal && options?.correct === false && !options.skip) {
      row.classList.add('is-wrong');
    }

    if (options?.skip) {
      row.classList.add('is-skip');
    }

    const caption = this.ownerDocument.createElement('div');
    caption.className = 'bar-label';
    if (options?.rich) {
      appendChoiceText(this.ownerDocument, caption, label);
    } else {
      caption.textContent = label;
    }

    const track = this.ownerDocument.createElement('div');
    track.className = 'bar-track';
    const fill = this.ownerDocument.createElement('div');
    fill.className = 'bar-fill';
    fill.style.width = `${Math.max(0, Math.min(100, percentValue))}%`;
    track.append(fill);
    const value = this.ownerDocument.createElement('div');
    value.className = 'bar-count';
    value.textContent = options?.countText ?? `${count} · ${percentValue}%`;
    row.append(caption, track, value);
    return row;
  }

  #renderNav(): HTMLElement {
    const nav = this.ownerDocument.createElement('div');
    nav.className = 'nav';
    const previous = this.ownerDocument.createElement('button');
    previous.type = 'button';
    previous.textContent = 'Назад';
    previous.disabled = this.#index <= 0;
    previous.addEventListener('click', () => this.#move(-1));
    const next = this.ownerDocument.createElement('button');
    next.type = 'button';
    next.textContent = 'Далее';
    next.disabled = this.#index >= this.#questions.length - 1;
    next.addEventListener('click', () => this.#move(1));
    const reveal = this.ownerDocument.createElement('button');
    reveal.type = 'button';
    reveal.className = 'primary';
    reveal.textContent = this.#reveal ? 'Скрыть верный ответ' : 'Показать верный ответ';
    reveal.addEventListener('click', () => this.#toggleReveal());
    nav.append(previous, next, reveal);
    return nav;
  }

  #toolButton(label: string, onClick: () => void): HTMLButtonElement {
    const button = this.ownerDocument.createElement('button');
    button.type = 'button';
    button.className = 'tool';
    button.textContent = label;
    button.addEventListener('click', onClick);
    return button;
  }

  #fullscreenToolButton(): HTMLButtonElement {
    const button = this.#toolButton(this.#fullscreenLabel(), () => {
      void this.#toggleFullscreen();
    });
    this.#fullscreenButton = button;
    return button;
  }

  #pressedButton(label: string, pressed: boolean, onClick: () => void): HTMLButtonElement {
    const button = this.ownerDocument.createElement('button');
    button.type = 'button';
    button.textContent = label;
    button.setAttribute('aria-pressed', pressed ? 'true' : 'false');
    button.addEventListener('click', onClick);
    return button;
  }

  #imageUrl(imageId: string): string {
    const src = (this.getAttribute('src') ?? '').replace(/\/$/, '');
    const token = this.getAttribute('token') ?? '';
    const url = `${src}/images/${encodeURIComponent(imageId)}`;
    return token ? `${url}?token=${encodeURIComponent(token)}` : url;
  }

  #adoptStyles(): void {
    const style = this.ownerDocument.createElement('style');
    style.textContent = promptStyles + reviewStyles;
    this.#shadow.append(style);
  }
}

export function defineQuizReviewElement(): void {
  if (!customElements.get(REVIEW_TAG)) {
    customElements.define(REVIEW_TAG, StepindevQuizReviewElement);
  }
}

function percent(count: number, total: number): number {
  return total <= 0 ? 0 : Math.round((100 * count) / total);
}

function stat(document: Document, label: string, count: number): HTMLElement {
  const item = document.createElement('span');
  const value = document.createElement('strong');
  value.textContent = String(count);
  item.append(label, value);
  return item;
}
