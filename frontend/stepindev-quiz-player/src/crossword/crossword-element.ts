import { CROSSWORD_TAG } from '../constants';
import { parseCrosswordDocument } from './crossword-document';
import {
  type RenderCrosswordHandle,
  renderCrossword,
  renderCrosswordError,
} from './crossword-render';
import {
  type CrosswordPlayState,
  clearStoredLetters,
  createCrosswordState,
  persistLetters,
  readStoredLetters,
} from './crossword-state';

export class StepindevCrosswordElement extends HTMLElement {
  static readonly observedAttributes = ['src'];

  readonly #shadow: ShadowRoot;
  #syncedSrc: string | null | undefined;
  #bootId = 0;
  #state: CrosswordPlayState | null = null;
  #renderHandle: RenderCrosswordHandle | null = null;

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
    if (name === 'src' && oldValue !== newValue && this.isConnected) {
      this.#syncFromAttributes();
    }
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
    this.#state = null;
    const src = this.getAttribute('src');
    if (!src) {
      renderCrosswordError(this.#shadow, 'Не указан адрес кроссворда.');
      return;
    }

    try {
      const response = await fetch(src, {
        credentials: 'same-origin',
        headers: { Accept: 'application/json' },
      });
      if (!response.ok) {
        throw new Error(`Не удалось загрузить кроссворд (${response.status}).`);
      }

      const document = parseCrosswordDocument((await response.json()) as unknown);
      if (bootId !== this.#bootId) {
        return;
      }

      this.#state = createCrosswordState(document, readStoredLetters(document.id));
      this.#render();
    } catch (error) {
      if (bootId !== this.#bootId) {
        return;
      }

      const message = error instanceof Error ? error.message : 'Не удалось загрузить кроссворд.';
      renderCrosswordError(this.#shadow, message);
    }
  }

  #render(): void {
    if (!this.#state) {
      return;
    }

    this.#disposeRender();
    this.#renderHandle = renderCrossword(this.#shadow, this.#state, (next) => {
      const cleared = next.letters.every((row, rowIndex) =>
        row.every((letter, column) => {
          const cell = next.cells[rowIndex]![column];
          return !cell || cell.hyphen || letter.length === 0;
        }),
      );
      this.#state = next;
      if (cleared) {
        clearStoredLetters(next.document.id);
      } else {
        persistLetters(next);
      }

      this.#render();
    });
    this.#renderHandle.focus();
  }
}

export function defineCrosswordElement(): void {
  if (!customElements.get(CROSSWORD_TAG)) {
    customElements.define(CROSSWORD_TAG, StepindevCrosswordElement);
  }
}
