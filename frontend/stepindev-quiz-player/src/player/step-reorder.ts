import type { Choice, Question } from '../document';
import type { AnswerMap } from './answers';
import { type GapHold, resolveGap } from './insertion-index';
import { isPermutation } from './order';
import { capturePointer, DRAG_THRESHOLD_PX, releasePointer } from './pointer-capture';
import { appendChoiceText } from './prompt-dom';

export function createSteps(
  ownerDocument: globalThis.Document,
  question: Question,
  answers: AnswerMap,
  readOnly = false,
): HTMLDivElement {
  const host = ownerDocument.createElement('div');
  const list = ownerDocument.createElement('div');
  list.className = 'steps';
  list.setAttribute('role', 'list');
  list.setAttribute('aria-label', 'Расставьте шаги по порядку');

  const live = ownerDocument.createElement('div');
  live.className = 'visually-hidden';
  live.setAttribute('aria-live', 'polite');
  live.setAttribute('aria-atomic', 'true');

  const steps = orderedSteps(question, answers);
  for (const [index, choice] of steps.entries()) {
    list.append(createStep(ownerDocument, choice, index, steps.length, readOnly));
  }

  bindStepReorder(list, live);
  host.append(list, live);
  return host;
}

function orderedSteps(question: Question, answers: AnswerMap): Choice[] {
  const stored = answers[question.id];
  const expected = question.choices.map((choice) => choice.id);
  if (!Array.isArray(stored) || !isPermutation(expected, stored)) {
    return question.choices;
  }

  const byId = new Map(question.choices.map((choice) => [choice.id, choice]));
  return stored.flatMap((id) => {
    const choice = byId.get(id);
    return choice ? [choice] : [];
  });
}

function createStep(
  ownerDocument: globalThis.Document,
  choice: Choice,
  index: number,
  total: number,
  readOnly: boolean,
): HTMLDivElement {
  const row = ownerDocument.createElement('div');
  row.className = 'step';
  row.dataset.stepId = choice.id;
  row.setAttribute('role', 'listitem');
  if (!readOnly) {
    row.tabIndex = 0;
  }

  const rail = ownerDocument.createElement('div');
  rail.className = 'step-rail';

  const grip = ownerDocument.createElement('span');
  grip.className = 'step-grip';
  grip.setAttribute('aria-hidden', 'true');
  grip.textContent = '⠿';

  rail.append(grip);
  row.append(rail);
  appendChoiceText(ownerDocument, row, choice.text);
  applyStepPosition(row, index, total);
  return row;
}

const FLIP_MS = 160;

interface StepDrag {
  row: HTMLElement;
  pointerId: number;
  startY: number;
  startIds: string[];
  grabOffsetY: number;
  height: number;
  active: boolean;
  placeholder: HTMLElement | null;
  gapHold: GapHold | null;
}

function bindStepReorder(list: HTMLElement, live: HTMLElement): void {
  let drag: StepDrag | null = null;
  const doc = list.ownerDocument;

  list.addEventListener('keydown', (event) => {
    if (drag?.active || isQuestionLocked(list)) {
      return;
    }

    const row = event.target instanceof HTMLElement ? event.target.closest('.step') : null;
    if (!(row instanceof HTMLElement) || row.parentElement !== list) {
      return;
    }

    const rows = stepRows(list);
    const index = rows.indexOf(row);
    if (index < 0) {
      return;
    }

    let destination = index;
    if (event.key === 'ArrowUp') {
      destination = index - 1;
    } else if (event.key === 'ArrowDown') {
      destination = index + 1;
    } else if (event.key === 'Home') {
      destination = 0;
    } else if (event.key === 'End') {
      destination = rows.length - 1;
    } else {
      return;
    }

    event.preventDefault();
    commitStepMove(row, destination, live);
    row.focus();
  });

  list.addEventListener('pointerdown', (event) => {
    if (event.button !== 0 || isQuestionLocked(list)) {
      return;
    }

    const target = event.target;
    if (!(target instanceof Element)) {
      return;
    }

    const row = target.closest('.step');
    if (!(row instanceof HTMLElement) || row.parentElement !== list) {
      return;
    }

    const rect = row.getBoundingClientRect();
    drag = {
      row,
      pointerId: event.pointerId,
      startY: event.clientY,
      startIds: stepIdsFromList(list),
      grabOffsetY: event.clientY - rect.top,
      height: rect.height,
      active: false,
      placeholder: null,
      gapHold: null,
    };
  });

  const onPointerMove = (event: PointerEvent): void => {
    if (!drag || event.pointerId !== drag.pointerId) {
      return;
    }

    if (!drag.active) {
      if (Math.abs(event.clientY - drag.startY) < DRAG_THRESHOLD_PX) {
        return;
      }

      drag.active = true;
      capturePointer(drag.row, event.pointerId);
      drag.placeholder = liftStep(list, drag.row);
      doc.addEventListener('pointermove', onPointerMove);
      doc.addEventListener('pointerup', onPointerUp);
      doc.addEventListener('pointercancel', onPointerCancel);
    }

    followPointer(list, drag.row, drag.grabOffsetY, event.clientY);
    if (drag.placeholder) {
      previewStepGap(list, drag, event.clientY);
    }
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
    releasePointer(state.row, state.pointerId);

    if (!state.active || !state.placeholder) {
      return;
    }

    if (cancel) {
      dropStep(list, state.row, state.placeholder);
      restoreStepOrder(list, state.startIds);
      return;
    }

    dropStep(list, state.row, state.placeholder);
    if (stepIdsFromList(list).join() === state.startIds.join()) {
      return;
    }

    list.dispatchEvent(new Event('change', { bubbles: true }));
    announceStepMove(live, state.row, list);
  };

  const onPointerUp = (event: PointerEvent): void => finishPointer(event, false);
  const onPointerCancel = (event: PointerEvent): void => finishPointer(event, true);

  list.addEventListener('pointermove', onPointerMove);
  list.addEventListener('pointerup', onPointerUp);
  list.addEventListener('pointercancel', onPointerCancel);
}

function liftStep(list: HTMLElement, row: HTMLElement): HTMLElement {
  const rect = row.getBoundingClientRect();
  const placeholder = list.ownerDocument.createElement('div');
  placeholder.className = 'step-placeholder';
  placeholder.setAttribute('aria-hidden', 'true');
  placeholder.style.height = `${rect.height}px`;
  list.insertBefore(placeholder, row.nextSibling);

  row.classList.add('is-dragging');
  row.style.position = 'absolute';
  row.style.left = '0';
  row.style.right = '0';
  row.style.margin = '0';
  row.style.width = 'auto';
  return placeholder;
}

function layoutRect(element: HTMLElement): { top: number; bottom: number } {
  // Viewport coordinates, same space as the pointer. offsetTop is not: inside the
  // shadow tree it can be measured from a different origin, so the gap never meets the card.
  const rect = element.getBoundingClientRect();
  const dy = translateY(element);
  return { top: rect.top - dy, bottom: rect.bottom - dy };
}

function translateY(element: HTMLElement): number {
  const value = getComputedStyle(element).transform;
  if (!value || value === 'none') {
    return 0;
  }

  if (typeof DOMMatrix === 'undefined') {
    return 0;
  }

  return new DOMMatrix(value).m42;
}

function followPointer(
  list: HTMLElement,
  row: HTMLElement,
  grabOffsetY: number,
  pointerY: number,
): void {
  const listTop = list.getBoundingClientRect().top;
  row.style.top = `${pointerY - grabOffsetY - listTop + list.scrollTop}px`;
}

function previewStepGap(list: HTMLElement, drag: StepDrag, pointerY: number): void {
  const placeholder = drag.placeholder;
  if (!placeholder) {
    return;
  }

  const others = stepRows(list).filter((item) => item !== drag.row);
  const rects = others.map((item) => layoutRect(item));
  const currentGap = placeholderGapIndex(list, placeholder, drag.row);
  const probeY = pointerY - drag.grabOffsetY + drag.height / 2;
  const hold = resolveGap(probeY, rects, currentGap, drag.gapHold);
  drag.gapHold = hold;
  const destination = hold?.gap ?? currentGap;
  if (destination === currentGap) {
    return;
  }

  flipOthers(others, () => {
    if (destination >= others.length) {
      list.append(placeholder);
      return;
    }

    list.insertBefore(placeholder, others[destination]!);
  });
  refreshPreviewPositions(list, drag.row, placeholder);
}

function dropStep(list: HTMLElement, row: HTMLElement, placeholder: HTMLElement): void {
  list.insertBefore(row, placeholder);
  placeholder.remove();
  row.classList.remove('is-dragging');
  row.style.position = '';
  row.style.left = '';
  row.style.right = '';
  row.style.margin = '';
  row.style.width = '';
  row.style.top = '';
  for (const item of stepRows(list)) {
    item.style.transition = '';
    item.style.transform = '';
  }
  refreshStepPositions(list);
}

function placeholderGapIndex(
  list: HTMLElement,
  placeholder: HTMLElement,
  dragged: HTMLElement,
): number {
  const others = stepRows(list).filter((item) => item !== dragged);
  const children = [...list.children];
  const placeholderIndex = children.indexOf(placeholder);
  for (let index = 0; index < others.length; index += 1) {
    if (children.indexOf(others[index]!) > placeholderIndex) {
      return index;
    }
  }

  return others.length;
}

function refreshPreviewPositions(
  list: HTMLElement,
  dragged: HTMLElement,
  placeholder: HTMLElement,
): void {
  const slots = [...list.children].filter((child) => child !== dragged);
  const total = slots.length;
  slots.forEach((slot, index) => {
    if (slot === placeholder) {
      applyStepPosition(dragged, index, total);
      return;
    }

    if (slot instanceof HTMLElement) {
      applyStepPosition(slot, index, total);
    }
  });
}

function flipOthers(others: HTMLElement[], mutate: () => void): void {
  const first = others.map((item) => item.getBoundingClientRect().top);
  mutate();
  others.forEach((item, index) => {
    const dy = first[index]! - item.getBoundingClientRect().top;
    if (dy === 0) {
      return;
    }

    item.style.transition = 'none';
    item.style.transform = `translateY(${dy}px)`;
    item.getBoundingClientRect();
    item.style.transition = `transform ${FLIP_MS}ms ease`;
    item.style.transform = '';
  });
}

function commitStepMove(row: HTMLElement, destinationIndex: number, live: HTMLElement): void {
  if (!placeStep(row, destinationIndex)) {
    return;
  }

  const list = row.parentElement;
  if (!(list instanceof HTMLElement)) {
    return;
  }

  list.dispatchEvent(new Event('change', { bubbles: true }));
  announceStepMove(live, row, list);
}

function placeStep(row: HTMLElement, destinationIndex: number): boolean {
  const list = row.parentElement;
  if (!(list instanceof HTMLElement)) {
    return false;
  }

  const rows = stepRows(list);
  const index = rows.indexOf(row);
  if (
    index < 0 ||
    destinationIndex < 0 ||
    destinationIndex >= rows.length ||
    destinationIndex === index
  ) {
    return false;
  }

  const reference =
    destinationIndex > index ? rows[destinationIndex]!.nextSibling : rows[destinationIndex]!;
  list.insertBefore(row, reference);
  refreshStepPositions(list);
  return true;
}

function restoreStepOrder(list: HTMLElement, ids: string[]): void {
  const byId = new Map(stepRows(list).map((row) => [row.dataset.stepId ?? '', row]));
  for (const id of ids) {
    const row = byId.get(id);
    if (row) {
      list.append(row);
    }
  }

  refreshStepPositions(list);
}

function refreshStepPositions(list: HTMLElement): void {
  const rows = stepRows(list);
  for (const [index, row] of rows.entries()) {
    applyStepPosition(row, index, rows.length);
  }
}

function applyStepPosition(row: HTMLElement, index: number, total: number): void {
  row.setAttribute('aria-posinset', String(index + 1));
  row.setAttribute('aria-setsize', String(total));
  const text = row.querySelector('.choice-text')?.textContent?.trim() ?? '';
  row.setAttribute('aria-label', `${index + 1}, ${text}`);
}

function announceStepMove(live: HTMLElement, row: HTMLElement, list: HTMLElement): void {
  const rows = stepRows(list);
  const index = rows.indexOf(row);
  const text = row.querySelector('.choice-text')?.textContent?.trim() ?? '';
  live.textContent = `${text}, позиция ${index + 1} из ${rows.length}`;
}

function stepRows(list: HTMLElement): HTMLElement[] {
  return [...list.children].flatMap((child) =>
    child instanceof HTMLElement && child.classList.contains('step') ? [child] : [],
  );
}

function stepIdsFromList(list: HTMLElement): string[] {
  return stepRows(list).flatMap((row) => {
    const id = row.dataset.stepId;
    return id ? [id] : [];
  });
}

function isQuestionLocked(list: HTMLElement): boolean {
  return list.closest('.question.is-locked, .question.is-read-only') != null;
}
