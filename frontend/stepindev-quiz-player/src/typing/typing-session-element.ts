import { TYPING_SESSION_TAG, TYPING_TAG } from '../constants';
import {
  clearGate,
  ensureHostBaseStyles,
  mountSlottedElement,
  postCreateAttempt,
  probeAttemptDocument,
  renderGateMessage,
  renderNameForm,
} from '../session/gate-render';
import { quizCodeFromSrc, sessionSubmittedStorageKey } from '../session-source';
import { storageGet, storageRemove, storageSet } from '../storage';
import { parseTypingTextDocument, type StudentTypingTextDocument } from './typing-document';
import { defineTypingElement, type StepindevTypingElement } from './typing-element';

const ALREADY_SUBMITTED_MESSAGE =
  'Вы уже отправили результат по этой попытке. Чтобы пройти ещё раз, откройте текст в новой вкладке.';

const NAME_FORM_HINT = 'Укажите фамилию и имя. Отсчёт времени начнётся с первого нажатия клавиши.';

const TYPING_PROBE_COPY = {
  notReady: 'Текст не готов к прохождению.',
  notFound: 'Текст не найден.',
  loadFailed: 'Не удалось открыть текст.',
};

type TypingTakingJson = {
  practice?: boolean;
};

export interface TypingControlSession {
  baseSrc: string;
  attemptId: string;
  fullName: string | null;
  submittedStorageKey: string;
}

export class StepindevTypingSessionElement extends HTMLElement {
  static readonly observedAttributes = ['src'];

  readonly #shadow: ShadowRoot;
  #syncedSrc: string | null | undefined;
  #bootId = 0;

  constructor() {
    super();
    this.#shadow = this.attachShadow({ mode: 'open' });
    ensureHostBaseStyles(this.#shadow);
  }

  connectedCallback(): void {
    this.#syncFromAttributes();
  }

  disconnectedCallback(): void {
    this.#bootId += 1;
    this.#syncedSrc = undefined;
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
    this.#clearLightDom();
    clearGate(this.#shadow);
    if (!src) {
      return;
    }

    const baseSrc = src.split('?')[0]!.replace(/\/$/, '');
    const code = quizCodeFromSrc(baseSrc);
    if (!code) {
      renderGateMessage(this.#shadow, 'Не удалось открыть текст.', true);
      return;
    }

    const attemptKey = `stepindev.typing.attempt:${code}`;
    const fullNameKey = `stepindev.typing.fullName:${code}`;
    const submittedKey = sessionSubmittedStorageKey(`typing:${code}`);
    renderGateMessage(this.#shadow, 'Загрузка…', false);

    try {
      const response = await fetch(`${baseSrc}/taking`, {
        credentials: 'same-origin',
        headers: { Accept: 'application/json' },
      });
      if (bootId !== this.#bootId) {
        return;
      }

      if (!response.ok) {
        throw new Error('taking');
      }

      const taking = (await response.json()) as TypingTakingJson;
      if (bootId !== this.#bootId) {
        return;
      }

      if (taking?.practice) {
        storageRemove(attemptKey);
        storageRemove(fullNameKey);
        storageRemove(submittedKey);
        this.#mountPractice(baseSrc);
        return;
      }

      if (storageGet(submittedKey) === '1') {
        renderGateMessage(this.#shadow, ALREADY_SUBMITTED_MESSAGE, false);
        return;
      }

      const existingAttempt = storageGet(attemptKey);
      if (existingAttempt) {
        await this.#startWithAttempt(
          bootId,
          baseSrc,
          attemptKey,
          fullNameKey,
          submittedKey,
          existingAttempt,
          storageGet(fullNameKey),
          true,
        );
        return;
      }

      this.#showNameForm(bootId, baseSrc, attemptKey, fullNameKey, submittedKey, null, null);
    } catch {
      if (bootId !== this.#bootId) {
        return;
      }

      renderGateMessage(this.#shadow, 'Не удалось открыть текст.', true);
    }
  }

  #showNameForm(
    bootId: number,
    baseSrc: string,
    attemptKey: string,
    fullNameKey: string,
    submittedKey: string,
    errorText: string | null,
    initialFullName: string | null,
  ): void {
    if (bootId !== this.#bootId) {
      return;
    }

    this.#clearLightDom();
    renderNameForm(
      this.#shadow,
      errorText,
      (fullName) => {
        void this.#createAttempt(bootId, baseSrc, attemptKey, fullNameKey, submittedKey, fullName);
      },
      initialFullName,
      NAME_FORM_HINT,
    );
  }

  async #createAttempt(
    bootId: number,
    baseSrc: string,
    attemptKey: string,
    fullNameKey: string,
    submittedKey: string,
    fullName: string,
  ): Promise<void> {
    const outcome = await postCreateAttempt(baseSrc, fullName);
    if (bootId !== this.#bootId) {
      return;
    }

    if (!outcome.ok) {
      this.#showNameForm(
        bootId,
        baseSrc,
        attemptKey,
        fullNameKey,
        submittedKey,
        outcome.message,
        fullName,
      );
      return;
    }

    storageSet(attemptKey, outcome.attemptId);
    storageSet(fullNameKey, fullName);
    storageRemove(submittedKey);

    await this.#startWithAttempt(
      bootId,
      baseSrc,
      attemptKey,
      fullNameKey,
      submittedKey,
      outcome.attemptId,
      fullName,
      false,
    );
  }

  async #startWithAttempt(
    bootId: number,
    baseSrc: string,
    attemptKey: string,
    fullNameKey: string,
    submittedKey: string,
    attemptId: string,
    knownFullName: string | null,
    allowRecover: boolean,
  ): Promise<void> {
    const outcome = await probeAttemptDocument(baseSrc, attemptId, TYPING_PROBE_COPY);
    if (bootId !== this.#bootId) {
      return;
    }

    if (outcome.kind === 'conflict') {
      storageSet(submittedKey, '1');
      renderGateMessage(this.#shadow, ALREADY_SUBMITTED_MESSAGE, false);
      return;
    }

    if (outcome.kind === 'ok') {
      try {
        const doc = parseTypingTextDocument((await outcome.response.json()) as unknown);
        if (bootId !== this.#bootId) {
          return;
        }

        this.#mountControl(doc, {
          baseSrc,
          attemptId,
          fullName: knownFullName ?? storageGet(fullNameKey),
          submittedStorageKey: submittedKey,
        });
      } catch {
        if (bootId !== this.#bootId) {
          return;
        }

        renderGateMessage(this.#shadow, TYPING_PROBE_COPY.loadFailed, true);
      }
      return;
    }

    if (outcome.kind === 'error') {
      renderGateMessage(this.#shadow, outcome.message, true);
      return;
    }

    if (!allowRecover) {
      renderGateMessage(this.#shadow, outcome.message || TYPING_PROBE_COPY.loadFailed, true);
      return;
    }

    // Attempt deleted by teacher: recover open tabs once using stored fullName.
    storageRemove(attemptKey);
    const fullName = storageGet(fullNameKey);
    if (fullName) {
      await this.#createAttempt(bootId, baseSrc, attemptKey, fullNameKey, submittedKey, fullName);
      return;
    }

    this.#showNameForm(
      bootId,
      baseSrc,
      attemptKey,
      fullNameKey,
      submittedKey,
      outcome.message || 'Не удалось продолжить попытку. Укажите ФИО снова.',
      null,
    );
  }

  #mountPractice(baseSrc: string): void {
    const typing = document.createElement(TYPING_TAG);
    typing.setAttribute('src', baseSrc);
    mountSlottedElement(this.#shadow, this, typing);
  }

  #mountControl(doc: StudentTypingTextDocument, session: TypingControlSession): void {
    defineTypingElement();
    const typing = document.createElement(TYPING_TAG) as StepindevTypingElement;
    mountSlottedElement(this.#shadow, this, typing);
    typing.loadControlSession(doc, session);
  }

  #clearLightDom(): void {
    this.replaceChildren();
  }
}

export function defineTypingSessionElement(): void {
  if (!customElements.get(TYPING_SESSION_TAG)) {
    customElements.define(TYPING_SESSION_TAG, StepindevTypingSessionElement);
  }
}
