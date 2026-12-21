import type { TypingLanguage } from './typing-document';

export interface TypingProgressEntry {
  bestCpm: number;
  bestAccuracy: number;
}

export type TypingProgressMap = Record<string, TypingProgressEntry>;

const PROGRESS_KEY = 'stepindev-typing-progress';
const LANGUAGE_KEY = 'stepindev-typing-language';

export function readTypingProgress(): TypingProgressMap {
  try {
    const raw = globalThis.localStorage.getItem(PROGRESS_KEY);
    if (!raw) {
      return {};
    }
    return parseProgressMap(JSON.parse(raw) as unknown);
  } catch {
    return {};
  }
}

export function recordTypingCompletion(
  itemId: string,
  cpm: number,
  accuracy: number,
): TypingProgressEntry {
  const progress = readTypingProgress();
  const previous = progress[itemId];
  const next: TypingProgressEntry = {
    bestCpm: Math.max(previous?.bestCpm ?? 0, finiteNumber(cpm)),
    bestAccuracy: Math.max(previous?.bestAccuracy ?? 0, finiteNumber(accuracy)),
  };
  progress[itemId] = next;
  try {
    globalThis.localStorage.setItem(PROGRESS_KEY, JSON.stringify(progress));
  } catch {
    // Ignore quota / private-mode failures.
  }
  return next;
}

export function readSavedLanguage(): TypingLanguage | null {
  try {
    const value = globalThis.localStorage.getItem(LANGUAGE_KEY);
    return isTypingLanguage(value) ? value : null;
  } catch {
    return null;
  }
}

export function writeSavedLanguage(language: TypingLanguage): void {
  try {
    globalThis.localStorage.setItem(LANGUAGE_KEY, language);
  } catch {
    // Ignore quota / private-mode failures.
  }
}

function parseProgressMap(raw: unknown): TypingProgressMap {
  if (!isRecord(raw)) {
    return {};
  }

  const progress: TypingProgressMap = {};
  for (const [itemId, value] of Object.entries(raw)) {
    const entry = parseProgressEntry(value);
    if (itemId.length > 0 && entry) {
      progress[itemId] = entry;
    }
  }
  return progress;
}

function parseProgressEntry(raw: unknown): TypingProgressEntry | null {
  if (!isRecord(raw)) {
    return null;
  }
  const bestCpm = finiteOrNull(raw.bestCpm);
  const bestAccuracy = finiteOrNull(raw.bestAccuracy);
  if (bestCpm === null || bestAccuracy === null) {
    return null;
  }
  return { bestCpm, bestAccuracy };
}

function finiteNumber(value: number): number {
  return Number.isFinite(value) ? value : 0;
}

function finiteOrNull(value: unknown): number | null {
  return typeof value === 'number' && Number.isFinite(value) ? value : null;
}

function isTypingLanguage(value: string | null): value is TypingLanguage {
  return value === 'ru' || value === 'en' || value === 'be';
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null;
}
