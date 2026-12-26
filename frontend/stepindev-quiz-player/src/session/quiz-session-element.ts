import { PLAYER_TAG, SESSION_TAG } from '../constants';
import { quizCodeFromSrc, sessionSubmittedStorageKey, withAttemptId } from '../session-source';
import { storageGet, storageRemove, storageSet } from '../storage';
import {
  clearGate,
  ensureHostBaseStyles,
  postCreateAttempt,
  renderGateMessage,
  renderNameForm,
} from './gate-render';

/** Session gate only — attempt state is per-tab (sessionStorage). */
const ALREADY_SUBMITTED_GATE_MESSAGE =
  'Вы уже отправили ответы по этой попытке. Чтобы пройти тест ещё раз, откройте его в новой вкладке.';

type JsonBody = {
  error?: string;
  issues?: unknown;
  collectStudentInfo?: boolean;
  practice?: boolean;
};

export class StepindevQuizSessionElement extends HTMLElement {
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
      renderGateMessage(this.#shadow, 'Не удалось открыть тест.', true);
      return;
    }

    const attemptKey = `stepindev.attempt:${code}`;
    const fullNameKey = `stepindev.fullName:${code}`;
    renderGateMessage(this.#shadow, 'Загрузка…', false);

    try {
      const takingResponse = await fetch(`${baseSrc}/taking`, {
        credentials: 'same-origin',
        headers: { Accept: 'application/json' },
      });
      if (bootId !== this.#bootId) {
        return;
      }

      if (!takingResponse.ok) {
        throw new Error('taking');
      }

      const taking = (await takingResponse.json()) as JsonBody;
      if (bootId !== this.#bootId) {
        return;
      }

      const submittedKey = sessionSubmittedStorageKey(code);
      if (taking?.practice || !taking?.collectStudentInfo) {
        if (taking?.practice) {
          storageRemove(attemptKey);
          storageRemove(submittedKey);
          storageRemove(fullNameKey);
          this.#mountPlayer(baseSrc, null, null);
          return;
        }

        // Leftover tracked attempt (collection turned off mid-tab) or a prior untracked
        // submit in this tab: lock — retake requires a new tab.
        if (storageGet(attemptKey) || storageGet(submittedKey) === '1') {
          renderGateMessage(this.#shadow, ALREADY_SUBMITTED_GATE_MESSAGE, false);
          return;
        }

        this.#mountPlayer(baseSrc, null, null);
        return;
      }

      const existing = storageGet(attemptKey);
      if (existing) {
        await this.#startWithAttempt(
          bootId,
          baseSrc,
          attemptKey,
          fullNameKey,
          submittedKey,
          existing,
        );
        return;
      }

      this.#showNameForm(bootId, baseSrc, attemptKey, fullNameKey, null, null);
    } catch {
      if (bootId !== this.#bootId) {
        return;
      }

      renderGateMessage(this.#shadow, 'Не удалось открыть тест.', true);
    }
  }

  #showNameForm(
    bootId: number,
    baseSrc: string,
    attemptKey: string,
    fullNameKey: string,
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
        void this.#createAttempt(bootId, baseSrc, attemptKey, fullNameKey, fullName);
      },
      initialFullName,
    );
  }

  async #createAttempt(
    bootId: number,
    baseSrc: string,
    attemptKey: string,
    fullNameKey: string,
    fullName: string,
  ): Promise<void> {
    const outcome = await postCreateAttempt(baseSrc, fullName);
    if (bootId !== this.#bootId) {
      return;
    }

    if (!outcome.ok) {
      this.#showNameForm(bootId, baseSrc, attemptKey, fullNameKey, outcome.message, fullName);
      return;
    }

    storageSet(attemptKey, outcome.attemptId);
    storageSet(fullNameKey, fullName);
    // Drop any prior untracked submission flag so the new attempt can submit.
    const code = quizCodeFromSrc(baseSrc);
    if (code) {
      storageRemove(sessionSubmittedStorageKey(code));
    }

    this.#mountPlayer(baseSrc, outcome.attemptId, fullName);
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
        renderGateMessage(this.#shadow, ALREADY_SUBMITTED_GATE_MESSAGE, false);
        return;
      }

      if (response.ok) {
        this.#mountPlayer(baseSrc, attemptId, storageGet(fullNameKey));
        return;
      }

      const body = (await response.json().catch(() => ({}))) as JsonBody;
      if (bootId !== this.#bootId) {
        return;
      }

      if (Array.isArray(body.issues)) {
        const notReady = body.error || 'Тест не готов к прохождению.';
        renderGateMessage(this.#shadow, notReady, true);
        return;
      }

      if (response.status === 404) {
        renderGateMessage(this.#shadow, body.error || 'Тест не найден.', true);
        return;
      }

      if (response.status !== 400) {
        renderGateMessage(this.#shadow, body.error || 'Не удалось открыть тест.', true);
        return;
      }

      // Attempt gone (e.g. teacher deleted): lock finished tabs; recover open ones.
      storageRemove(attemptKey);
      if (storageGet(submittedKey) === '1') {
        renderGateMessage(this.#shadow, ALREADY_SUBMITTED_GATE_MESSAGE, false);
        return;
      }

      const fullName = storageGet(fullNameKey);
      if (fullName) {
        await this.#createAttempt(bootId, baseSrc, attemptKey, fullNameKey, fullName);
        return;
      }

      this.#showNameForm(
        bootId,
        baseSrc,
        attemptKey,
        fullNameKey,
        body.error || 'Не удалось продолжить попытку. Укажите ФИО снова.',
        null,
      );
    } catch {
      if (bootId !== this.#bootId) {
        return;
      }

      renderGateMessage(this.#shadow, 'Не удалось открыть тест.', true);
    }
  }

  #mountPlayer(src: string, attemptId: string | null, fullName: string | null): void {
    // Light-DOM children of a shadowed host are only painted through a slot.
    // clearGate keeps :host { display: block } so the session does not collapse to inline.
    clearGate(this.#shadow);
    this.#shadow.append(document.createElement('slot'));
    this.#clearLightDom();
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', src);
    if (attemptId) {
      player.setAttribute('attempt-id', attemptId);
    }
    if (fullName) {
      player.setAttribute('full-name', fullName);
    }
    this.append(player);
  }

  #clearLightDom(): void {
    this.replaceChildren();
  }
}

export function defineQuizSessionElement(): void {
  if (!customElements.get(SESSION_TAG)) {
    customElements.define(SESSION_TAG, StepindevQuizSessionElement);
  }
}

export { quizCodeFromSrc, sessionSubmittedStorageKey };
