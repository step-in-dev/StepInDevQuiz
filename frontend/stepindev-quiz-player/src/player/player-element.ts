import { PLAYER_TAG, TEST_DOCUMENT_SCRIPT_ID } from '../constants';
import { embeddedSessionSource, httpSessionSource, type SessionSource } from '../session-source';
import { toSubmission } from './answers';
import { answersStorageKey, resolvePresentation, resolveStartedAt } from './order';
import {
  readStoredAnswers,
  readStoredPosition,
  readSubmitted,
  resolveAttemptId,
  resolveFullName,
  writeStoredAnswers,
  writeStoredPosition,
  writeSubmitted,
} from './player-storage';
import { createProgressSync, type ProgressSync } from './progress-sync';
import { type RenderPlayerHandle, renderError, renderPlayer } from './render';

export class StepindevPlayerElement extends HTMLElement {
  static readonly observedAttributes = ['src', 'attempt-id', 'full-name'];

  readonly #shadow: ShadowRoot;
  #syncedSrc: string | null | undefined;
  #syncedAttemptId: string | null | undefined;
  #syncedFullName: string | null | undefined;
  #bootId = 0;
  #renderHandle: RenderPlayerHandle | null = null;
  #progressSync: ProgressSync | null = null;

  constructor() {
    super();
    this.#shadow = this.attachShadow({ mode: 'open' });
  }

  connectedCallback(): void {
    this.#syncFromAttributes();
  }

  disconnectedCallback(): void {
    this.#disposeRender();
  }

  attributeChangedCallback(name: string, oldValue: string | null, newValue: string | null): void {
    if (
      (name === 'src' || name === 'attempt-id' || name === 'full-name') &&
      oldValue !== newValue &&
      this.isConnected
    ) {
      this.#syncFromAttributes();
    }
  }

  #disposeRender(): void {
    this.#progressSync?.dispose();
    this.#progressSync = null;
    this.#renderHandle?.dispose();
    this.#renderHandle = null;
  }

  #syncFromAttributes(): void {
    const src = this.getAttribute('src');
    const attemptId = this.getAttribute('attempt-id');
    const fullName = this.getAttribute('full-name');
    if (
      src === this.#syncedSrc &&
      attemptId === this.#syncedAttemptId &&
      fullName === this.#syncedFullName
    ) {
      return;
    }

    this.#syncedSrc = src;
    this.#syncedAttemptId = attemptId;
    this.#syncedFullName = fullName;
    void this.#boot();
  }

  async #boot(): Promise<void> {
    const bootId = ++this.#bootId;
    this.#disposeRender();
    try {
      const document = await resolveSessionSource(this).load();
      if (bootId !== this.#bootId) {
        return;
      }

      const attemptId = resolveAttemptId(this, document);
      const fullName = resolveFullName(this, document);
      const storageKey = answersStorageKey(document);
      const answers = readStoredAnswers(storageKey, document);
      const presentation = resolvePresentation(document);
      const initialQuestionId = readStoredPosition(document);
      const src = this.getAttribute('src');
      const srcBase = src ? src.split('?')[0]!.replace(/\/$/, '') : null;
      const submitUrl = srcBase ? `${srcBase}/submit` : null;
      const alreadySubmitted = document.practice === true ? false : readSubmitted(document);
      const startedAt = resolveStartedAt(document, alreadySubmitted);
      let latestAnswers = answers;
      const resolveQuestionNumber = (questionId: string | null): number => {
        const index = questionId ? presentation.questionIds.indexOf(questionId) : -1;
        return index >= 0 ? index + 1 : 1;
      };
      let latestQuestionNumber = resolveQuestionNumber(initialQuestionId);
      let positionInitialized = false;
      this.#progressSync =
        srcBase && attemptId && document.practice !== true && !alreadySubmitted
          ? createProgressSync({
              url: `${srcBase}/progress`,
              getBody: () =>
                toSubmission(
                  document,
                  latestAnswers,
                  attemptId,
                  fullName,
                  this.#renderHandle?.getFocusLossCount() ?? 0,
                  latestQuestionNumber,
                ),
            })
          : null;
      this.#renderHandle = renderPlayer(this.#shadow, document, {
        answers,
        onAnswersChange: (next) => {
          latestAnswers = next;
          writeStoredAnswers(storageKey, document, next);
          this.#progressSync?.schedule();
        },
        initialQuestionId,
        onPositionChange: (questionId) => {
          writeStoredPosition(document, questionId);
          const nextQuestionNumber = resolveQuestionNumber(questionId);
          const changed = nextQuestionNumber !== latestQuestionNumber;
          latestQuestionNumber = nextQuestionNumber;
          if (positionInitialized && changed) {
            this.#progressSync?.schedule();
          }
          positionInitialized = true;
        },
        submitUrl,
        presentation,
        attemptId,
        alreadySubmitted,
        onBeforeSubmit: () => {
          this.#progressSync?.stop();
          return latestQuestionNumber;
        },
        onFocusLoss: () => {
          this.#progressSync?.schedule();
        },
        onSubmitted: () => {
          this.#progressSync?.stop();
          writeSubmitted(document, src);
        },
        fullName,
        startedAt,
      });
    } catch (error) {
      if (bootId !== this.#bootId) {
        return;
      }

      const message = error instanceof Error ? error.message : 'Не удалось загрузить тест.';
      renderError(this.#shadow, message);
    }
  }
}

export function definePlayerElement(): void {
  if (!customElements.get(PLAYER_TAG)) {
    customElements.define(PLAYER_TAG, StepindevPlayerElement);
  }
}

function resolveSessionSource(element: StepindevPlayerElement): SessionSource {
  const src = element.getAttribute('src');
  if (src) {
    return httpSessionSource(src, element.getAttribute('attempt-id'));
  }

  const json =
    element.ownerDocument.getElementById(TEST_DOCUMENT_SCRIPT_ID)?.textContent ??
    element.querySelector('script[type="application/json"]')?.textContent;

  if (!json) {
    throw new Error('Тест недоступен.');
  }

  return embeddedSessionSource(json);
}
