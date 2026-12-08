import type { Question, TestDocument } from '../document';

export type AnswerValue = string | string[];
export type AnswerMap = Record<string, AnswerValue>;

export interface QuestionGrade {
  questionId: string;
  isCorrect: boolean;
  earnedPoints?: number;
  totalPoints?: number;
}

export interface GradeResult {
  correct: number;
  total: number;
  questions: QuestionGrade[];
}

/** Empty matching slot in a slot-aligned ChoiceIds payload (`Guid.Empty`). */
export const emptyMatchingChoiceId = '00000000-0000-0000-0000-000000000000';

export function fieldName(question: { id: string; type: string }): string {
  return `${question.id}::${question.type}`;
}

export function isChoiceSelected(stored: AnswerValue | undefined, choiceId: string): boolean {
  if (Array.isArray(stored)) {
    return stored.includes(choiceId);
  }

  return stored === choiceId;
}

export function mergeVisibleAnswer(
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

export async function handleSubmit(
  _form: HTMLFormElement,
  document: TestDocument,
  answers: AnswerMap,
  submit: HTMLButtonElement,
  status: HTMLParagraphElement,
  submitUrl: string | null,
  attemptId: string | null,
  fullName: string | null,
  focusLossCount: number,
  onGrade: () => void,
  onAlreadySubmitted: () => void,
  currentQuestion?: number | null,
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
      body: JSON.stringify(
        toSubmission(document, answers, attemptId, fullName, focusLossCount, currentQuestion),
      ),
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
    status.textContent = formatGradeStatus(result, document.questions.length);
    onGrade();
  } catch {
    status.classList.add('error');
    status.textContent = 'Не удалось отправить ответы.';
    submit.disabled = false;
  }
}

/** `correct`/`total` on the grade are points; show both metrics when any question is worth more than 1. */
export function formatGradeStatus(result: GradeResult, questionCount: number): string {
  if (result.total > questionCount) {
    const correctCount = result.questions.reduce(
      (count, question) => count + (question.isCorrect ? 1 : 0),
      0,
    );
    const partialCount = result.questions.reduce(
      (count, question) => count + (isPartialCredit(question) ? 1 : 0),
      0,
    );
    const summary =
      partialCount > 0
        ? `Верно: ${correctCount} из ${questionCount}, частично: ${partialCount}.`
        : `Верно: ${correctCount} из ${questionCount}.`;
    return `${summary} Баллы: ${result.correct} из ${result.total}.`;
  }

  return `Результат: ${result.correct} из ${result.total}.`;
}

/** True when some points were earned but the answer is not fully correct. */
export function isPartialCredit(
  grade: Pick<QuestionGrade, 'isCorrect' | 'earnedPoints' | 'totalPoints'>,
  fallbackTotalPoints?: number,
): boolean {
  if (grade.isCorrect || typeof grade.earnedPoints !== 'number' || grade.earnedPoints <= 0) {
    return false;
  }

  const totalPoints =
    typeof grade.totalPoints === 'number' && grade.totalPoints > 0
      ? grade.totalPoints
      : fallbackTotalPoints;
  return typeof totalPoints !== 'number' || totalPoints <= 0 || grade.earnedPoints < totalPoints;
}

export function toSubmission(
  document: TestDocument,
  answers: AnswerMap,
  attemptId: string | null,
  fullName: string | null,
  focusLossCount: number,
  currentQuestion?: number | null,
): {
  answers: unknown[];
  attemptId?: string;
  fullName?: string;
  focusLossCount: number;
  currentQuestion?: number;
} {
  const payload: {
    answers: unknown[];
    attemptId?: string;
    fullName?: string;
    focusLossCount: number;
    currentQuestion?: number;
  } = {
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
        question.type === 'matching'
          ? rawIds.map((id) => (id.length > 0 ? id : emptyMatchingChoiceId))
          : rawIds;
      return { questionId: question.id, choiceIds };
    }),
    focusLossCount: Math.max(0, Math.floor(focusLossCount)),
  };

  if (attemptId) {
    payload.attemptId = attemptId;
  }

  if (fullName) {
    payload.fullName = fullName;
  }

  if (
    typeof currentQuestion === 'number' &&
    Number.isInteger(currentQuestion) &&
    currentQuestion >= 1
  ) {
    payload.currentQuestion = currentQuestion;
  }

  return payload;
}

export function parseGradeResult(value: unknown): GradeResult {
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

        const parsed: QuestionGrade = {
          questionId: grade.questionId,
          isCorrect: grade.isCorrect,
        };
        const earnedPoints = parseOptionalNonNegativeNumber(grade.earnedPoints);
        const totalPoints = parseOptionalNonNegativeNumber(grade.totalPoints);
        if (earnedPoints !== undefined) {
          parsed.earnedPoints = earnedPoints;
        }
        if (totalPoints !== undefined) {
          parsed.totalPoints = totalPoints;
        }

        return [parsed];
      })
    : [];

  return { correct: record.correct, total: record.total, questions };
}

function parseOptionalNonNegativeNumber(value: unknown): number | undefined {
  return typeof value === 'number' && Number.isFinite(value) && value >= 0 ? value : undefined;
}

function cssEscape(value: string): string {
  if (typeof CSS !== 'undefined' && typeof CSS.escape === 'function') {
    return CSS.escape(value);
  }

  return value.replace(/\\/g, '\\\\').replace(/"/g, '\\"');
}
