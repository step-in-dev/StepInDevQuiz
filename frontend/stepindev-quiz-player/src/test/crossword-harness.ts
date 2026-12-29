import { CROSSWORD_TAG } from '../constants';
import type { CrosswordDocument } from '../crossword/crossword-document';
import { jsonResponse, stubFetch, waitFor } from './player-harness';

export async function mountCrossword(
  doc: CrosswordDocument,
  src = '/api/crosswords/MULTI1',
): Promise<{
  element: HTMLElement;
  root: ShadowRoot;
  input: HTMLInputElement;
}> {
  stubFetch(async () => jsonResponse(doc));
  const element = document.createElement(CROSSWORD_TAG);
  element.setAttribute('src', src);
  document.body.append(element);
  await waitFor(
    () => element.shadowRoot?.querySelector('.letter-input') instanceof HTMLInputElement,
  );
  const root = element.shadowRoot!;
  const input = root.querySelector('.letter-input') as HTMLInputElement;
  return { element, root, input };
}

export function typeLetters(root: ShadowRoot | null | undefined, keys: string[]): void {
  const input = root?.querySelector('.letter-input');
  for (const key of keys) {
    input?.dispatchEvent(
      new InputEvent('beforeinput', {
        inputType: 'insertText',
        data: key,
        bubbles: true,
        cancelable: true,
      }),
    );
  }
}

export function readCrosswordLetters(root: ShadowRoot): string[] {
  return [...root.querySelectorAll('.cell-letter')].map((node) => node.textContent ?? '');
}
