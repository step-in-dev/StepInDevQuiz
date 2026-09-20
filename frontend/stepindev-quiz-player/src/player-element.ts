import {
  PLAYER_HEIGHT_MESSAGE_TYPE,
  PLAYER_TAG,
  TEST_DOCUMENT_PLACEHOLDER,
  TEST_DOCUMENT_SCRIPT_ID,
} from './constants';
import { embeddedSessionSource, httpSessionSource, type SessionSource } from './session-source';
import { renderError, renderPlayer, type AnswerMap } from './render';

export class StepindevPlayerElement extends HTMLElement {
  static readonly observedAttributes = ['src'];

  readonly #shadow: ShadowRoot;

  constructor() {
    super();
    this.#shadow = this.attachShadow({ mode: 'open' });
  }

  connectedCallback(): void {
    void this.#boot();
  }

  attributeChangedCallback(name: string, oldValue: string | null, newValue: string | null): void {
    if (name === 'src' && oldValue !== newValue && this.isConnected) {
      void this.#boot();
    }
  }

  async #boot(): Promise<void> {
    try {
      const document = await resolveSessionSource(this).load();
      const storageKey = `stepindev.player.answers:${document.id}:${document.version}`;
      const answers = readStoredAnswers(storageKey);
      renderPlayer(this.#shadow, document, answers, (next) => {
        writeStoredAnswers(storageKey, next);
      });
      notifyEmbedHeight(this);
    } catch (error) {
      const message = error instanceof Error ? error.message : 'Unable to load the test.';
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
    return httpSessionSource(src);
  }

  const json =
    element.ownerDocument.getElementById(TEST_DOCUMENT_SCRIPT_ID)?.textContent ??
    element.querySelector('script[type="application/json"]')?.textContent;

  if (!json || json.includes(TEST_DOCUMENT_PLACEHOLDER)) {
    throw new Error('No test document is available.');
  }

  return embeddedSessionSource(json);
}

function readStoredAnswers(key: string): AnswerMap {
  try {
    const raw = localStorage.getItem(key);
    if (!raw) {
      return {};
    }

    const parsed = JSON.parse(raw) as unknown;
    if (typeof parsed !== 'object' || parsed === null || Array.isArray(parsed)) {
      return {};
    }

    const answers: AnswerMap = {};
    for (const [questionId, choiceId] of Object.entries(parsed)) {
      if (typeof choiceId === 'string') {
        answers[questionId] = choiceId;
      }
    }

    return answers;
  } catch {
    return {};
  }
}

function writeStoredAnswers(key: string, answers: AnswerMap): void {
  try {
    localStorage.setItem(key, JSON.stringify(answers));
  } catch {
    // file:// storage can be unavailable; taking the test still works in memory.
  }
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
