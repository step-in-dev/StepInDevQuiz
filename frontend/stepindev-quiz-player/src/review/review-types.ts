import { type OpenTextInputKind, parseOpenTextInput, type QuestionType } from '../document';

export type ReviewSort = 'order' | 'hardest';

export interface ReviewImage {
  id: string;
  width: number;
  height: number;
}

export interface ReviewChoiceFrequency {
  choiceId: string;
  text: string;
  isCorrect: boolean;
  count: number;
  percent: number;
}

export interface ReviewWrongText {
  text: string;
  count: number;
}

export interface ReviewOpenText {
  acceptedAnswer: string;
  wrongAnswers: ReviewWrongText[];
  otherWrongCount: number;
  input?: OpenTextInputKind;
}

export interface ReviewMatchingTerm {
  term: string;
  expectedMatch: string;
  correctCount: number;
  wrongCount: number;
  wrongMatches: ReviewWrongText[];
}

export interface ReviewMatching {
  terms: ReviewMatchingTerm[];
}

export interface ReviewWrongSequence {
  sequence: string[];
  count: number;
}

export interface ReviewOrder {
  correctSequence: string[];
  wrongSequences: ReviewWrongSequence[];
}

export interface ReviewQuestion {
  questionId: string;
  number: number;
  prompt: string;
  type: QuestionType;
  isDeleted: boolean;
  seenCount: number;
  answeredCount: number;
  correctCount: number;
  wrongCount: number;
  skippedCount: number;
  correctPercent: number;
  image?: ReviewImage;
  choices?: ReviewChoiceFrequency[];
  openText?: ReviewOpenText;
  matching?: ReviewMatching;
  order?: ReviewOrder;
}

export interface ReviewReport {
  quizId: string;
  title: string;
  submittedAttempts: number;
  latestSubmittedAt: string | null;
  questions: ReviewQuestion[];
}

const questionTypes = new Set<QuestionType>([
  'single-choice',
  'multiple-choice',
  'open-text',
  'order',
  'matching',
]);

export function parseReviewReport(payload: unknown): ReviewReport {
  if (!isRecord(payload)) {
    throw new Error('Некорректный отчёт.');
  }

  const questions = Array.isArray(payload.questions)
    ? payload.questions.map((item, index) => parseQuestion(item, index))
    : [];
  return {
    quizId: readString(payload.quizId),
    title: readString(payload.title) || 'Без названия',
    submittedAttempts: readNumber(payload.submittedAttempts),
    latestSubmittedAt:
      payload.latestSubmittedAt == null ? null : readString(payload.latestSubmittedAt),
    questions,
  };
}

function parseQuestion(payload: unknown, index: number): ReviewQuestion {
  if (!isRecord(payload)) {
    throw new Error('Некорректный вопрос в отчёте.');
  }

  const type = readString(payload.type);
  if (!questionTypes.has(type as QuestionType)) {
    throw new Error('Неизвестный тип вопроса.');
  }

  return {
    questionId: readString(payload.questionId) || `question-${index}`,
    number: readNumber(payload.number) || index + 1,
    prompt: readString(payload.prompt),
    type: type as QuestionType,
    isDeleted: payload.isDeleted === true,
    seenCount: readNumber(payload.seenCount),
    answeredCount: readNumber(payload.answeredCount),
    correctCount: readNumber(payload.correctCount),
    wrongCount: readNumber(payload.wrongCount),
    skippedCount: readNumber(payload.skippedCount),
    correctPercent: readNumber(payload.correctPercent),
    image: parseImage(payload.image),
    choices: Array.isArray(payload.choices)
      ? payload.choices.filter(isRecord).map(parseChoice)
      : undefined,
    openText: isRecord(payload.openText) ? parseOpenText(payload.openText) : undefined,
    matching: isRecord(payload.matching) ? parseMatching(payload.matching) : undefined,
    order: isRecord(payload.order) ? parseOrder(payload.order) : undefined,
  };
}

function parseImage(payload: unknown): ReviewImage | undefined {
  if (!isRecord(payload)) {
    return undefined;
  }

  const id = readString(payload.id);
  if (!id) {
    return undefined;
  }

  return {
    id,
    width: readNumber(payload.width),
    height: readNumber(payload.height),
  };
}

function parseChoice(payload: Record<string, unknown>): ReviewChoiceFrequency {
  return {
    choiceId: readString(payload.choiceId),
    text: readString(payload.text),
    isCorrect: payload.isCorrect === true,
    count: readNumber(payload.count),
    percent: readNumber(payload.percent),
  };
}

function parseOpenText(payload: Record<string, unknown>): ReviewOpenText {
  const input = parseOpenTextInput(payload.input);
  return {
    acceptedAnswer: readString(payload.acceptedAnswer),
    wrongAnswers: Array.isArray(payload.wrongAnswers)
      ? payload.wrongAnswers.filter(isRecord).map(parseWrongText)
      : [],
    otherWrongCount: readNumber(payload.otherWrongCount),
    ...(input === undefined ? {} : { input }),
  };
}

function parseMatching(payload: Record<string, unknown>): ReviewMatching {
  return {
    terms: Array.isArray(payload.terms)
      ? payload.terms.filter(isRecord).map((term) => ({
          term: readString(term.term),
          expectedMatch: readString(term.expectedMatch),
          correctCount: readNumber(term.correctCount),
          wrongCount: readNumber(term.wrongCount),
          wrongMatches: Array.isArray(term.wrongMatches)
            ? term.wrongMatches.filter(isRecord).map(parseWrongText)
            : [],
        }))
      : [],
  };
}

function parseOrder(payload: Record<string, unknown>): ReviewOrder {
  return {
    correctSequence: Array.isArray(payload.correctSequence)
      ? payload.correctSequence.map((item) => String(item))
      : [],
    wrongSequences: Array.isArray(payload.wrongSequences)
      ? payload.wrongSequences.filter(isRecord).map((item) => ({
          sequence: Array.isArray(item.sequence) ? item.sequence.map((part) => String(part)) : [],
          count: readNumber(item.count),
        }))
      : [],
  };
}

function parseWrongText(payload: Record<string, unknown>): ReviewWrongText {
  return {
    text: readString(payload.text),
    count: readNumber(payload.count),
  };
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null;
}

function readString(value: unknown): string {
  return typeof value === 'string' ? value : '';
}

function readNumber(value: unknown): number {
  return typeof value === 'number' && Number.isFinite(value) ? value : 0;
}
