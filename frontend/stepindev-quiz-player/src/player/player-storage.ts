import type { Question, TestDocument } from '../document';
import { quizCodeFromSrc, sessionSubmittedStorageKey } from '../session-source';
import { storageGet, storageRemove, storageSet } from '../storage';
import { type AnswerMap, type AnswerValue, emptyMatchingChoiceId } from './answers';
import {
  attemptStorageKey,
  clearStartedAt,
  fullNameStorageKey,
  isPermutation,
  positionStorageKey,
  submittedStorageKey,
} from './order';

type PlayerHost = { getAttribute(name: string): string | null };

export function resolveAttemptId(element: PlayerHost, document: TestDocument): string | null {
  const src = element.getAttribute('src');
  const fromAttribute = element.getAttribute('attempt-id');
  if (fromAttribute && fromAttribute.length > 0) {
    const previous = readAttemptId(document);
    if (previous !== fromAttribute) {
      // New attempt (or first tracked attempt after an untracked run): clear submitted
      // so Закончить тест works again, but keep answers + order so the student does not lose progress.
      clearSubmitted(document, src);
      clearStartedAt(document);
    }

    writeAttemptId(document, fromAttribute);
    return fromAttribute;
  }

  // Untracked mount: never reuse a prior tracked attempt from sessionStorage.
  const previous = readAttemptId(document);
  if (previous !== null) {
    clearAttemptId(document);
    clearSubmitted(document, src);
    clearStartedAt(document);
  }

  return null;
}

export function resolveFullName(element: PlayerHost, document: TestDocument): string | null {
  const fromAttribute = element.getAttribute('full-name');
  if (fromAttribute && fromAttribute.length > 0) {
    writeFullName(document, fromAttribute);
    return fromAttribute;
  }

  // Classroom resume can set attempt-id without full-name; restore stored FIO.
  const attemptId = element.getAttribute('attempt-id');
  if (attemptId && attemptId.length > 0) {
    return readFullName(document);
  }

  clearFullName(document);
  return null;
}

export function readAttemptId(document: TestDocument): string | null {
  return storageGet(attemptStorageKey(document));
}

export function writeAttemptId(document: TestDocument, attemptId: string): void {
  storageSet(attemptStorageKey(document), attemptId);
}

export function clearAttemptId(document: TestDocument): void {
  storageRemove(attemptStorageKey(document));
}

export function readFullName(document: TestDocument): string | null {
  return storageGet(fullNameStorageKey(document));
}

export function writeFullName(document: TestDocument, fullName: string): void {
  storageSet(fullNameStorageKey(document), fullName);
}

export function clearFullName(document: TestDocument): void {
  storageRemove(fullNameStorageKey(document));
}

export function readSubmitted(document: TestDocument): boolean {
  return storageGet(submittedStorageKey(document)) === '1';
}

export function writeSubmitted(document: TestDocument, src: string | null): void {
  storageSet(submittedStorageKey(document), '1');
  const code = src ? quizCodeFromSrc(src.split('?')[0]!.replace(/\/$/, '')) : null;
  if (code) {
    storageSet(sessionSubmittedStorageKey(code), '1');
  }
}

export function clearSubmitted(document: TestDocument, src: string | null): void {
  storageRemove(submittedStorageKey(document));
  const code = src ? quizCodeFromSrc(src.split('?')[0]!.replace(/\/$/, '')) : null;
  if (code) {
    storageRemove(sessionSubmittedStorageKey(code));
  }
}

export function readStoredPosition(document: TestDocument): string | null {
  return storageGet(positionStorageKey(document));
}

export function writeStoredPosition(document: TestDocument, questionId: string): void {
  storageSet(positionStorageKey(document), questionId);
}

export function readStoredAnswers(key: string, document: TestDocument): AnswerMap {
  const raw = storageGet(key);
  if (!raw) {
    return {};
  }

  try {
    const parsed = JSON.parse(raw) as unknown;
    if (typeof parsed !== 'object' || parsed === null || Array.isArray(parsed)) {
      return {};
    }

    const answers: AnswerMap = {};
    for (const question of document.questions) {
      const restored = restoreAnswer(question, (parsed as Record<string, unknown>)[question.id]);
      if (restored !== undefined) {
        answers[question.id] = restored;
      }
    }

    return answers;
  } catch {
    return {};
  }
}

export function writeStoredAnswers(key: string, document: TestDocument, answers: AnswerMap): void {
  const payload: Record<string, { type: string; value: AnswerValue }> = {};
  for (const question of document.questions) {
    const value = answers[question.id];
    if (value === undefined) {
      continue;
    }

    payload[question.id] = { type: question.type, value };
  }

  storageSet(key, JSON.stringify(payload));
}

const guidPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

function restoreAnswer(question: Question, stored: unknown): AnswerValue | undefined {
  const entry = normalizeStoredEntry(stored);
  if (entry === undefined) {
    return undefined;
  }

  if (entry.type !== undefined && entry.type !== question.type) {
    return undefined;
  }

  if (question.type === 'open-text') {
    if (typeof entry.value !== 'string' || entry.value.length === 0) {
      return undefined;
    }

    // Legacy choice ids were stored as a bare string under the same question id.
    if (entry.type === undefined && guidPattern.test(entry.value)) {
      return undefined;
    }

    return entry.value;
  }

  if (question.type === 'order') {
    const selected = Array.isArray(entry.value) ? entry.value : undefined;
    if (
      !selected ||
      !isPermutation(
        question.choices.map((choice) => choice.id),
        selected,
      )
    ) {
      return undefined;
    }

    return selected;
  }

  if (question.type === 'matching') {
    return restoreMatchingAnswer(question, entry.value);
  }

  const choiceIds = new Set(question.choices.map((choice) => choice.id));
  const selected = Array.isArray(entry.value) ? entry.value : [entry.value];
  const valid = selected.filter((id) => typeof id === 'string' && choiceIds.has(id));
  if (valid.length === 0) {
    return undefined;
  }

  return question.type === 'multiple-choice' ? valid : valid[0]!;
}

function restoreMatchingAnswer(question: Question, value: AnswerValue): AnswerValue | undefined {
  if (!Array.isArray(value) || value.length !== question.terms.length) {
    return undefined;
  }

  const choiceIds = new Set(question.choices.map((choice) => choice.id));
  const seen = new Set<string>();
  for (const id of value) {
    if (typeof id !== 'string') {
      return undefined;
    }

    if (id.length === 0 || id === emptyMatchingChoiceId) {
      continue;
    }

    if (!choiceIds.has(id) || seen.has(id)) {
      return undefined;
    }

    seen.add(id);
  }

  if (seen.size === 0) {
    return undefined;
  }

  return value;
}

function normalizeStoredEntry(stored: unknown): { type?: string; value: AnswerValue } | undefined {
  if (typeof stored === 'string') {
    return { value: stored };
  }

  if (Array.isArray(stored) && stored.every((item) => typeof item === 'string')) {
    return { value: stored };
  }

  if (typeof stored === 'object' && stored !== null && !Array.isArray(stored)) {
    const record = stored as Record<string, unknown>;
    const type = typeof record.type === 'string' ? record.type : undefined;
    if (typeof record.value === 'string') {
      return { type, value: record.value };
    }

    if (Array.isArray(record.value) && record.value.every((item) => typeof item === 'string')) {
      return { type, value: record.value };
    }
  }

  return undefined;
}
