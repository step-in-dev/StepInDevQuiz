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
    throw new Error('Test document must be an object.');
  }

  if (value.formatVersion !== TEST_DOCUMENT_FORMAT_VERSION) {
    throw new Error(`Unsupported test document formatVersion: ${String(value.formatVersion)}.`);
  }

  if (typeof value.id !== 'string' || value.id.length === 0) {
    throw new Error('Test document id is required.');
  }

  if (typeof value.version !== 'number' || !Number.isInteger(value.version) || value.version < 1) {
    throw new Error('Test document version must be a positive integer.');
  }

  if (typeof value.title !== 'string' || value.title.length === 0) {
    throw new Error('Test document title is required.');
  }

  if (!Array.isArray(value.questions) || value.questions.length === 0) {
    throw new Error('Test document must include at least one question.');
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
    throw new Error(`Question ${index} must be an object.`);
  }

  if (typeof value.id !== 'string' || value.id.length === 0) {
    throw new Error(`Question ${index} is missing id.`);
  }

  if (typeof value.prompt !== 'string' || value.prompt.length === 0) {
    throw new Error(`Question ${index} is missing prompt.`);
  }

  if (value.type === 'open-text') {
    if (Array.isArray(value.choices) && value.choices.length > 0) {
      throw new Error(`Question ${index} must not include choices.`);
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
    const choices = parseChoices(value.choices, index, 3, 5, 'pairs');
    const terms = parseTerms(value.terms, index, choices.length);
    return {
      id: value.id,
      prompt: value.prompt,
      type: 'matching',
      choices,
      terms,
    };
  }

  if (value.type !== 'single-choice' && value.type !== 'multiple-choice' && value.type !== 'order') {
    throw new Error(`Question ${index} has unsupported type: ${String(value.type)}.`);
  }

  ensureNoTerms(value, index);
  const minimumChoices = value.type === 'order' ? 3 : 2;
  const choices = parseChoices(value.choices, index, minimumChoices, undefined, 'choices');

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
      `Question ${questionIndex} must include at least ${minimum === 3 ? 'three' : 'two'} ${noun}.`,
    );
  }

  if (maximum !== undefined && value.length > maximum) {
    throw new Error(`Question ${questionIndex} must include at most five ${noun}.`);
  }

  return value.map((choice, choiceIndex) => parseChoice(choice, questionIndex, choiceIndex));
}

function parseTerms(value: unknown, questionIndex: number, expectedLength: number): string[] {
  if (!Array.isArray(value) || value.length !== expectedLength) {
    throw new Error(`Question ${questionIndex} must include one term for each pair.`);
  }

  return value.map((term, termIndex) => {
    if (typeof term !== 'string' || term.length === 0) {
      throw new Error(`Question ${questionIndex} term ${termIndex} is missing text.`);
    }

    return term;
  });
}

function ensureNoTerms(value: Record<string, unknown>, index: number): void {
  if (Array.isArray(value.terms) && value.terms.length > 0) {
    throw new Error(`Question ${index} must not include terms.`);
  }
}

function parseChoice(value: unknown, questionIndex: number, choiceIndex: number): Choice {
  if (!isRecord(value)) {
    throw new Error(`Question ${questionIndex} choice ${choiceIndex} must be an object.`);
  }

  if (typeof value.id !== 'string' || value.id.length === 0) {
    throw new Error(`Question ${questionIndex} choice ${choiceIndex} is missing id.`);
  }

  if (typeof value.text !== 'string' || value.text.length === 0) {
    throw new Error(`Question ${questionIndex} choice ${choiceIndex} is missing text.`);
  }

  return { id: value.id, text: value.text };
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null;
}
