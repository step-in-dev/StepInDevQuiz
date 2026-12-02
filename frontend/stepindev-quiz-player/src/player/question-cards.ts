import { answerTextMaxLength } from '../attempt-limits';
import type { Choice, Question } from '../document';
import { fieldName } from './answers';
import { appendChoiceText } from './prompt-dom';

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
  appendChoiceText(ownerDocument, row, text);
  return row;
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
): HTMLInputElement {
  const input = ownerDocument.createElement('input');
  input.type = 'text';
  input.name = fieldName(question);
  input.autocomplete = 'off';
  input.maxLength = answerTextMaxLength;
  input.value = value;
  return input;
}
