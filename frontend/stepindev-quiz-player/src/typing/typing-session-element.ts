import { TYPING_SESSION_TAG, TYPING_TAG } from '../constants';
import {
  clearGate,
  ensureHostBaseStyles,
  renderGateMessage,
  renderNameForm,
} from '../session/gate-render';
import { quizCodeFromSrc, sessionSubmittedStorageKey, withAttemptId } from '../session-source';
import { storageGet, storageRemove, storageSet } from '../storage';
import { parseTypingTextDocument, type StudentTypingTextDocument } from './typing-document';
import type { StepindevTypingElement } from './typing-element';

const ALREADY_SUBMITTED_MESSAGE =
  'Вы уже отправили результат по этой попытке. Чтобы пройти ещё раз, откройте текст в новой вкладке.';

const NAME_FORM_HINT = 'Укажите фамилию и имя. Отсчёт времени начнётся с первого нажатия клавиши.';

type TypingTakingJson = {
  practice?: boolean;
  allowHints?: boolean;
};

type ApiErrorJson = {
  error?: string;
  issues?: unknown;
  attemptId?: string;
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
    try {
      const response = await fetch(`${baseSrc}/attempts`, {
        method: 'POST',
        credentials: 'same-origin',
        headers: {
          Accept: 'application/json',
          'Content-Type': 'application/json',
        },
        body: JSON.stringify({ fullName }),
      });
      const body = (await response.json().catch(() => ({}))) as ApiErrorJson;
      if (bootId !== this.#bootId) {
        return;
      }

      if (!response.ok) {
        const message = body.error || `Не удалось начать попытку (${response.status}).`;
        this.#showNameForm(
          bootId,
          baseSrc,
          attemptKey,
          fullNameKey,
          submittedKey,
          message,
          fullName,
        );
        return;
      }

      const attemptId = body.attemptId;
      if (!attemptId) {
        this.#showNameForm(
          bootId,
          baseSrc,
          attemptKey,
          fullNameKey,
          submittedKey,
          'Не удалось начать попытку.',
          fullName,
        );
        return;
      }

      storageSet(attemptKey, attemptId);
      storageSet(fullNameKey, fullName);
      storageRemove(submittedKey);

      await this.#startWithAttempt(
        bootId,
        baseSrc,
        attemptKey,
        fullNameKey,
        submittedKey,
        attemptId,
      );
    } catch {
      if (bootId !== this.#bootId) {
        return;
      }

      this.#showNameForm(
        bootId,
        baseSrc,
        attemptKey,
        fullNameKey,
        submittedKey,
        'Не удалось начать попытку.',
        fullName,
      );
    }
  }

  async #startWithAttempt(
    bootId: number,
    baseSrc: string,
    attemptKey: string,
    fullNameKey: string,
    submittedKey: string,
    attemptId: string,
  ): Promise<void> {
    try {
      const response = await fetch(withAttemptId(baseSrc, attemptId), {
        credentials: 'same-origin',
        headers: { Accept: 'application/json' },
      });
      if (bootId !== this.#bootId) {
        return;
      }

      if (response.status === 409) {
        storageSet(submittedKey, '1');
        renderGateMessage(this.#shadow, ALREADY_SUBMITTED_MESSAGE, false);
        return;
      }

      if (response.ok) {
        const doc = parseTypingTextDocument((await response.json()) as unknown);
        if (bootId !== this.#bootId) {
          return;
        }

        this.#mountControl(doc, {
          baseSrc,
          attemptId,
          fullName: storageGet(fullNameKey),
          submittedStorageKey: submittedKey,
        });
        return;
      }

      const body = (await response.json().catch(() => ({}))) as ApiErrorJson;
      if (bootId !== this.#bootId) {
        return;
      }

      if (Array.isArray(body.issues)) {
        renderGateMessage(this.#shadow, body.error || 'Текст не готов к прохождению.', true);
        return;
      }

      if (response.status === 404) {
        renderGateMessage(this.#shadow, body.error || 'Текст не найден.', true);
        return;
      }

      // Attempt deleted by teacher: lock finished tabs; recover open ones.
      storageRemove(attemptKey);
      if (storageGet(submittedKey) === '1') {
        renderGateMessage(this.#shadow, ALREADY_SUBMITTED_MESSAGE, false);
        return;
      }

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
        body.error || 'Не удалось продолжить попытку. Укажите ФИО снова.',
        null,
      );
    } catch {
      if (bootId !== this.#bootId) {
        return;
      }

      renderGateMessage(this.#shadow, 'Не удалось открыть текст.', true);
    }
  }

  #mountPractice(baseSrc: string): void {
    clearGate(this.#shadow);
    this.#shadow.append(document.createElement('slot'));
    this.#clearLightDom();
    const typing = document.createElement(TYPING_TAG);
    typing.setAttribute('src', baseSrc);
    this.append(typing);
  }

  #mountControl(doc: StudentTypingTextDocument, session: TypingControlSession): void {
    clearGate(this.#shadow);
    this.#shadow.append(document.createElement('slot'));
    this.#clearLightDom();
    const typing = document.createElement(TYPING_TAG) as StepindevTypingElement;
    this.append(typing);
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
