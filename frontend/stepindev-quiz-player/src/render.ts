import { splitCodeFences, type PromptSegment } from './code-fences';
import type { Choice, Question, TestDocument } from './document';
import { identityPresentation, isPermutation, presentQuestions, type Presentation } from './order';
import { playerStyles } from './styles';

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
  previous.textContent = 'Previous';

  const next = root.ownerDocument.createElement('button');
  next.type = 'button';
  next.className = 'next';
  next.textContent = 'Next';

  const submit = root.ownerDocument.createElement('button');
  submit.type = 'submit';
  submit.textContent = 'Submit';

  const actions = root.ownerDocument.createElement('div');
  actions.className = 'actions';
  actions.append(previous, next, submit);

  const status = root.ownerDocument.createElement('p');
  status.className = 'status';
  status.hidden = true;

  const persist = (): void => {
    currentAnswers = mergeVisibleAnswer(form, questions[currentIndex]!, currentAnswers);
    onAnswersChange(currentAnswers);
  };

  const showQuestion = (): void => {
    const question = questions[currentIndex]!;
    progress.textContent = `Question ${currentIndex + 1} of ${questions.length}`;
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
    persist();
    void handleSubmit(form, document, currentAnswers, submit, status, submitUrl, (result) => {
      grade = result;
      applyGrade(form, result);
    });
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
  legend.textContent = `Question ${questionNumber}`;
  fieldset.append(legend);

  fieldset.append(createPrompt(ownerDocument, question.prompt));

  if (question.type === 'open-text') {
    const input = ownerDocument.createElement('input');
    input.type = 'text';
    input.name = fieldName(question);
    input.autocomplete = 'off';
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

function createSteps(
  ownerDocument: globalThis.Document,
  question: Question,
  answers: AnswerMap,
): HTMLDivElement {
  const list = ownerDocument.createElement('div');
  list.className = 'steps';
  for (const [index, choice] of orderedSteps(question, answers).entries()) {
    list.append(createStep(ownerDocument, choice, index, question.choices.length));
  }

  return list;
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

  const actions = ownerDocument.createElement('div');
  actions.className = 'step-actions';

  const up = ownerDocument.createElement('button');
  up.type = 'button';
  up.className = 'step-up';
  up.textContent = 'Up';
  up.setAttribute('aria-label', 'Move up');
  up.disabled = index === 0;
  up.addEventListener('click', () => moveStep(row, -1));

  const down = ownerDocument.createElement('button');
  down.type = 'button';
  down.className = 'step-down';
  down.textContent = 'Down';
  down.setAttribute('aria-label', 'Move down');
  down.disabled = index === total - 1;
  down.addEventListener('click', () => moveStep(row, 1));

  actions.append(up, down);
  row.append(actions);
  appendChoiceText(ownerDocument, row, choice.text);
  return row;
}

function moveStep(row: HTMLElement, delta: number): void {
  const list = row.parentElement;
  if (!(list instanceof HTMLElement)) {
    return;
  }

  const rows = [...list.children];
  const index = rows.indexOf(row);
  const target = index + delta;
  if (index < 0 || target < 0 || target >= rows.length) {
    return;
  }

  const reference = delta < 0 ? rows[target]! : rows[target]!.nextSibling;
  list.insertBefore(row, reference);
  refreshStepButtons(list);
  list.dispatchEvent(new Event('change', { bubbles: true }));
}

function refreshStepButtons(list: HTMLElement): void {
  const rows = [...list.children];
  rows.forEach((child, index) => {
    const up = child.querySelector('.step-up');
    const down = child.querySelector('.step-down');
    if (up instanceof HTMLButtonElement) {
      up.disabled = index === 0;
    }

    if (down instanceof HTMLButtonElement) {
      down.disabled = index === rows.length - 1;
    }
  });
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

function mergeVisibleAnswer(form: HTMLFormElement, question: Question, answers: AnswerMap): AnswerMap {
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
    const values = data.getAll(fieldName(question)).filter((value): value is string => typeof value === 'string');
    return values.length > 0 ? values : undefined;
  }

  const value = data.get(fieldName(question));
  if (typeof value === 'string' && value.length > 0) {
    return value;
  }

  return undefined;
}

async function handleSubmit(
  form: HTMLFormElement,
  document: TestDocument,
  answers: AnswerMap,
  submit: HTMLButtonElement,
  status: HTMLParagraphElement,
  submitUrl: string | null,
  onGrade: (result: GradeResult) => void,
): Promise<void> {
  if (!submitUrl) {
    const answered = Object.keys(answers).length;
    status.hidden = false;
    status.classList.remove('error');
    status.textContent =
      `Recorded ${answered} of ${document.questions.length} answers on this device. ` +
      'This runtime does not send results to StepInDev Quiz.';
    return;
  }

  submit.disabled = true;
  status.hidden = false;
  status.classList.remove('error');
  status.textContent = 'Submitting…';

  try {
    const response = await fetch(submitUrl, {
      method: 'POST',
      credentials: 'same-origin',
      headers: {
        Accept: 'application/json',
        'Content-Type': 'application/json',
      },
      body: JSON.stringify(toSubmission(document, answers)),
    });

    if (!response.ok) {
      throw new Error(`Failed to submit answers (${response.status}).`);
    }

    const result = parseGradeResult(await response.json());
    status.textContent = `You scored ${result.correct} of ${result.total}.`;
    onGrade(result);
  } catch (error) {
    status.classList.add('error');
    status.textContent = error instanceof Error ? error.message : 'Could not submit answers.';
  } finally {
    submit.disabled = false;
  }
}

function toSubmission(document: TestDocument, answers: AnswerMap): { answers: unknown[] } {
  return {
    answers: document.questions.map((question) => {
      const value = answers[question.id];
      if (question.type === 'open-text') {
        return {
          questionId: question.id,
          text: typeof value === 'string' ? value : '',
        };
      }

      const choiceIds = Array.isArray(value) ? value : typeof value === 'string' ? [value] : [];
      return { questionId: question.id, choiceIds };
    }),
  };
}

function parseGradeResult(value: unknown): GradeResult {
  if (typeof value !== 'object' || value === null) {
    throw new Error('Could not read the score.');
  }

  const record = value as Record<string, unknown>;
  if (typeof record.correct !== 'number' || typeof record.total !== 'number') {
    throw new Error('Could not read the score.');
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
