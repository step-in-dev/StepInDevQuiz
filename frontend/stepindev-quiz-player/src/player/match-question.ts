import type { Choice, Question } from '../document';
import type { AnswerMap } from './answers';
import { capturePointer, DRAG_THRESHOLD_PX, releasePointer } from './pointer-capture';
import { appendChoiceText } from './prompt-dom';

export function createMatches(
  ownerDocument: globalThis.Document,
  question: Question,
  answers: AnswerMap,
  readOnly = false,
): HTMLDivElement {
  const list = ownerDocument.createElement('div');
  list.className = 'matches';
  list.setAttribute('role', 'group');
  list.setAttribute('aria-label', 'Сопоставьте термины со значениями');

  const stored = answers[question.id];
  const selected =
    Array.isArray(stored) && stored.length === question.terms.length
      ? stored
      : question.terms.map(() => '');

  const byId = new Map(question.choices.map((choice) => [choice.id, choice]));
  const used = new Set<string>();

  for (const [index, term] of question.terms.entries()) {
    const row = ownerDocument.createElement('div');
    row.className = 'match';

    const termText = ownerDocument.createElement('span');
    termText.className = 'match-term';
    termText.textContent = term;

    const slot = ownerDocument.createElement('div');
    slot.className = 'match-slot';
    slot.dataset.termIndex = String(index);
    slot.setAttribute('aria-label', `Значение для ${term}`);

    const assignedId = selected[index] ?? '';
    const choice = assignedId.length > 0 ? byId.get(assignedId) : undefined;
    if (choice) {
      slot.append(createMeaning(ownerDocument, choice, readOnly));
      used.add(choice.id);
    }

    row.append(termText, slot);
    list.append(row);
  }

  const pool = ownerDocument.createElement('div');
  pool.className = 'match-pool';
  pool.setAttribute('role', 'list');
  pool.setAttribute('aria-label', 'Неиспользованные значения');
  for (const choice of question.choices) {
    if (!used.has(choice.id)) {
      pool.append(createMeaning(ownerDocument, choice, readOnly));
    }
  }

  const live = ownerDocument.createElement('div');
  live.className = 'visually-hidden';
  live.setAttribute('aria-live', 'polite');
  live.setAttribute('aria-atomic', 'true');

  list.append(pool, live);
  bindMatching(list, live);
  return list;
}

function createMeaning(
  ownerDocument: globalThis.Document,
  choice: Choice,
  readOnly: boolean,
): HTMLDivElement {
  const card = ownerDocument.createElement('div');
  card.className = 'match-meaning';
  card.dataset.choiceId = choice.id;
  card.setAttribute('role', 'listitem');
  if (!readOnly) {
    card.tabIndex = 0;
  }
  appendChoiceText(ownerDocument, card, choice.text);
  const text = card.querySelector('.choice-text')?.textContent?.trim() ?? choice.text;
  card.setAttribute('aria-label', text);
  return card;
}

/** Pointer may sit in the CSS gap between rows/pool; still treat nearby targets as hits. */
const MATCH_DROP_SLOP_PX = 16;

interface MatchDrag {
  card: HTMLElement;
  pointerId: number;
  startX: number;
  startY: number;
  startIds: string[];
  grabOffsetX: number;
  grabOffsetY: number;
  active: boolean;
  placeholder: HTMLElement | null;
}

function bindMatching(list: HTMLElement, live: HTMLElement): void {
  let drag: MatchDrag | null = null;
  const doc = list.ownerDocument;

  list.addEventListener('keydown', (event) => {
    if (drag?.active || isQuestionLocked(list)) {
      return;
    }

    const card =
      event.target instanceof HTMLElement ? event.target.closest('.match-meaning') : null;
    if (!(card instanceof HTMLElement) || !list.contains(card)) {
      return;
    }

    const slots = matchSlots(list);
    const pool = matchPool(list);
    if (!pool) {
      return;
    }

    const current = matchDestinationIndex(card, slots);
    let destination = current;
    if (event.key === 'ArrowDown' || event.key === 'ArrowRight') {
      destination = Math.min(current + 1, slots.length);
    } else if (event.key === 'ArrowUp' || event.key === 'ArrowLeft') {
      destination = Math.max(current - 1, 0);
    } else if (event.key === 'Delete' || event.key === 'Backspace') {
      destination = 0;
    } else {
      return;
    }

    event.preventDefault();
    if (!applyMatchDestination(card, destination, slots, pool)) {
      return;
    }

    list.dispatchEvent(new Event('change', { bubbles: true }));
    announceMatchMove(live, card, list);
    card.focus();
  });

  list.addEventListener('pointerdown', (event) => {
    if (event.button !== 0 || isQuestionLocked(list)) {
      return;
    }

    const target = event.target;
    if (!(target instanceof Element)) {
      return;
    }

    const card = target.closest('.match-meaning');
    if (!(card instanceof HTMLElement) || !list.contains(card)) {
      return;
    }

    const rect = card.getBoundingClientRect();
    drag = {
      card,
      pointerId: event.pointerId,
      startX: event.clientX,
      startY: event.clientY,
      startIds: matchingSlotIds(list),
      grabOffsetX: event.clientX - rect.left,
      grabOffsetY: event.clientY - rect.top,
      active: false,
      placeholder: null,
    };
  });

  const onPointerMove = (event: PointerEvent): void => {
    if (!drag || event.pointerId !== drag.pointerId) {
      return;
    }

    if (!drag.active) {
      if (
        Math.hypot(event.clientX - drag.startX, event.clientY - drag.startY) < DRAG_THRESHOLD_PX
      ) {
        return;
      }

      drag.active = true;
      capturePointer(drag.card, event.pointerId);
      drag.placeholder = liftMeaning(list, drag.card);
      doc.addEventListener('pointermove', onPointerMove);
      doc.addEventListener('pointerup', onPointerUp);
      doc.addEventListener('pointercancel', onPointerCancel);
    }

    followMatchPointer(
      list,
      drag.card,
      drag.grabOffsetX,
      drag.grabOffsetY,
      event.clientX,
      event.clientY,
    );
    setMatchDropTarget(list, hitMatchTarget(list, event.clientX, event.clientY));
  };

  const finishPointer = (event: PointerEvent, cancel: boolean): void => {
    if (!drag || event.pointerId !== drag.pointerId) {
      return;
    }

    const state = drag;
    drag = null;
    doc.removeEventListener('pointermove', onPointerMove);
    doc.removeEventListener('pointerup', onPointerUp);
    doc.removeEventListener('pointercancel', onPointerCancel);
    releasePointer(state.card, state.pointerId);

    if (!state.active || !state.placeholder) {
      setMatchDropTarget(list, null);
      return;
    }

    // Resolve the drop while the card is still floating and placeholders still hold
    // layout. Tearing down first shifts tall slots and can miss the highlighted target.
    const destination = cancel ? null : hitMatchTarget(list, event.clientX, event.clientY);
    setMatchDropTarget(list, null);

    const pool = matchPool(list);
    const source = state.placeholder.parentElement;
    state.placeholder.remove();
    resetMeaningStyle(state.card);

    if (!pool) {
      return;
    }

    // Miss or cancel restores the source so an abandoned drag does not stick to a
    // previously highlighted slot (or wipe a filled slot into the pool by accident).
    if (cancel || !destination) {
      source?.append(state.card);
      return;
    }

    if (destination.classList.contains('match-slot')) {
      const occupant = slotMeaning(destination);
      destination.append(state.card);
      if (occupant && occupant !== state.card && source) {
        source.append(occupant);
      }
    } else {
      pool.append(state.card);
    }

    if (matchingSlotIds(list).join() === state.startIds.join()) {
      return;
    }

    list.dispatchEvent(new Event('change', { bubbles: true }));
    announceMatchMove(live, state.card, list);
  };

  const onPointerUp = (event: PointerEvent): void => finishPointer(event, false);
  const onPointerCancel = (event: PointerEvent): void => finishPointer(event, true);

  list.addEventListener('pointermove', onPointerMove);
  list.addEventListener('pointerup', onPointerUp);
  list.addEventListener('pointercancel', onPointerCancel);
}

function liftMeaning(list: HTMLElement, card: HTMLElement): HTMLElement {
  const rect = card.getBoundingClientRect();
  const placeholder = list.ownerDocument.createElement('div');
  placeholder.className = 'match-placeholder';
  placeholder.setAttribute('aria-hidden', 'true');
  placeholder.style.width = `${rect.width}px`;
  placeholder.style.height = `${rect.height}px`;
  card.parentElement?.insertBefore(placeholder, card);

  card.classList.add('is-dragging');
  card.style.position = 'absolute';
  card.style.margin = '0';
  card.style.width = `${rect.width}px`;
  list.append(card);
  return placeholder;
}

function followMatchPointer(
  list: HTMLElement,
  card: HTMLElement,
  grabOffsetX: number,
  grabOffsetY: number,
  pointerX: number,
  pointerY: number,
): void {
  const listRect = list.getBoundingClientRect();
  card.style.left = `${pointerX - grabOffsetX - listRect.left + list.scrollLeft}px`;
  card.style.top = `${pointerY - grabOffsetY - listRect.top + list.scrollTop}px`;
}

function resetMeaningStyle(card: HTMLElement): void {
  card.classList.remove('is-dragging');
  card.style.position = '';
  card.style.margin = '';
  card.style.width = '';
  card.style.left = '';
  card.style.top = '';
}

function hitMatchTarget(list: HTMLElement, clientX: number, clientY: number): HTMLElement | null {
  // Hit the whole term|slot row so the label column is a valid drop aim point
  // after the side-by-side layout; map to that row's slot.
  for (const row of matchRows(list)) {
    if (!pointInRect(row.getBoundingClientRect(), clientX, clientY)) {
      continue;
    }

    const slot = row.querySelector('.match-slot');
    if (slot instanceof HTMLElement) {
      return slot;
    }
  }

  const pool = matchPool(list);
  if (pool && pointInRect(pool.getBoundingClientRect(), clientX, clientY)) {
    return pool;
  }

  // Pointer may sit in the gap between rows or above the pool; pick the nearest
  // target within a small slop so aim follows the cursor, not the floating card.
  return nearestMatchTarget(list, clientX, clientY, MATCH_DROP_SLOP_PX);
}

function nearestMatchTarget(
  list: HTMLElement,
  clientX: number,
  clientY: number,
  maxDistance: number,
): HTMLElement | null {
  let best: HTMLElement | null = null;
  let bestDistance = maxDistance;

  for (const row of matchRows(list)) {
    const slot = row.querySelector('.match-slot');
    if (!(slot instanceof HTMLElement)) {
      continue;
    }

    const distance = distanceToRect(row.getBoundingClientRect(), clientX, clientY);
    if (distance <= bestDistance) {
      best = slot;
      bestDistance = distance;
    }
  }

  const pool = matchPool(list);
  if (pool) {
    const distance = distanceToRect(pool.getBoundingClientRect(), clientX, clientY);
    if (distance <= bestDistance) {
      best = pool;
      bestDistance = distance;
    }
  }

  return best;
}

function pointInRect(rect: DOMRect, x: number, y: number): boolean {
  return x >= rect.left && x <= rect.right && y >= rect.top && y <= rect.bottom;
}

function distanceToRect(rect: DOMRect, x: number, y: number): number {
  const dx = x < rect.left ? rect.left - x : x > rect.right ? x - rect.right : 0;
  const dy = y < rect.top ? rect.top - y : y > rect.bottom ? y - rect.bottom : 0;
  return Math.hypot(dx, dy);
}

function setMatchDropTarget(list: HTMLElement, target: HTMLElement | null): void {
  for (const current of list.querySelectorAll('.is-drop-target')) {
    current.classList.remove('is-drop-target');
  }

  if (!target) {
    return;
  }

  target.classList.add('is-drop-target');
  if (target.classList.contains('match-slot')) {
    target.closest('.match')?.classList.add('is-drop-target');
  }
}

function matchDestinationIndex(card: HTMLElement, slots: HTMLElement[]): number {
  const slot = card.closest('.match-slot');
  if (slot instanceof HTMLElement) {
    const index = slots.indexOf(slot);
    return index >= 0 ? index + 1 : 0;
  }

  return 0;
}

function applyMatchDestination(
  card: HTMLElement,
  destination: number,
  slots: HTMLElement[],
  pool: HTMLElement,
): boolean {
  if (destination === 0) {
    if (card.parentElement === pool) {
      return false;
    }

    pool.append(card);
    return true;
  }

  const slot = slots[destination - 1];
  if (!slot || card.parentElement === slot) {
    return false;
  }

  const occupant = slotMeaning(slot);
  const source = card.parentElement;
  slot.append(card);
  if (occupant && occupant !== card && source) {
    source.append(occupant);
  }

  return true;
}

function announceMatchMove(live: HTMLElement, card: HTMLElement, list: HTMLElement): void {
  const text = card.querySelector('.choice-text')?.textContent?.trim() ?? '';
  const slot = card.closest('.match-slot');
  if (!(slot instanceof HTMLElement) || !list.contains(slot)) {
    live.textContent = `${text}, возвращено к неиспользованным значениям`;
    return;
  }

  const term = slot.parentElement?.querySelector('.match-term')?.textContent?.trim() ?? '';
  live.textContent = `${text}, сопоставлено с ${term}`;
}

function matchingSlotIds(list: HTMLElement): string[] {
  return matchSlots(list).map((slot) => slotMeaning(slot)?.dataset.choiceId ?? '');
}

function matchRows(list: HTMLElement): HTMLElement[] {
  return [...list.querySelectorAll('.match')].filter(
    (row): row is HTMLElement => row instanceof HTMLElement,
  );
}

function matchSlots(list: HTMLElement): HTMLElement[] {
  return [...list.querySelectorAll('.match-slot')].filter(
    (slot): slot is HTMLElement => slot instanceof HTMLElement,
  );
}

function matchPool(list: HTMLElement): HTMLElement | null {
  const pool = list.querySelector('.match-pool');
  return pool instanceof HTMLElement ? pool : null;
}

function slotMeaning(slot: HTMLElement): HTMLElement | null {
  for (const child of slot.children) {
    if (child instanceof HTMLElement && child.classList.contains('match-meaning')) {
      return child;
    }
  }

  return null;
}

function isQuestionLocked(list: HTMLElement): boolean {
  return list.closest('.question.is-locked, .question.is-read-only') != null;
}
