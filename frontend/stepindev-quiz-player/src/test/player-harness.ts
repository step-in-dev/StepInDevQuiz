import { afterEach } from 'vitest';
import matchingJson from '../../fixtures/matching-document.json';
import mixedJson from '../../fixtures/mixed-document.json';
import sampleJson from '../../fixtures/sample-document.json';
import { PLAYER_TAG, TEST_DOCUMENT_SCRIPT_ID } from '../constants';
import { parseTestDocument, type TestDocument } from '../document';
import { identityPresentation, orderStorageKey } from '../player/order';

export const sample = parseTestDocument(sampleJson);
export const mixed = parseTestDocument(mixedJson);
export const matching = parseTestDocument(matchingJson);
export const firstSampleQuestion = sample.questions[0]!;
export const secondSampleQuestion = sample.questions[1]!;
export const firstSampleChoice = firstSampleQuestion.choices[1]!;
export const openTextQuestion = mixed.questions[2]!;

export const matchingDocumentJson = matchingJson;

const originalFetch = globalThis.fetch;

afterEach(() => {
  globalThis.fetch = originalFetch;
});

export function jsonResponse(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  });
}

export function stubFetch(impl: typeof fetch): void {
  globalThis.fetch = impl;
}

export const orderDocumentJson = {
  id: 'order-quiz',
  title: 'Order',
  questions: [
    {
      id: 'q-order',
      prompt: 'Put the steps in order.',
      type: 'order',
      choices: [
        { id: 'a', text: 'Select the sky' },
        { id: 'b', text: 'Choose the sky layer' },
        { id: 'c', text: 'Choose Invert' },
      ],
    },
  ],
};

export function clearPlayerDom(): void {
  document.body.innerHTML = '';
  localStorage.clear();
  sessionStorage.clear();
}

export async function waitFor(predicate: () => boolean, timeoutMs = 1000): Promise<void> {
  for (let tick = 0; tick < 8; tick += 1) {
    if (predicate()) {
      return;
    }
    await Promise.resolve();
  }

  const start = Date.now();
  while (Date.now() - start < timeoutMs) {
    if (predicate()) {
      return;
    }
    await new Promise((resolve) => setTimeout(resolve, 10));
  }

  throw new Error('Timed out waiting for player to render.');
}

/** Opens the submit confirm panel and clicks Закончить тест to proceed. */
export async function confirmAndSubmit(player: HTMLElement): Promise<void> {
  const submit = player.shadowRoot?.querySelector('button.submit');
  if (!(submit instanceof HTMLButtonElement)) {
    throw new Error('Expected submit button.');
  }
  submit.click();
  await waitFor(() => player.shadowRoot?.querySelector('.confirm-overlay') instanceof HTMLElement);
  const confirm = player.shadowRoot?.querySelector('.confirm-ok');
  if (!(confirm instanceof HTMLButtonElement)) {
    throw new Error('Expected confirm submit button.');
  }

  confirm.click();
}

export function matchingSlotIds(player: HTMLElement): string[] {
  return [...(player.shadowRoot?.querySelectorAll('.match-slot') ?? [])].map(
    (slot) => slot.querySelector<HTMLElement>('[data-choice-id]')?.dataset.choiceId ?? '',
  );
}

export function matchingPoolIds(player: HTMLElement): string[] {
  return [...(player.shadowRoot?.querySelectorAll('.match-pool [data-choice-id]') ?? [])].map(
    (card) => (card as HTMLElement).dataset.choiceId ?? '',
  );
}

export function matchingMeaning(player: HTMLElement, id: string): HTMLElement {
  const card = player.shadowRoot?.querySelector(`[data-choice-id="${id}"]`);
  if (!(card instanceof HTMLElement)) {
    throw new Error(`Expected meaning ${id}.`);
  }

  return card;
}

export function assignMatchingFromPool(player: HTMLElement, id: string, downs: number): void {
  const card = matchingMeaning(player, id);
  card.focus();
  for (let step = 0; step < downs; step += 1) {
    card.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }));
  }
}

export function stepIds(player: HTMLElement): string[] {
  return [...(player.shadowRoot?.querySelectorAll('[data-step-id]') ?? [])].map(
    (row) => (row as HTMLElement).dataset.stepId ?? '',
  );
}

export function stubStackedRects(player: HTMLElement): void {
  const list = player.shadowRoot?.querySelector('.steps');
  if (!(list instanceof HTMLElement)) {
    throw new Error('Expected an order list.');
  }

  const height = 40;
  const gap = 10;
  const stackedRect = (index: number) => {
    const top = index * (height + gap);
    return {
      x: 0,
      y: top,
      top,
      bottom: top + height,
      left: 0,
      right: 100,
      width: 100,
      height,
      toJSON() {
        return {};
      },
    };
  };

  Object.defineProperty(list, 'getBoundingClientRect', {
    configurable: true,
    value: () => stackedRect(0),
  });

  for (const row of list.querySelectorAll('.step')) {
    Object.defineProperty(row, 'getBoundingClientRect', {
      configurable: true,
      value() {
        const dragged = list.querySelector('.step.is-dragging');
        const inFlow = [...list.children].filter((child) => child !== dragged);
        const index = inFlow.indexOf(this as HTMLElement);
        return stackedRect(index < 0 ? 0 : index);
      },
    });
  }
}

function matchingBox(left: number, top: number, width: number, height: number): DOMRect {
  return {
    x: left,
    y: top,
    top,
    bottom: top + height,
    left,
    right: left + width,
    width,
    height,
    toJSON() {
      return {};
    },
  } as DOMRect;
}

export function stubMatchingRects(
  player: HTMLElement,
  options?: { slotHeight?: number; slotGap?: number },
): void {
  const list = player.shadowRoot?.querySelector('.matches');
  const pool = player.shadowRoot?.querySelector('.match-pool');
  if (!(list instanceof HTMLElement) || !(pool instanceof HTMLElement)) {
    throw new Error('Expected a matching board.');
  }

  const slotHeight = options?.slotHeight ?? 40;
  const slotGap = options?.slotGap ?? 10;
  const rows = [...list.querySelectorAll('.match')];
  const slots = [...list.querySelectorAll('.match-slot')];
  const poolTop = slots.length * (slotHeight + slotGap);

  Object.defineProperty(list, 'getBoundingClientRect', {
    configurable: true,
    value: () => matchingBox(0, 0, 220, poolTop + 60),
  });
  Object.defineProperty(pool, 'getBoundingClientRect', {
    configurable: true,
    value: () => matchingBox(0, poolTop, 220, 60),
  });
  rows.forEach((row, index) => {
    Object.defineProperty(row, 'getBoundingClientRect', {
      configurable: true,
      value: () => matchingBox(0, index * (slotHeight + slotGap), 220, slotHeight),
    });
  });
  slots.forEach((slot, index) => {
    Object.defineProperty(slot, 'getBoundingClientRect', {
      configurable: true,
      value: () => matchingBox(120, index * (slotHeight + slotGap), 100, slotHeight),
    });
  });
}

export function dispatchPointer(
  target: EventTarget,
  type: string,
  clientY: number,
  clientX = 0,
): void {
  target.dispatchEvent(
    new PointerEvent(type, {
      bubbles: true,
      composed: true,
      pointerId: 1,
      button: 0,
      clientX,
      clientY,
    }),
  );
}

export function seedOrder(document: TestDocument): void {
  sessionStorage.setItem(orderStorageKey(document), JSON.stringify(identityPresentation(document)));
}

export function seedOpenTextFirst(): void {
  const identity = identityPresentation(mixed);
  sessionStorage.setItem(
    orderStorageKey(mixed),
    JSON.stringify({
      questionIds: [
        openTextQuestion.id,
        ...identity.questionIds.filter((id) => id !== openTextQuestion.id),
      ],
      choiceIdsByQuestion: identity.choiceIdsByQuestion,
      questionShuffle: identity.questionShuffle,
    }),
  );
}

export function mountEmbedded(document: TestDocument): HTMLElement {
  const payload = window.document.createElement('script');
  payload.type = 'application/json';
  payload.id = TEST_DOCUMENT_SCRIPT_ID;
  payload.textContent = JSON.stringify(document);

  const player = window.document.createElement(PLAYER_TAG);
  window.document.body.append(payload, player);
  return player;
}
