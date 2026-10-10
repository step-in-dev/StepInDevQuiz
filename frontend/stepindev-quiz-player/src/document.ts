export const TEST_DOCUMENT_FORMAT_VERSION = 1;

export type QuestionType = 'single-choice' | 'multiple-choice' | 'open-text' | 'order' | 'matching';

export interface Choice {
  id: string;
  text: string;
}

export interface Question {
  id: string;
  prompt: string;
  type: QuestionType;
  choices: Choice[];
  terms: string[];
}

/**
 * Portable published-test payload. This is compiled into HTML for offline/embed runtimes.
 * It is not an interchange file the app reads back.
 */
export interface TestDocument {
  formatVersion: typeof TEST_DOCUMENT_FORMAT_VERSION;
  id: string;
  version: number;
  title: string;
  questions: Question[];
}

export function parseTestDocument(value: unknown): TestDocument {
  if (!isRecord(value)) {
    throw new Error('Документ теста должен быть объектом.');
  }

  if (value.formatVersion !== TEST_DOCUMENT_FORMAT_VERSION) {
    throw new Error(
      `Неподдерживаемый formatVersion документа теста: ${String(value.formatVersion)}.`,
    );
  }

  if (typeof value.id !== 'string' || value.id.length === 0) {
    throw new Error('Нужен идентификатор документа теста.');
  }

  if (typeof value.version !== 'number' || !Number.isInteger(value.version) || value.version < 1) {
    throw new Error('Версия документа теста должна быть целым числом больше нуля.');
  }

  if (typeof value.title !== 'string' || value.title.length === 0) {
    throw new Error('Нужно название документа теста.');
  }

  if (!Array.isArray(value.questions) || value.questions.length === 0) {
    throw new Error('В документе теста должен быть хотя бы один вопрос.');
  }

  return {
    formatVersion: TEST_DOCUMENT_FORMAT_VERSION,
    id: value.id,
    version: value.version,
    title: value.title,
    questions: value.questions.map((question, index) => parseQuestion(question, index)),
  };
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
    };
  }

  if (value.type === 'matching') {
    const choices = parseChoices(value.choices, index, 3, 5, 'пар');
    const terms = parseTerms(value.terms, index, choices.length);
    return {
      id: value.id,
      prompt: value.prompt,
      type: 'matching',
      choices,
      terms,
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
  };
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
    throw new Error(`Вопрос ${questionIndex} должен содержать не больше пяти ${noun}.`);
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
