import { answerTextMaxLength } from '../attempt-limits';
import type { Choice, Question } from '../document';
import { fieldName } from './answers';
import { appendChoiceText, createMatchTermSpan } from './prompt-dom';
import { splitStepIndent } from './step-indent';

export function createStepCard(
  ownerDocument: globalThis.Document,
  text: string,
  extraClass?: string,
): HTMLDivElement {
  const row = ownerDocument.createElement('div');
  row.className = extraClass ? `step ${extraClass}` : 'step';
  row.setAttribute('role', 'listitem');

  const rail = ownerDocument.createElement('div');
  rail.className = 'step-rail';
  const grip = ownerDocument.createElement('span');
  grip.className = 'step-grip';
  grip.setAttribute('aria-hidden', 'true');
  grip.textContent = '⠿';
  rail.append(grip);
  row.append(rail);
  const { indent, body } = splitStepIndent(text);
  const choiceText = appendChoiceText(ownerDocument, row, body);
  if (choiceText.classList.contains('is-code-only')) {
    row.classList.add('is-code-step');
  }
  if (indent > 0) {
    choiceText.dataset.indent = String(indent);
    choiceText.style.setProperty('--step-indent', String(indent));
  }
  return row;
}

export function createMatchTerm(ownerDocument: globalThis.Document, text: string): HTMLSpanElement {
  return createMatchTermSpan(ownerDocument, text);
}

export function markCodeStepList(list: HTMLElement): void {
  const steps = [...list.children].filter((child) => child.classList.contains('step'));
  if (steps.length > 0 && steps.every((step) => step.classList.contains('is-code-step'))) {
    list.classList.add('is-code-steps');
  }
}

export function createMeaningCard(
  ownerDocument: globalThis.Document,
  text: string,
  extraClass?: string,
): HTMLDivElement {
  const card = ownerDocument.createElement('div');
  card.className = extraClass ? `match-meaning ${extraClass}` : 'match-meaning';
  appendChoiceText(ownerDocument, card, text);
  return card;
}

export function createChoiceLabel(
  ownerDocument: globalThis.Document,
  question: Question,
  choice: Choice,
  checked: boolean,
): HTMLLabelElement {
  const label = ownerDocument.createElement('label');
  const input = ownerDocument.createElement('input');
  input.type = question.type === 'multiple-choice' ? 'checkbox' : 'radio';
  input.name = fieldName(question);
  input.value = choice.id;
  input.checked = checked;
  label.append(input);
  appendChoiceText(ownerDocument, label, choice.text);
  return label;
}

export function createOpenTextInput(
  ownerDocument: globalThis.Document,
  question: Question,
  value: string,
  options?: { showHint?: boolean },
): HTMLInputElement | HTMLTextAreaElement | HTMLDivElement {
  if (question.openTextInput === 'multiline') {
    const wrap = ownerDocument.createElement('div');
    wrap.className = 'open-text-multiline-wrap';
    const input = ownerDocument.createElement('textarea');
    input.name = fieldName(question);
    input.maxLength = answerTextMaxLength;
    input.rows = 4;
    input.spellcheck = false;
    input.autocomplete = 'off';
    input.className = 'open-text-multiline';
    input.value = value;
    wrap.append(input);
    if (options?.showHint !== false) {
      const hint = ownerDocument.createElement('p');
      hint.className = 'open-text-multiline-hint';
      hint.textContent = 'Если вывод в несколько строк — пишите построчно';
      wrap.append(hint);
    }
    return wrap;
  }

  const input = ownerDocument.createElement('input');
  input.type = 'text';
  input.name = fieldName(question);
  input.autocomplete = 'off';
  input.maxLength = answerTextMaxLength;
  input.value = value;
  if (question.openTextInput === 'numeric') {
    input.inputMode = 'decimal';
  }

  return input;
}

export function openTextControl(root: HTMLElement): HTMLInputElement | HTMLTextAreaElement | null {
  if (root instanceof HTMLInputElement || root instanceof HTMLTextAreaElement) {
    return root;
  }

  return root.querySelector('textarea, input[type="text"]');
}
