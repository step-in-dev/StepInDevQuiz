import type { TestDocument } from './document';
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

  const form = root.ownerDocument.createElement('form');
  const list = root.ownerDocument.createElement('ol');

  for (const question of document.questions) {
    const item = root.ownerDocument.createElement('li');
    const fieldset = root.ownerDocument.createElement('fieldset');
    fieldset.dataset.questionId = question.id;
    const legend = root.ownerDocument.createElement('legend');
    legend.textContent = question.prompt;
    fieldset.append(legend);

    if (question.type === 'open-text') {
      const input = root.ownerDocument.createElement('input');
      input.type = 'text';
      input.name = fieldName(question);
      input.autocomplete = 'off';
      const stored = answers[question.id];
      if (typeof stored === 'string') {
        input.value = stored;
      }
      fieldset.append(input);
    } else {
      const choices = root.ownerDocument.createElement('div');
      choices.className = 'choices';
      const stored = answers[question.id];

      for (const choice of question.choices) {
        const label = root.ownerDocument.createElement('label');
        const input = root.ownerDocument.createElement('input');
        input.type = question.type === 'multiple-choice' ? 'checkbox' : 'radio';
        input.name = fieldName(question);
        input.value = choice.id;
        input.checked = isChoiceSelected(stored, choice.id);
        label.append(input, root.ownerDocument.createTextNode(choice.text));
        choices.append(label);
      }

      fieldset.append(choices);
    }

    item.append(fieldset);
    list.append(item);
  }

  const submit = root.ownerDocument.createElement('button');
  submit.type = 'submit';
  submit.textContent = 'Submit';

  const status = root.ownerDocument.createElement('p');
  status.className = 'status';
  status.hidden = true;

  form.append(list, submit, status);
  form.addEventListener('input', () => {
    onAnswersChange(readAnswers(form, document));
  });
  form.addEventListener('change', () => {
    onAnswersChange(readAnswers(form, document));
  });
  form.addEventListener('submit', (event) => {
    event.preventDefault();
    const current = readAnswers(form, document);
    onAnswersChange(current);
    void handleSubmit(form, document, current, submit, status, submitUrl);
  });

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

function fieldName(question: { id: string; type: string }): string {
  return `${question.id}::${question.type}`;
}

function isChoiceSelected(stored: AnswerValue | undefined, choiceId: string): boolean {
  if (Array.isArray(stored)) {
    return stored.includes(choiceId);
  }

  return stored === choiceId;
}

function readAnswers(form: HTMLFormElement, document: TestDocument): AnswerMap {
  const data = new FormData(form);
  const answers: AnswerMap = {};

  for (const question of document.questions) {
    if (question.type === 'multiple-choice') {
      const values = data.getAll(fieldName(question)).filter((value): value is string => typeof value === 'string');
      if (values.length > 0) {
        answers[question.id] = values;
      }
    } else {
      const value = data.get(fieldName(question));
      if (typeof value === 'string' && value.length > 0) {
        answers[question.id] = value;
      }
    }
  }

  return answers;
}

async function handleSubmit(
  form: HTMLFormElement,
  document: TestDocument,
  answers: AnswerMap,
  submit: HTMLButtonElement,
  status: HTMLParagraphElement,
  submitUrl: string | null,
): Promise<void> {
  if (!submitUrl) {
    const answered = Object.keys(answers).length;
    status.hidden = false;
    status.classList.remove('error');
    status.textContent =
      `Recorded ${answered} of ${document.questions.length} answers on this device. ` +
      'This runtime does not send results to StepInDev Tests.';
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
    applyGrade(form, result);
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
