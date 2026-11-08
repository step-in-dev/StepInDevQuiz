import type { Question, TestDocument } from '../document';

export type RandomFn = () => number;

export interface Presentation {
  questionIds: string[];
  choiceIdsByQuestion: Record<string, string[]>;
}

export function orderStorageKey(document: Pick<TestDocument, 'id'>): string {
  return `stepindev.player.order:${document.id}`;
}

export function answersStorageKey(document: Pick<TestDocument, 'id'>): string {
  return `stepindev.player.answers:${document.id}`;
}

export function attemptStorageKey(document: Pick<TestDocument, 'id'>): string {
  return `stepindev.player.attempt:${document.id}`;
}

export function fullNameStorageKey(document: Pick<TestDocument, 'id'>): string {
  return `stepindev.player.fullName:${document.id}`;
}

export function submittedStorageKey(document: Pick<TestDocument, 'id'>): string {
  return `stepindev.player.submitted:${document.id}`;
}

export function startedAtStorageKey(document: Pick<TestDocument, 'id'>): string {
  return `stepindev.player.startedAt:${document.id}`;
}

export function positionStorageKey(document: Pick<TestDocument, 'id'>): string {
  return `stepindev.player.position:${document.id}`;
}

export function resolveStartedAt(
  document: TestDocument,
  alreadySubmitted: boolean,
  now: number = Date.now(),
  storage: Storage | null = sessionStore(),
): number | null {
  if (document.timeLimitMinutes === undefined || alreadySubmitted) {
    return null;
  }

  const key = startedAtStorageKey(document);
  if (storage) {
    try {
      const existing = storage.getItem(key);
      if (existing) {
        const parsed = Number(existing);
        if (Number.isFinite(parsed) && parsed > 0) {
          return parsed;
        }
      }

      storage.setItem(key, String(now));
    } catch {
      // file:// storage can be unavailable; keep the attempt in memory.
    }
  }

  return now;
}

export function clearStartedAt(
  document: Pick<TestDocument, 'id'>,
  storage: Storage | null = sessionStore(),
): void {
  try {
    storage?.removeItem(startedAtStorageKey(document));
  } catch {
    // file:// storage can be unavailable.
  }
}

export function identityPresentation(document: TestDocument): Presentation {
  return {
    questionIds: document.questions.map((question) => question.id),
    choiceIdsByQuestion: Object.fromEntries(
      document.questions.map((question) => [
        question.id,
        question.choices.map((choice) => choice.id),
      ]),
    ),
  };
}

export function resolvePresentation(
  document: TestDocument,
  storage: Storage | null = sessionStore(),
  random: RandomFn = Math.random,
): Presentation {
  const stored = readPresentation(storage, orderStorageKey(document));
  if (stored && isValidPresentation(document, stored)) {
    return stored;
  }

  const next = shufflePresentation(document, random);
  writePresentation(storage, orderStorageKey(document), next);
  return next;
}

export function shufflePresentation(
  document: TestDocument,
  random: RandomFn = Math.random,
): Presentation {
  const questionIds =
    document.practice === true
      ? document.questions.map((question) => question.id)
      : shuffle(
          document.questions.map((question) => question.id),
          random,
        );

  return {
    questionIds,
    choiceIdsByQuestion: Object.fromEntries(
      document.questions.map((question) => [
        question.id,
        question.type === 'order'
          ? question.choices.map((choice) => choice.id)
          : shuffle(
              question.choices.map((choice) => choice.id),
              random,
            ),
      ]),
    ),
  };
}

export function isValidPresentation(document: TestDocument, presentation: Presentation): boolean {
  if (
    !isPermutation(
      document.questions.map((question) => question.id),
      presentation.questionIds,
    )
  ) {
    return false;
  }

  for (const question of document.questions) {
    const storedChoices = presentation.choiceIdsByQuestion[question.id] ?? [];
    const expectedChoices = question.choices.map((choice) => choice.id);
    if (!isPermutation(expectedChoices, storedChoices)) {
      return false;
    }
  }

  return true;
}

export function presentQuestions(document: TestDocument, presentation: Presentation): Question[] {
  const questionsById = new Map(document.questions.map((question) => [question.id, question]));
  return presentation.questionIds.flatMap((questionId) => {
    const question = questionsById.get(questionId);
    if (!question) {
      return [];
    }

    const choicesById = new Map(question.choices.map((choice) => [choice.id, choice]));
    const choiceIds = presentation.choiceIdsByQuestion[question.id] ?? [];
    return [
      {
        ...question,
        choices: choiceIds.flatMap((choiceId) => {
          const choice = choicesById.get(choiceId);
          return choice ? [choice] : [];
        }),
      },
    ];
  });
}

function readPresentation(storage: Storage | null, key: string): Presentation | undefined {
  if (!storage) {
    return undefined;
  }

  try {
    const raw = storage.getItem(key);
    if (!raw) {
      return undefined;
    }

    const parsed = JSON.parse(raw) as unknown;
    if (!isRecord(parsed) || !Array.isArray(parsed.questionIds)) {
      return undefined;
    }

    if (!parsed.questionIds.every((id) => typeof id === 'string')) {
      return undefined;
    }

    if (!isRecord(parsed.choiceIdsByQuestion)) {
      return undefined;
    }

    const choiceIdsByQuestion: Record<string, string[]> = {};
    for (const [questionId, value] of Object.entries(parsed.choiceIdsByQuestion)) {
      if (!Array.isArray(value) || !value.every((id) => typeof id === 'string')) {
        return undefined;
      }

      choiceIdsByQuestion[questionId] = value;
    }

    return {
      questionIds: parsed.questionIds,
      choiceIdsByQuestion,
    };
  } catch {
    return undefined;
  }
}

function writePresentation(storage: Storage | null, key: string, presentation: Presentation): void {
  if (!storage) {
    return;
  }

  try {
    storage.setItem(key, JSON.stringify(presentation));
  } catch {
    // file:// storage can be unavailable; the attempt still works in memory.
  }
}

function shuffle<T>(items: T[], random: RandomFn): T[] {
  const next = [...items];
  for (let index = next.length - 1; index > 0; index -= 1) {
    const swapIndex = Math.floor(random() * (index + 1));
    const current = next[index]!;
    next[index] = next[swapIndex]!;
    next[swapIndex] = current;
  }

  return next;
}

export function isPermutation(expected: string[], actual: unknown): actual is string[] {
  if (!Array.isArray(actual) || actual.length !== expected.length) {
    return false;
  }

  const expectedSet = new Set(expected);
  const seen = new Set<string>();
  for (const id of actual) {
    if (typeof id !== 'string' || !expectedSet.has(id) || seen.has(id)) {
      return false;
    }

    seen.add(id);
  }

  return seen.size === expectedSet.size;
}

function sessionStore(): Storage | null {
  try {
    return sessionStorage;
  } catch {
    return null;
  }
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}
