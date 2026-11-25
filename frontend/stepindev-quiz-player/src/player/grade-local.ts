import type { AnswerKeyEntry, Question, TestDocument } from '../document';
import type { AnswerMap, AnswerValue, GradeResult, QuestionGrade } from './answers';

/** Local grader for practice mode when there is no submit URL. Mirrors QuizTakingService.GradeQuiz. */
export function gradeLocally(document: TestDocument, answers: AnswerMap): GradeResult {
  const key = document.answerKey;
  if (!key || key.length === 0) {
    throw new Error('Нет ключа ответов для проверки.');
  }

  const keyById = new Map(key.map((entry) => [entry.questionId, entry]));
  const questions: QuestionGrade[] = [];
  let earnedPoints = 0;
  let totalPoints = 0;

  for (const question of document.questions) {
    const entry = keyById.get(question.id);
    if (!entry) {
      throw new Error(`В ключе ответов нет вопроса ${question.id}.`);
    }

    totalPoints += entry.points;
    const isCorrect = gradeQuestion(question, entry, answers[question.id]);
    if (isCorrect) {
      earnedPoints += entry.points;
    }

    questions.push({ questionId: question.id, isCorrect });
  }

  return { correct: earnedPoints, total: totalPoints, questions };
}

function gradeQuestion(
  question: Question,
  entry: AnswerKeyEntry,
  answer: AnswerValue | undefined,
): boolean {
  switch (question.type) {
    case 'single-choice':
      return gradeSingleChoice(entry, answer);
    case 'multiple-choice':
      return gradeMultipleChoice(entry, answer);
    case 'open-text':
      return gradeOpenText(entry, answer);
    case 'order':
    case 'matching':
      return gradeSequence(entry, answer);
    default:
      return false;
  }
}

function gradeSingleChoice(entry: AnswerKeyEntry, answer: AnswerValue | undefined): boolean {
  const correct = entry.correctChoiceIds;
  if (correct?.length !== 1) {
    return false;
  }

  return typeof answer === 'string' && answer === correct[0];
}

function gradeMultipleChoice(entry: AnswerKeyEntry, answer: AnswerValue | undefined): boolean {
  const correct = entry.correctChoiceIds;
  if (!correct || correct.length === 0) {
    return false;
  }

  const selected = Array.isArray(answer) ? answer : answer === undefined ? [] : [answer];
  if (selected.length !== correct.length) {
    return false;
  }

  const selectedSet = new Set(selected);
  return correct.every((id) => selectedSet.has(id)) && selected.every((id) => correct.includes(id));
}

function gradeOpenText(entry: AnswerKeyEntry, answer: AnswerValue | undefined): boolean {
  if (typeof answer !== 'string' || entry.acceptedAnswer === undefined) {
    return false;
  }

  return equalsIgnoreCase(answer.trim(), entry.acceptedAnswer.trim());
}

function gradeSequence(entry: AnswerKeyEntry, answer: AnswerValue | undefined): boolean {
  const expected = entry.sequence;
  if (!expected || !Array.isArray(answer) || answer.length !== expected.length) {
    return false;
  }

  return expected.every((id, index) => answer[index] === id);
}

/**
 * Match C# string.Equals(..., StringComparison.OrdinalIgnoreCase) for BMP text.
 * Uses simple per-code-unit case mapping so «ß»≠«ss» and ligatures stay unequal.
 */
export function equalsIgnoreCase(left: string, right: string): boolean {
  if (left.length !== right.length) {
    return false;
  }

  for (let index = 0; index < left.length; index++) {
    const leftChar = left[index]!;
    const rightChar = right[index]!;
    if (leftChar === rightChar) {
      continue;
    }

    const leftUpper = leftChar.toUpperCase();
    const rightUpper = rightChar.toUpperCase();
    const leftMapped = leftUpper.length === 1 ? leftUpper : leftChar;
    const rightMapped = rightUpper.length === 1 ? rightUpper : rightChar;
    if (leftMapped !== rightMapped) {
      return false;
    }
  }

  return true;
}
