import type { Question } from '../document';
import {
  createChoiceLabel,
  createMeaningCard,
  createOpenTextInput,
  createStepCard,
  openTextControl,
} from './question-cards';

export type ReviewOverlay =
  | {
      kind: 'wrong';
      variant: 'choice';
      choiceId: string;
      badge: string;
    }
  | {
      kind: 'correct';
      variant: 'choice';
      choiceIds: string[];
    }
  | {
      kind: 'wrong';
      variant: 'text';
      text: string;
      caption: string;
    }
  | {
      kind: 'correct';
      variant: 'text';
      text: string;
    }
  | {
      kind: 'wrong';
      variant: 'order';
      sequence: string[];
      caption: string;
    }
  | {
      kind: 'correct';
      variant: 'order';
      sequence: string[];
    }
  | {
      kind: 'wrong';
      variant: 'matching';
      termMatches: Array<{ text: string; badge: string } | null>;
    }
  | {
      kind: 'correct';
      variant: 'matching';
      matches: string[];
    };

export function paintReviewOverlay(
  ownerDocument: globalThis.Document,
  fieldset: HTMLFieldSetElement,
  question: Question,
  overlay: ReviewOverlay,
): void {
  if (question.type === 'open-text' && overlay.variant === 'text') {
    paintOpenTextOverlay(ownerDocument, fieldset, question, overlay);
    return;
  }

  if (question.type === 'order' && overlay.variant === 'order') {
    paintOrderOverlay(ownerDocument, fieldset, overlay);
    return;
  }

  if (question.type === 'matching' && overlay.variant === 'matching') {
    paintMatchingOverlay(ownerDocument, fieldset, question, overlay);
    return;
  }

  if (
    (question.type === 'single-choice' || question.type === 'multiple-choice') &&
    overlay.variant === 'choice'
  ) {
    paintChoiceOverlay(ownerDocument, fieldset, question, overlay);
  }
}

function paintOpenTextOverlay(
  ownerDocument: globalThis.Document,
  fieldset: HTMLFieldSetElement,
  question: Question,
  overlay: Extract<ReviewOverlay, { variant: 'text' }>,
): void {
  const field = createOpenTextInput(ownerDocument, question, overlay.text, { showHint: false });
  const input = openTextControl(field);
  if (input) {
    input.readOnly = true;
    input.classList.add(overlay.kind === 'wrong' ? 'is-review-wrong' : 'is-review-correct');
  }
  fieldset.append(field);
  if (overlay.kind === 'wrong') {
    fieldset.append(reviewCaption(ownerDocument, overlay.caption));
  }
}

function paintOrderOverlay(
  ownerDocument: globalThis.Document,
  fieldset: HTMLFieldSetElement,
  overlay: Extract<ReviewOverlay, { variant: 'order' }>,
): void {
  const list = ownerDocument.createElement('div');
  list.className = 'steps';
  list.setAttribute('role', 'list');
  const tone = overlay.kind === 'wrong' ? 'is-review-wrong' : 'is-review-correct';
  for (const text of overlay.sequence) {
    list.append(createStepCard(ownerDocument, text, tone));
  }

  fieldset.append(list);
  if (overlay.kind === 'wrong') {
    fieldset.append(reviewCaption(ownerDocument, overlay.caption));
  }
}

function paintMatchingOverlay(
  ownerDocument: globalThis.Document,
  fieldset: HTMLFieldSetElement,
  question: Question,
  overlay: Extract<ReviewOverlay, { variant: 'matching' }>,
): void {
  const list = ownerDocument.createElement('div');
  list.className = 'matches';
  list.setAttribute('role', 'group');
  for (const [index, term] of question.terms.entries()) {
    const row = ownerDocument.createElement('div');
    row.className = 'match';
    const termText = ownerDocument.createElement('span');
    termText.className = 'match-term';
    termText.textContent = term;
    const slot = ownerDocument.createElement('div');
    slot.className = 'match-slot';
    if (overlay.kind === 'wrong') {
      const match = overlay.termMatches[index];
      if (match) {
        slot.append(reviewMatchCard(ownerDocument, match.text, 'is-review-wrong', match.badge));
      }
    } else {
      const text = overlay.matches[index];
      if (text) {
        slot.append(reviewMatchCard(ownerDocument, text, 'is-review-correct'));
      }
    }

    row.append(termText, slot);
    list.append(row);
  }

  const pool = ownerDocument.createElement('div');
  pool.className = 'match-pool';
  pool.hidden = true;
  list.append(pool);
  fieldset.append(list);
}

function paintChoiceOverlay(
  ownerDocument: globalThis.Document,
  fieldset: HTMLFieldSetElement,
  question: Question,
  overlay: Extract<ReviewOverlay, { variant: 'choice' }>,
): void {
  const choices = ownerDocument.createElement('div');
  choices.className = 'choices';
  for (const choice of question.choices) {
    const checked =
      overlay.kind === 'wrong'
        ? choice.id === overlay.choiceId
        : overlay.choiceIds.includes(choice.id);
    const label = createChoiceLabel(ownerDocument, question, choice, checked);
    if (overlay.kind === 'wrong' && choice.id === overlay.choiceId) {
      label.classList.add('is-review-wrong');
      label.append(reviewPill(ownerDocument, overlay.badge));
    } else if (overlay.kind === 'correct' && overlay.choiceIds.includes(choice.id)) {
      label.classList.add('is-review-correct');
    }

    choices.append(label);
  }

  fieldset.append(choices);
}

function reviewPill(ownerDocument: globalThis.Document, text: string): HTMLElement {
  const pill = ownerDocument.createElement('span');
  pill.className = 'review-pill';
  pill.textContent = text;
  return pill;
}

function reviewCaption(ownerDocument: globalThis.Document, text: string): HTMLElement {
  const caption = ownerDocument.createElement('p');
  caption.className = 'review-caption';
  caption.textContent = text;
  return caption;
}

function reviewMatchCard(
  ownerDocument: globalThis.Document,
  text: string,
  tone: 'is-review-wrong' | 'is-review-correct',
  badge?: string,
): HTMLElement {
  const card = createMeaningCard(ownerDocument, text, tone);
  if (badge) {
    card.append(reviewPill(ownerDocument, badge));
  }

  return card;
}
