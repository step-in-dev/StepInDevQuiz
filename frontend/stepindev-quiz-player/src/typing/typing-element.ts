import { TYPING_TAG } from '../constants';
import {
  parseTypingTextDocument,
  readTypingResponseError,
  type StudentTypingTextDocument,
} from './typing-document';
import {
  type RenderTypingHandle,
  renderTyping,
  renderTypingError,
  type TypingCatalogNav,
} from './typing-render';
import type { TypingControlSession } from './typing-session-element';

export class StepindevTypingElement extends HTMLElement {
  static readonly observedAttributes = ['src'];

  readonly #shadow: ShadowRoot;
  #syncedSrc: string | null | undefined;
  #bootId = 0;
  #renderHandle: RenderTypingHandle | null = null;

  constructor() {
    super();
    this.#shadow = this.attachShadow({ mode: 'open' });
  }

  connectedCallback(): void {
    this.#syncFromAttributes();
  }

  disconnectedCallback(): void {
    this.#bootId += 1;
    this.#syncedSrc = undefined;
    this.#disposeRender();
  }

  attributeChangedCallback(name: string, oldValue: string | null, newValue: string | null): void {
    if (name === 'src' && oldValue !== newValue && this.isConnected) {
      this.#syncFromAttributes();
    }
  }

  loadDocument(doc: StudentTypingTextDocument, nav?: TypingCatalogNav): void {
    this.#bootId += 1;
    this.#disposeRender();
    this.#renderHandle = renderTyping(this.#shadow, doc, nav);
    this.#renderHandle.focus();
  }

  loadControlSession(doc: StudentTypingTextDocument, session: TypingControlSession): void {
    this.#bootId += 1;
    this.#syncedSrc = this.getAttribute('src');
    this.#disposeRender();
    this.#renderHandle = renderTyping(this.#shadow, doc, {}, session);
    this.#renderHandle.focus();
  }

  #disposeRender(): void {
    this.#renderHandle?.dispose();
    this.#renderHandle = null;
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
    this.#disposeRender();
    const src = this.getAttribute('src');
    if (!src) {
      return;
    }

    try {
      const response = await fetch(src, {
        credentials: 'same-origin',
        headers: { Accept: 'application/json' },
      });
      if (bootId !== this.#bootId) {
        return;
      }

      if (!response.ok) {
        throw new Error(
          await readTypingResponseError(
            response,
            `Не удалось загрузить текст (${response.status}).`,
          ),
        );
      }

      const documentModel = parseTypingTextDocument((await response.json()) as unknown);
      if (bootId !== this.#bootId) {
        return;
      }

      this.#renderHandle = renderTyping(this.#shadow, documentModel);
      this.#renderHandle.focus();
    } catch (error) {
      if (bootId !== this.#bootId) {
        return;
      }

      const message = error instanceof Error ? error.message : 'Не удалось загрузить текст.';
      renderTypingError(this.#shadow, message);
    }
  }
}

export function defineTypingElement(): void {
  if (!customElements.get(TYPING_TAG)) {
    customElements.define(TYPING_TAG, StepindevTypingElement);
  }
}
