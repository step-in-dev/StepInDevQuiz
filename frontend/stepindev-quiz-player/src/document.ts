import {
  maxMatchingPairs,
  maxQuestionPoints,
  maxTimeLimitMinutes,
  minMatchingPairs,
  minQuestionPoints,
  minTimeLimitMinutes,
} from './attempt-limits';

export type QuestionType = 'single-choice' | 'multiple-choice' | 'open-text' | 'order' | 'matching';

/** How Контроль orders questions. Missing or anything else means `all`. */
export type QuestionShuffle = 'all' | 'none' | 'byPoints';

export interface Choice {
  id: string;
  text: string;
}

export interface QuestionImage {
  src: string;
  width: number;
  height: number;
}

export interface Question {
  id: string;
  prompt: string;
  type: QuestionType;
  choices: Choice[];
  terms: string[];
  image?: QuestionImage;
  /** Weight for by-points shuffle and grading; missing means 1. */
  points?: number;
}

export interface AnswerKeyEntry {
  questionId: string;
  points: number;
  correctChoiceIds?: string[];
  acceptedAnswer?: string;
  sequence?: string[];
}

/**
 * Portable published-test payload. This is compiled into HTML for offline/embed runtimes.
 * It is not an interchange file the app reads back.
 */
export interface TestDocument {
  id: string;
  title: string;
  questions: Question[];
  timeLimitMinutes?: number;
  /** When true, «Назад» is hidden and the student cannot return to earlier questions. */
  forwardOnly?: true;
  /** When true, the student can check answers repeatedly without finishing. */
  practice?: true;
  /** Контроль only: how to order questions for the student. */
  questionShuffle?: QuestionShuffle;
  /** Present only for offline practice HTML; rejected unless practice is set. */
  answerKey?: AnswerKeyEntry[];
}

export function parseTestDocument(value: unknown): TestDocument {
  if (!isRecord(value)) {
    throw new Error('Документ теста должен быть объектом.');
  }

  if (typeof value.id !== 'string' || value.id.length === 0) {
    throw new Error('Нужен идентификатор документа теста.');
  }

  if (typeof value.title !== 'string' || value.title.length === 0) {
    throw new Error('Нужно название документа теста.');
  }

  if (!Array.isArray(value.questions) || value.questions.length === 0) {
    throw new Error('В документе теста должен быть хотя бы один вопрос.');
  }

  const questions = value.questions.map((question, index) => parseQuestion(question, index));
  const timeLimitMinutes = parseTimeLimitMinutes(value.timeLimitMinutes);
  const forwardOnly = parseOptionalTrueFlag(value.forwardOnly, 'forwardOnly');
  const practice = parseOptionalTrueFlag(value.practice, 'practice');
  if (practice && timeLimitMinutes !== undefined) {
    throw new Error('В режиме практики нельзя задавать ограничение времени.');
  }

  if (practice && forwardOnly) {
    throw new Error('В режиме практики нельзя запрещать возврат к предыдущим вопросам.');
  }

  const questionShuffle = parseQuestionShuffle(value.questionShuffle, practice);
  const answerKey = parseAnswerKey(value.answerKey, questions, practice);

  return {
    id: value.id,
    title: value.title,
    questions,
    ...(timeLimitMinutes === undefined ? {} : { timeLimitMinutes }),
    ...(forwardOnly ? { forwardOnly: true as const } : {}),
    ...(practice ? { practice: true as const } : {}),
    ...(questionShuffle === undefined ? {} : { questionShuffle }),
    ...(answerKey ? { answerKey } : {}),
  };
}

export function questionPoints(question: Pick<Question, 'points'>): number {
  return question.points ?? minQuestionPoints;
}

function parseQuestionShuffle(value: unknown, practice: boolean): QuestionShuffle | undefined {
  if (value === undefined || value === null) {
    return undefined;
  }

  if (practice) {
    throw new Error('В режиме практики нельзя задавать порядок перемешивания вопросов.');
  }

  if (value === 'none' || value === 'byPoints' || value === 'all') {
    return value;
  }

  return 'all';
}

function parseTimeLimitMinutes(value: unknown): number | undefined {
  if (value === undefined || value === null) {
    return undefined;
  }

  if (typeof value !== 'number' || !Number.isInteger(value)) {
    throw new Error(
      `Ограничение времени — целое число от ${minTimeLimitMinutes} до ${maxTimeLimitMinutes} минут.`,
    );
  }

  if (value < minTimeLimitMinutes || value > maxTimeLimitMinutes) {
    throw new Error(
      `Ограничение времени — от ${minTimeLimitMinutes} до ${maxTimeLimitMinutes} минут.`,
    );
  }

  return value;
}

function parseOptionalTrueFlag(value: unknown, fieldName: string): boolean {
  if (value === undefined || value === null || value === false) {
    return false;
  }

  if (value === true) {
    return true;
  }

  throw new Error(`Поле ${fieldName} должно быть логическим значением.`);
}

function parseAnswerKey(
  value: unknown,
  questions: Question[],
  practice: boolean,
): AnswerKeyEntry[] | undefined {
  if (value === undefined || value === null) {
    return undefined;
  }

  if (!practice) {
    throw new Error('Поле answerKey допускается только в режиме практики.');
  }

  if (!Array.isArray(value) || value.length !== questions.length) {
    throw new Error('Ключ ответов должен содержать по одной записи на каждый вопрос.');
  }

  const questionIds = new Set(questions.map((question) => question.id));
  const seen = new Set<string>();
  const entries: AnswerKeyEntry[] = [];

  for (const [index, raw] of value.entries()) {
    if (!isRecord(raw)) {
      throw new Error(`Запись ${index} ключа ответов должна быть объектом.`);
    }

    if (typeof raw.questionId !== 'string' || raw.questionId.length === 0) {
      throw new Error(`У записи ${index} ключа ответов нет идентификатора вопроса.`);
    }

    if (!questionIds.has(raw.questionId) || seen.has(raw.questionId)) {
      throw new Error(`Запись ${index} ключа ответов ссылается на неизвестный вопрос.`);
    }

    seen.add(raw.questionId);

    if (typeof raw.points !== 'number' || !Number.isInteger(raw.points) || raw.points < 1) {
      throw new Error(
        `У записи ${index} ключа ответов баллы должны быть целым числом не меньше 1.`,
      );
    }

    const question = questions.find((item) => item.id === raw.questionId)!;
    entries.push(parseAnswerKeyEntry(raw, question, index));
  }

  return entries;
}

function parseAnswerKeyEntry(
  raw: Record<string, unknown>,
  question: Question,
  index: number,
): AnswerKeyEntry {
  const base: AnswerKeyEntry = {
    questionId: question.id,
    points: raw.points as number,
  };

  if (question.type === 'open-text') {
    if (typeof raw.acceptedAnswer !== 'string') {
      throw new Error(`У записи ${index} ключа ответов нет верного текста.`);
    }

    return { ...base, acceptedAnswer: raw.acceptedAnswer };
  }

  if (question.type === 'order' || question.type === 'matching') {
    if (
      !Array.isArray(raw.sequence) ||
      raw.sequence.length !== question.choices.length ||
      !raw.sequence.every((id) => typeof id === 'string')
    ) {
      throw new Error(`У записи ${index} ключа ответов нет верной последовательности.`);
    }

    return { ...base, sequence: raw.sequence as string[] };
  }

  if (
    !Array.isArray(raw.correctChoiceIds) ||
    raw.correctChoiceIds.length === 0 ||
    !raw.correctChoiceIds.every((id) => typeof id === 'string')
  ) {
    throw new Error(`У записи ${index} ключа ответов нет верных вариантов.`);
  }

  return { ...base, correctChoiceIds: raw.correctChoiceIds as string[] };
}

export function serializeTestDocument(document: TestDocument): string {
  // Escape "<" so JSON is safe inside <script type="application/json">.
  return JSON.stringify(document).replace(/</g, '\\u003c');
}

function parseQuestion(value: unknown, index: number): Question {
  if (!isRecord(value)) {
    throw new Error(`Вопрос ${index} должен быть объектом.`);
  }

  if (typeof value.id !== 'string' || value.id.length === 0) {
    throw new Error(`У вопроса ${index} нет идентификатора.`);
  }

  if (typeof value.prompt !== 'string' || value.prompt.length === 0) {
    throw new Error(`У вопроса ${index} нет формулировки.`);
  }

  const image = parseImage(value.image, index);
  const points = parseQuestionPoints(value.points, index);

  if (value.type === 'open-text') {
    if (Array.isArray(value.choices) && value.choices.length > 0) {
      throw new Error(`Вопрос ${index} не должен содержать варианты.`);
    }

    ensureNoTerms(value, index);
    return {
      id: value.id,
      prompt: value.prompt,
      type: 'open-text',
      choices: [],
      terms: [],
      ...(image ? { image } : {}),
      ...(points === undefined ? {} : { points }),
    };
  }

  if (value.type === 'matching') {
    const choices = parseChoices(value.choices, index, minMatchingPairs, maxMatchingPairs, 'пар');
    const terms = parseTerms(value.terms, index, choices.length);
    return {
      id: value.id,
      prompt: value.prompt,
      type: 'matching',
      choices,
      terms,
      ...(image ? { image } : {}),
      ...(points === undefined ? {} : { points }),
    };
  }

  if (
    value.type !== 'single-choice' &&
    value.type !== 'multiple-choice' &&
    value.type !== 'order'
  ) {
    throw new Error(`У вопроса ${index} неподдерживаемый тип: ${String(value.type)}.`);
  }

  ensureNoTerms(value, index);
  const minimumChoices = value.type === 'order' ? 3 : 2;
  const choices = parseChoices(value.choices, index, minimumChoices, undefined, 'вариантов');

  return {
    id: value.id,
    prompt: value.prompt,
    type: value.type,
    choices,
    terms: [],
    ...(image ? { image } : {}),
    ...(points === undefined ? {} : { points }),
  };
}

function parseQuestionPoints(value: unknown, index: number): number | undefined {
  if (value === undefined || value === null) {
    return undefined;
  }

  if (
    typeof value !== 'number' ||
    !Number.isInteger(value) ||
    value < minQuestionPoints ||
    value > maxQuestionPoints
  ) {
    throw new Error(
      `У вопроса ${index} баллы должны быть целым числом от ${minQuestionPoints} до ${maxQuestionPoints}.`,
    );
  }

  return value;
}

const IMAGE_PATH = /^images\/[0-9a-f]{64}$/;
const DATA_IMAGE = /^data:image\/(png|jpeg);base64,[A-Za-z0-9+/]+=*$/;

function parseImage(value: unknown, questionIndex: number): QuestionImage | undefined {
  if (value === undefined || value === null) {
    return undefined;
  }

  if (!isRecord(value)) {
    throw new Error(`У вопроса ${questionIndex} изображение должно быть объектом.`);
  }

  if (typeof value.src !== 'string' || value.src.length === 0) {
    throw new Error(`У вопроса ${questionIndex} нет ссылки на изображение.`);
  }

  if (!IMAGE_PATH.test(value.src) && !DATA_IMAGE.test(value.src)) {
    throw new Error(`У вопроса ${questionIndex} недопустимая ссылка на изображение.`);
  }

  if (typeof value.width !== 'number' || !Number.isInteger(value.width) || value.width <= 0) {
    throw new Error(
      `У вопроса ${questionIndex} ширина изображения должна быть положительным целым числом.`,
    );
  }

  if (typeof value.height !== 'number' || !Number.isInteger(value.height) || value.height <= 0) {
    throw new Error(
      `У вопроса ${questionIndex} высота изображения должна быть положительным целым числом.`,
    );
  }

  return { src: value.src, width: value.width, height: value.height };
}

function parseChoices(
  value: unknown,
  questionIndex: number,
  minimum: number,
  maximum: number | undefined,
  noun: string,
): Choice[] {
  if (!Array.isArray(value) || value.length < minimum) {
    throw new Error(
      `Вопрос ${questionIndex} должен содержать не меньше ${minimum === 3 ? 'трёх' : 'двух'} ${noun}.`,
    );
  }

  if (maximum !== undefined && value.length > maximum) {
    throw new Error(`Вопрос ${questionIndex} должен содержать не больше ${maximum} ${noun}.`);
  }

  return value.map((choice, choiceIndex) => parseChoice(choice, questionIndex, choiceIndex));
}

function parseTerms(value: unknown, questionIndex: number, expectedLength: number): string[] {
  if (!Array.isArray(value) || value.length !== expectedLength) {
    throw new Error(`У вопроса ${questionIndex} для каждой пары должен быть термин.`);
  }

  return value.map((term, termIndex) => {
    if (typeof term !== 'string' || term.length === 0) {
      throw new Error(`У термина ${termIndex} вопроса ${questionIndex} нет текста.`);
    }

    return term;
  });
}

function ensureNoTerms(value: Record<string, unknown>, index: number): void {
  if (Array.isArray(value.terms) && value.terms.length > 0) {
    throw new Error(`Вопрос ${index} не должен содержать термины.`);
  }
}

function parseChoice(value: unknown, questionIndex: number, choiceIndex: number): Choice {
  if (!isRecord(value)) {
    throw new Error(`Вариант ${choiceIndex} вопроса ${questionIndex} должен быть объектом.`);
  }

  if (typeof value.id !== 'string' || value.id.length === 0) {
    throw new Error(`У варианта ${choiceIndex} вопроса ${questionIndex} нет идентификатора.`);
  }

  if (typeof value.text !== 'string' || value.text.length === 0) {
    throw new Error(`У варианта ${choiceIndex} вопроса ${questionIndex} нет текста.`);
  }

  return { id: value.id, text: value.text };
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null;
}
