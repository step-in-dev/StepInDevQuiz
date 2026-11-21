import {
  PLAYER_HEIGHT_MESSAGE_TYPE,
  PLAYER_TAG,
  TEST_DOCUMENT_PLACEHOLDER,
  TEST_DOCUMENT_SCRIPT_ID,
} from '../constants';
import type { Question, TestDocument } from '../document';
import {
  embeddedSessionSource,
  httpSessionSource,
  quizCodeFromSrc,
  type SessionSource,
  sessionSubmittedStorageKey,
} from '../session-source';
import { emptyMatchingChoiceId, toSubmission } from './answers';
import {
  answersStorageKey,
  attemptStorageKey,
  clearStartedAt,
  fullNameStorageKey,
  isPermutation,
  positionStorageKey,
  resolvePresentation,
  resolveStartedAt,
  submittedStorageKey,
} from './order';
import { createProgressSync, type ProgressSync } from './progress-sync';
import {
  type AnswerMap,
  type AnswerValue,
  type RenderPlayerHandle,
  renderError,
  renderPlayer,
} from './render';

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
        },
        submitUrl,
        presentation,
        attemptId,
        alreadySubmitted,
        onBeforeSubmit: () => {
          this.#progressSync?.stop();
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
      notifyEmbedHeight(this);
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

  if (!json || json.includes(TEST_DOCUMENT_PLACEHOLDER)) {
    throw new Error('Тест недоступен.');
  }

  return embeddedSessionSource(json);
}

function resolveAttemptId(element: StepindevPlayerElement, document: TestDocument): string | null {
  const src = element.getAttribute('src');
  const fromAttribute = element.getAttribute('attempt-id');
  if (fromAttribute && fromAttribute.length > 0) {
    const previous = readAttemptId(document);
    if (previous !== fromAttribute) {
      // New attempt (or first tracked attempt after an untracked run): clear submitted
      // so Закончить тест works again, but keep answers + order so the student does not lose progress.
      clearSubmitted(document, src);
      clearStartedAt(document);
    }

    writeAttemptId(document, fromAttribute);
    return fromAttribute;
  }

  // Untracked mount: never reuse a prior tracked attempt from sessionStorage.
  const previous = readAttemptId(document);
  if (previous !== null) {
    clearAttemptId(document);
    clearSubmitted(document, src);
    clearStartedAt(document);
  }

  return null;
}

function resolveFullName(element: StepindevPlayerElement, document: TestDocument): string | null {
  const fromAttribute = element.getAttribute('full-name');
  if (fromAttribute && fromAttribute.length > 0) {
    writeFullName(document, fromAttribute);
    return fromAttribute;
  }

  // Incomplete direct embeds may set attempt-id without full-name; restore stored FIO.
  const attemptId = element.getAttribute('attempt-id');
  if (attemptId && attemptId.length > 0) {
    return readFullName(document);
  }

  clearFullName(document);
  return null;
}

function readAttemptId(document: TestDocument): string | null {
  try {
    const storage = sessionStore();
    return storage?.getItem(attemptStorageKey(document)) ?? null;
  } catch {
    return null;
  }
}

function writeAttemptId(document: TestDocument, attemptId: string): void {
  try {
    sessionStore()?.setItem(attemptStorageKey(document), attemptId);
  } catch {
    // file:// storage can be unavailable.
  }
}

function clearAttemptId(document: TestDocument): void {
  try {
    sessionStore()?.removeItem(attemptStorageKey(document));
  } catch {
    // file:// storage can be unavailable.
  }
}

function readFullName(document: TestDocument): string | null {
  try {
    return sessionStore()?.getItem(fullNameStorageKey(document)) ?? null;
  } catch {
    return null;
  }
}

function writeFullName(document: TestDocument, fullName: string): void {
  try {
    sessionStore()?.setItem(fullNameStorageKey(document), fullName);
  } catch {
    // file:// storage can be unavailable.
  }
}

function clearFullName(document: TestDocument): void {
  try {
    sessionStore()?.removeItem(fullNameStorageKey(document));
  } catch {
    // file:// storage can be unavailable.
  }
}

function readSubmitted(document: TestDocument): boolean {
  try {
    return sessionStore()?.getItem(submittedStorageKey(document)) === '1';
  } catch {
    return false;
  }
}

function writeSubmitted(document: TestDocument, src: string | null): void {
  try {
    const storage = sessionStore();
    if (!storage) {
      return;
    }

    storage.setItem(submittedStorageKey(document), '1');
    const code = src ? quizCodeFromSrc(src.split('?')[0]!.replace(/\/$/, '')) : null;
    if (code) {
      storage.setItem(sessionSubmittedStorageKey(code), '1');
    }
  } catch {
    // file:// storage can be unavailable.
  }
}

function clearSubmitted(document: TestDocument, src: string | null): void {
  try {
    const storage = sessionStore();
    if (!storage) {
      return;
    }

    storage.removeItem(submittedStorageKey(document));
    const code = src ? quizCodeFromSrc(src.split('?')[0]!.replace(/\/$/, '')) : null;
    if (code) {
      storage.removeItem(sessionSubmittedStorageKey(code));
    }
  } catch {
    // file:// storage can be unavailable.
  }
}

function readStoredPosition(document: TestDocument): string | null {
  try {
    return sessionStore()?.getItem(positionStorageKey(document)) ?? null;
  } catch {
    return null;
  }
}

function writeStoredPosition(document: TestDocument, questionId: string): void {
  try {
    sessionStore()?.setItem(positionStorageKey(document), questionId);
  } catch {
    // file:// storage can be unavailable.
  }
}

function readStoredAnswers(key: string, document: TestDocument): AnswerMap {
  try {
    const storage = sessionStore();
    if (!storage) {
      return {};
    }

    const raw = storage.getItem(key);
    if (!raw) {
      return {};
    }

    const parsed = JSON.parse(raw) as unknown;
    if (typeof parsed !== 'object' || parsed === null || Array.isArray(parsed)) {
      return {};
    }

    const answers: AnswerMap = {};
    for (const question of document.questions) {
      const restored = restoreAnswer(question, (parsed as Record<string, unknown>)[question.id]);
      if (restored !== undefined) {
        answers[question.id] = restored;
      }
    }

    return answers;
  } catch {
    return {};
  }
}

function writeStoredAnswers(key: string, document: TestDocument, answers: AnswerMap): void {
  try {
    const storage = sessionStore();
    if (!storage) {
      return;
    }

    const payload: Record<string, { type: string; value: AnswerValue }> = {};
    for (const question of document.questions) {
      const value = answers[question.id];
      if (value === undefined) {
        continue;
      }

      payload[question.id] = { type: question.type, value };
    }

    storage.setItem(key, JSON.stringify(payload));
  } catch {
    // file:// storage can be unavailable; taking the test still works in memory.
  }
}

function sessionStore(): Storage | null {
  try {
    return sessionStorage;
  } catch {
    return null;
  }
}

const guidPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

function restoreAnswer(question: Question, stored: unknown): AnswerValue | undefined {
  const entry = normalizeStoredEntry(stored);
  if (entry === undefined) {
    return undefined;
  }

  if (entry.type !== undefined && entry.type !== question.type) {
    return undefined;
  }

  if (question.type === 'open-text') {
    if (typeof entry.value !== 'string' || entry.value.length === 0) {
      return undefined;
    }

    // Legacy choice ids were stored as a bare string under the same question id.
    if (entry.type === undefined && guidPattern.test(entry.value)) {
      return undefined;
    }

    return entry.value;
  }

  if (question.type === 'order') {
    const selected = Array.isArray(entry.value) ? entry.value : undefined;
    if (
      !selected ||
      !isPermutation(
        question.choices.map((choice) => choice.id),
        selected,
      )
    ) {
      return undefined;
    }

    return selected;
  }

  if (question.type === 'matching') {
    return restoreMatchingAnswer(question, entry.value);
  }

  const choiceIds = new Set(question.choices.map((choice) => choice.id));
  const selected = Array.isArray(entry.value) ? entry.value : [entry.value];
  const valid = selected.filter((id) => typeof id === 'string' && choiceIds.has(id));
  if (valid.length === 0) {
    return undefined;
  }

  return question.type === 'multiple-choice' ? valid : valid[0]!;
}

function restoreMatchingAnswer(question: Question, value: AnswerValue): AnswerValue | undefined {
  if (!Array.isArray(value) || value.length !== question.terms.length) {
    return undefined;
  }

  const choiceIds = new Set(question.choices.map((choice) => choice.id));
  const seen = new Set<string>();
  for (const id of value) {
    if (typeof id !== 'string') {
      return undefined;
    }

    if (id.length === 0 || id === emptyMatchingChoiceId) {
      continue;
    }

    if (!choiceIds.has(id) || seen.has(id)) {
      return undefined;
    }

    seen.add(id);
  }

  if (seen.size === 0) {
    return undefined;
  }

  return value;
}

function normalizeStoredEntry(stored: unknown): { type?: string; value: AnswerValue } | undefined {
  if (typeof stored === 'string') {
    return { value: stored };
  }

  if (Array.isArray(stored) && stored.every((item) => typeof item === 'string')) {
    return { value: stored };
  }

  if (typeof stored === 'object' && stored !== null && !Array.isArray(stored)) {
    const record = stored as Record<string, unknown>;
    const type = typeof record.type === 'string' ? record.type : undefined;
    if (typeof record.value === 'string') {
      return { type, value: record.value };
    }

    if (Array.isArray(record.value) && record.value.every((item) => typeof item === 'string')) {
      return { type, value: record.value };
    }
  }

  return undefined;
}

function notifyEmbedHeight(element: StepindevPlayerElement): void {
  if (window.parent === window) {
    return;
  }

  const send = (): void => {
    window.parent.postMessage(
      {
        type: PLAYER_HEIGHT_MESSAGE_TYPE,
        height: Math.ceil(element.getBoundingClientRect().height),
      },
      '*',
    );
  };

  send();
  new ResizeObserver(send).observe(element);
}
