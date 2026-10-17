import { answerTextMaxLength } from './attempt-limits';
import { type PromptSegment, splitCodeFences } from './code-fences';
import type { Choice, Question, TestDocument } from './document';
import { type GapHold, resolveGap } from './insertion-index';
import { identityPresentation, isPermutation, type Presentation, presentQuestions } from './order';
import playerStyles from './player.css';

export type AnswerValue = string | string[];
export type AnswerMap = Record<string, AnswerValue>;

export interface QuestionGrade {
  questionId: string;
  isCorrect: boolean;
}

export interface GradeResult {
  correct: number;
  total: number;
  questions: QuestionGrade[];
}

export function renderPlayer(
  root: ShadowRoot,
  document: TestDocument,
  answers: AnswerMap,
  onAnswersChange: (answers: AnswerMap) => void,
  submitUrl: string | null = null,
  presentation: Presentation = identityPresentation(document),
  attemptId: string | null = null,
  alreadySubmitted = false,
  onSubmitted: (() => void) | null = null,
  fullName: string | null = null,
): void {
  root.innerHTML = '';

  const style = root.ownerDocument.createElement('style');
  style.textContent = playerStyles;
  root.append(style);

  const wrapper = root.ownerDocument.createElement('div');
  wrapper.className = 'player';

  const heading = root.ownerDocument.createElement('h1');
  heading.textContent = document.title;
  wrapper.append(heading);

  const questions = presentQuestions(document, presentation);
  let currentIndex = 0;
  let currentAnswers: AnswerMap = { ...answers };
  let grade: GradeResult | null = null;
  let submitted = alreadySubmitted;

  const progressHeader = root.ownerDocument.createElement('div');
  progressHeader.className = 'progress-header';

  const progress = root.ownerDocument.createElement('p');
  progress.className = 'progress';

  const progressTrack = root.ownerDocument.createElement('div');
  progressTrack.className = 'progress-track';
  progressTrack.setAttribute('aria-hidden', 'true');

  const progressFill = root.ownerDocument.createElement('div');
  progressFill.className = 'progress-fill';
  progressTrack.append(progressFill);
  progressHeader.append(progress, progressTrack);
  wrapper.append(progressHeader);

  const form = root.ownerDocument.createElement('form');
  const questionHost = root.ownerDocument.createElement('div');
  questionHost.className = 'question';

  const previous = root.ownerDocument.createElement('button');
  previous.type = 'button';
  previous.className = 'previous';
  previous.textContent = 'Назад';

  const next = root.ownerDocument.createElement('button');
  next.type = 'button';
  next.className = 'next';
  next.textContent = 'Далее';

  const submit = root.ownerDocument.createElement('button');
  submit.type = 'submit';
  submit.textContent = 'Отправить';
  submit.disabled = submitted;

  const actions = root.ownerDocument.createElement('div');
  actions.className = 'actions';
  actions.append(previous, next, submit);

  const status = root.ownerDocument.createElement('p');
  status.className = 'status';
  if (submitted) {
    status.hidden = false;
    status.textContent = 'Ответы уже отправлены.';
  } else {
    status.hidden = true;
  }

  const persist = (): void => {
    currentAnswers = mergeVisibleAnswer(form, questions[currentIndex]!, currentAnswers);
    onAnswersChange(currentAnswers);
  };

  const showQuestion = (): void => {
    const question = questions[currentIndex]!;
    progress.textContent = `Вопрос ${currentIndex + 1} из ${questions.length}`;
    progressFill.style.width = `${((currentIndex + 1) / questions.length) * 100}%`;
    previous.disabled = currentIndex === 0;
    next.disabled = currentIndex === questions.length - 1;
    questionHost.replaceChildren(
      createFieldset(root.ownerDocument, question, currentIndex + 1, currentAnswers),
    );
    if (question.type === 'order' && currentAnswers[question.id] === undefined) {
      persist();
    }
    if (grade) {
      applyGrade(form, grade);
    }
  };

  previous.addEventListener('click', () => {
    persist();
    if (currentIndex === 0) {
      return;
    }

    currentIndex -= 1;
    showQuestion();
  });
  next.addEventListener('click', () => {
    persist();
    if (currentIndex >= questions.length - 1) {
      return;
    }

    currentIndex += 1;
    showQuestion();
  });

  form.append(questionHost, actions, status);
  form.addEventListener('input', persist);
  form.addEventListener('change', persist);
  form.addEventListener('submit', (event) => {
    event.preventDefault();
    if (submitted) {
      return;
    }

    persist();
    void handleSubmit(
      form,
      document,
      currentAnswers,
      submit,
      status,
      submitUrl,
      attemptId,
      fullName,
      (result) => {
        grade = result;
        submitted = true;
        submit.disabled = true;
        onSubmitted?.();
        applyGrade(form, result);
      },
      () => {
        submitted = true;
        submit.disabled = true;
        onSubmitted?.();
      },
    );
  });

  showQuestion();
  wrapper.append(form);
  root.append(wrapper);
}

export function renderError(root: ShadowRoot, message: string): void {
  root.innerHTML = '';
  const style = root.ownerDocument.createElement('style');
  style.textContent = playerStyles;
  const status = root.ownerDocument.createElement('p');
  status.className = 'status error';
  status.textContent = message;
  const wrapper = root.ownerDocument.createElement('div');
  wrapper.className = 'player';
  wrapper.append(status);
  root.append(style, wrapper);
}

function createFieldset(
  ownerDocument: globalThis.Document,
  question: Question,
  questionNumber: number,
  answers: AnswerMap,
): HTMLFieldSetElement {
  const fieldset = ownerDocument.createElement('fieldset');
  fieldset.dataset.questionId = question.id;

  const legend = ownerDocument.createElement('legend');
  legend.className = 'visually-hidden';
  legend.textContent = `Вопрос ${questionNumber}`;
  fieldset.append(legend);

  fieldset.append(createPrompt(ownerDocument, question.prompt));

  if (question.type === 'open-text') {
    const input = ownerDocument.createElement('input');
    input.type = 'text';
    input.name = fieldName(question);
    input.autocomplete = 'off';
    input.maxLength = answerTextMaxLength;
    const stored = answers[question.id];
    if (typeof stored === 'string') {
      input.value = stored;
    }
    fieldset.append(input);
    return fieldset;
  }

  if (question.type === 'order') {
    fieldset.append(createSteps(ownerDocument, question, answers));
    return fieldset;
  }

  if (question.type === 'matching') {
    fieldset.append(createMatches(ownerDocument, question, answers));
    return fieldset;
  }

  const choices = ownerDocument.createElement('div');
  choices.className = 'choices';
  const stored = answers[question.id];

  for (const choice of question.choices) {
    const label = ownerDocument.createElement('label');
    const input = ownerDocument.createElement('input');
    input.type = question.type === 'multiple-choice' ? 'checkbox' : 'radio';
    input.name = fieldName(question);
    input.value = choice.id;
    input.checked = isChoiceSelected(stored, choice.id);
    label.append(input);
    appendChoiceText(ownerDocument, label, choice.text);
    choices.append(label);
  }

  fieldset.append(choices);
  return fieldset;
}

function createPrompt(ownerDocument: globalThis.Document, prompt: string): HTMLElement {
  const segments = splitCodeFences(prompt);
  if (!hasBlockCode(segments) && !hasInlineCode(segments)) {
    const element = ownerDocument.createElement('p');
    element.className = 'prompt';
    element.textContent = prompt;
    return element;
  }

  if (!hasBlockCode(segments)) {
    const element = ownerDocument.createElement('p');
    element.className = 'prompt';
    appendInlineInto(ownerDocument, element, segments);
    return element;
  }

  const element = ownerDocument.createElement('div');
  element.className = 'prompt';
  appendSegments(ownerDocument, element, segments, 'p');
  markTrailingAsk(element);
  return element;
}

function markTrailingAsk(prompt: HTMLElement): void {
  const last = prompt.lastElementChild;
  if (!(last instanceof HTMLParagraphElement)) {
    return;
  }

  if (!(last.previousElementSibling instanceof HTMLPreElement)) {
    return;
  }

  last.className = 'prompt-ask';
}

function appendChoiceText(
  ownerDocument: globalThis.Document,
  parent: HTMLElement,
  text: string,
): void {
  const wrapper = ownerDocument.createElement('span');
  wrapper.className = 'choice-text';
  const segments = splitCodeFences(text);
  if (!hasBlockCode(segments) && !hasInlineCode(segments)) {
    wrapper.textContent = text;
  } else if (!hasBlockCode(segments)) {
    appendInlineInto(ownerDocument, wrapper, segments);
  } else {
    appendSegments(ownerDocument, wrapper, segments, 'span');
  }

  parent.append(wrapper);
}

function appendSegments(
  ownerDocument: globalThis.Document,
  parent: ParentNode,
  segments: PromptSegment[],
  textTag: 'p' | 'span',
): void {
  let index = 0;
  while (index < segments.length) {
    const segment = segments[index]!;
    if (segment.kind === 'code') {
      const pre = ownerDocument.createElement('pre');
      const code = ownerDocument.createElement('code');
      code.textContent = segment.text;
      pre.append(code);
      parent.append(pre);
      index += 1;
      continue;
    }

    const run: PromptSegment[] = [];
    while (index < segments.length && segments[index]!.kind !== 'code') {
      run.push(segments[index]!);
      index += 1;
    }

    const text = ownerDocument.createElement(textTag);
    appendInlineInto(ownerDocument, text, run);
    parent.append(text);
  }
}

function appendInlineInto(
  ownerDocument: globalThis.Document,
  parent: ParentNode,
  segments: PromptSegment[],
): void {
  for (const segment of segments) {
    if (segment.kind === 'inline') {
      const code = ownerDocument.createElement('code');
      code.className = 'inline';
      code.textContent = segment.text;
      parent.append(code);
      continue;
    }

    if (segment.kind === 'text' && segment.text.length > 0) {
      parent.append(ownerDocument.createTextNode(segment.text));
    }
  }
}

function hasBlockCode(segments: PromptSegment[]): boolean {
  return segments.some((segment) => segment.kind === 'code');
}

function hasInlineCode(segments: PromptSegment[]): boolean {
  return segments.some((segment) => segment.kind === 'inline');
}

const DRAG_THRESHOLD_PX = 4;

function createMatches(
  ownerDocument: globalThis.Document,
  question: Question,
  answers: AnswerMap,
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
      slot.append(createMeaning(ownerDocument, choice));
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
      pool.append(createMeaning(ownerDocument, choice));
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

function createMeaning(ownerDocument: globalThis.Document, choice: Choice): HTMLDivElement {
  const card = ownerDocument.createElement('div');
  card.className = 'match-meaning';
  card.dataset.choiceId = choice.id;
  card.setAttribute('role', 'listitem');
  card.tabIndex = 0;
  appendChoiceText(ownerDocument, card, choice.text);
  const text = card.querySelector('.choice-text')?.textContent?.trim() ?? choice.text;
  card.setAttribute('aria-label', text);
  return card;
}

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
    if (drag?.active) {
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
    if (event.button !== 0) {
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
    setMatchDropTarget(list, null);

    if (!state.active || !state.placeholder) {
      return;
    }

    const pool = matchPool(list);
    const source = state.placeholder.parentElement;
    state.placeholder.remove();
    resetMeaningStyle(state.card);

    if (!pool) {
      return;
    }

    if (cancel) {
      source?.append(state.card);
      return;
    }

    const destination = hitMatchTarget(list, event.clientX, event.clientY);
    if (destination?.classList.contains('match-slot')) {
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
  for (const slot of matchSlots(list)) {
    if (pointInRect(slot.getBoundingClientRect(), clientX, clientY)) {
      return slot;
    }
  }

  const pool = matchPool(list);
  if (pool && pointInRect(pool.getBoundingClientRect(), clientX, clientY)) {
    return pool;
  }

  return null;
}

function pointInRect(rect: DOMRect, x: number, y: number): boolean {
  return x >= rect.left && x <= rect.right && y >= rect.top && y <= rect.bottom;
}

function setMatchDropTarget(list: HTMLElement, target: HTMLElement | null): void {
  for (const current of list.querySelectorAll('.is-drop-target')) {
    current.classList.remove('is-drop-target');
  }

  target?.classList.add('is-drop-target');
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

function createSteps(
  ownerDocument: globalThis.Document,
  question: Question,
  answers: AnswerMap,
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
    list.append(createStep(ownerDocument, choice, index, steps.length));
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
): HTMLDivElement {
  const row = ownerDocument.createElement('div');
  row.className = 'step';
  row.dataset.stepId = choice.id;
  row.setAttribute('role', 'listitem');
  row.tabIndex = 0;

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
    if (drag?.active) {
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
    if (event.button !== 0) {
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

function capturePointer(element: HTMLElement, pointerId: number): void {
  try {
    element.setPointerCapture(pointerId);
  } catch {
    return;
  }
}

function releasePointer(element: HTMLElement, pointerId: number): void {
  try {
    if (element.hasPointerCapture(pointerId)) {
      element.releasePointerCapture(pointerId);
    }
  } catch {
    return;
  }
}

function fieldName(question: { id: string; type: string }): string {
  return `${question.id}::${question.type}`;
}

function isChoiceSelected(stored: AnswerValue | undefined, choiceId: string): boolean {
  if (Array.isArray(stored)) {
    return stored.includes(choiceId);
  }

  return stored === choiceId;
}

function mergeVisibleAnswer(
  form: HTMLFormElement,
  question: Question,
  answers: AnswerMap,
): AnswerMap {
  const next: AnswerMap = { ...answers };
  const value = readVisibleAnswer(form, question);
  if (value === undefined) {
    delete next[question.id];
  } else {
    next[question.id] = value;
  }

  return next;
}

function readVisibleAnswer(form: HTMLFormElement, question: Question): AnswerValue | undefined {
  if (question.type === 'matching') {
    const fieldset = form.querySelector(`[data-question-id="${cssEscape(question.id)}"]`);
    if (!(fieldset instanceof HTMLElement)) {
      return undefined;
    }

    const values = [...fieldset.querySelectorAll('.match-slot')].map((slot) => {
      const id =
        slot instanceof HTMLElement
          ? slot.querySelector<HTMLElement>('[data-choice-id]')?.dataset.choiceId
          : undefined;
      return id ?? '';
    });
    if (values.length === 0 || values.every((id) => id.length === 0)) {
      return undefined;
    }

    return values;
  }

  if (question.type === 'order') {
    const fieldset = form.querySelector(`[data-question-id="${cssEscape(question.id)}"]`);
    if (!(fieldset instanceof HTMLElement)) {
      return undefined;
    }

    const ids = [...fieldset.querySelectorAll('[data-step-id]')].flatMap((row) => {
      const id = row instanceof HTMLElement ? row.dataset.stepId : undefined;
      return id ? [id] : [];
    });
    return ids.length > 0 ? ids : undefined;
  }

  const data = new FormData(form);
  if (question.type === 'multiple-choice') {
    const values = data
      .getAll(fieldName(question))
      .filter((value): value is string => typeof value === 'string');
    return values.length > 0 ? values : undefined;
  }

  const value = data.get(fieldName(question));
  if (typeof value === 'string' && value.length > 0) {
    return value;
  }

  return undefined;
}

async function handleSubmit(
  _form: HTMLFormElement,
  document: TestDocument,
  answers: AnswerMap,
  submit: HTMLButtonElement,
  status: HTMLParagraphElement,
  submitUrl: string | null,
  attemptId: string | null,
  fullName: string | null,
  onGrade: (result: GradeResult) => void,
  onAlreadySubmitted: () => void,
): Promise<void> {
  if (!submitUrl) {
    const answered = Object.keys(answers).length;
    status.hidden = false;
    status.classList.remove('error');
    status.textContent =
      `На этом устройстве записано ${answered} из ${document.questions.length} ответов. ` +
      'Этот режим не отправляет результаты в StepInDev Quiz.';
    return;
  }

  submit.disabled = true;
  status.hidden = false;
  status.classList.remove('error');
  status.textContent = 'Отправка…';

  try {
    const response = await fetch(submitUrl, {
      method: 'POST',
      credentials: 'same-origin',
      headers: {
        Accept: 'application/json',
        'Content-Type': 'application/json',
      },
      body: JSON.stringify(toSubmission(document, answers, attemptId, fullName)),
    });

    if (response.status === 409) {
      status.textContent = 'Вы уже отправили ответы по этой попытке.';
      onAlreadySubmitted();
      return;
    }

    if (!response.ok) {
      throw new Error(`Не удалось отправить ответы (${response.status}).`);
    }

    const result = parseGradeResult(await response.json());
    status.textContent = `Результат: ${result.correct} из ${result.total}.`;
    onGrade(result);
  } catch (error) {
    status.classList.add('error');
    status.textContent = error instanceof Error ? error.message : 'Не удалось отправить ответы.';
    submit.disabled = false;
  }
}

function toSubmission(
  document: TestDocument,
  answers: AnswerMap,
  attemptId: string | null,
  fullName: string | null,
): { answers: unknown[]; attemptId?: string; fullName?: string } {
  const payload: { answers: unknown[]; attemptId?: string; fullName?: string } = {
    answers: document.questions.map((question) => {
      const value = answers[question.id];
      if (question.type === 'open-text') {
        return {
          questionId: question.id,
          text: typeof value === 'string' ? value : '',
        };
      }

      const rawIds = Array.isArray(value) ? value : typeof value === 'string' ? [value] : [];
      const choiceIds =
        question.type === 'matching' ? rawIds.filter((id) => id.length > 0) : rawIds;
      return { questionId: question.id, choiceIds };
    }),
  };

  if (attemptId) {
    payload.attemptId = attemptId;
  }

  if (fullName) {
    payload.fullName = fullName;
  }

  return payload;
}

function parseGradeResult(value: unknown): GradeResult {
  if (typeof value !== 'object' || value === null) {
    throw new Error('Не удалось прочитать результат.');
  }

  const record = value as Record<string, unknown>;
  if (typeof record.correct !== 'number' || typeof record.total !== 'number') {
    throw new Error('Не удалось прочитать результат.');
  }

  const questions = Array.isArray(record.questions)
    ? record.questions.flatMap((item) => {
        if (typeof item !== 'object' || item === null) {
          return [];
        }

        const grade = item as Record<string, unknown>;
        if (typeof grade.questionId !== 'string' || typeof grade.isCorrect !== 'boolean') {
          return [];
        }

        return [{ questionId: grade.questionId, isCorrect: grade.isCorrect }];
      })
    : [];

  return { correct: record.correct, total: record.total, questions };
}

function applyGrade(form: HTMLFormElement, result: GradeResult): void {
  for (const item of result.questions) {
    const fieldset = form.querySelector(`[data-question-id="${cssEscape(item.questionId)}"]`);
    if (!(fieldset instanceof HTMLFieldSetElement)) {
      continue;
    }

    fieldset.classList.toggle('correct', item.isCorrect);
    fieldset.classList.toggle('incorrect', !item.isCorrect);
  }
}

function cssEscape(value: string): string {
  if (typeof CSS !== 'undefined' && typeof CSS.escape === 'function') {
    return CSS.escape(value);
  }

  return value.replace(/\\/g, '\\\\').replace(/"/g, '\\"');
}
