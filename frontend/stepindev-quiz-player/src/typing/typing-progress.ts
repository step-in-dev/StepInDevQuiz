import { storageGet, storageRemove, storageSet } from '../storage';
import type { TypingLanguage } from './typing-document';

export interface TypingProgressEntry {
  bestCpm: number;
  bestAccuracy: number;
}

export type TypingProgressMap = Record<string, TypingProgressEntry>;

const PROGRESS_KEY = 'stepindev-typing-progress';
const LANGUAGE_KEY = 'stepindev-typing-language';
const KEYBOARD_KEY = 'stepindev-typing-keyboard';
const HANDS_KEY = 'stepindev-typing-hands';

export function readTypingProgress(): TypingProgressMap {
  const raw = storageGet(PROGRESS_KEY);
  if (!raw) {
    return {};
  }
  try {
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
  storageSet(PROGRESS_KEY, JSON.stringify(progress));
  return next;
}

export function readSavedLanguage(): TypingLanguage | null {
  const value = storageGet(LANGUAGE_KEY);
  return isTypingLanguage(value) ? value : null;
}

export function writeSavedLanguage(language: TypingLanguage): void {
  storageSet(LANGUAGE_KEY, language);
}

export function readKeyboardVisible(): boolean {
  return storageGet(KEYBOARD_KEY) !== '0';
}

export function writeKeyboardVisible(visible: boolean): void {
  storageSet(KEYBOARD_KEY, visible ? '1' : '0');
}

export function readHandsVisible(): boolean {
  return storageGet(HANDS_KEY) !== '0';
}

export function writeHandsVisible(visible: boolean): void {
  storageSet(HANDS_KEY, visible ? '1' : '0');
}

export function hasTypingResettableState(
  progress: TypingProgressMap = readTypingProgress(),
): boolean {
  return Object.keys(progress).length > 0 || !readKeyboardVisible() || !readHandsVisible();
}

export function resetTypingSession(): void {
  storageRemove(PROGRESS_KEY);
  storageRemove(KEYBOARD_KEY);
  storageRemove(HANDS_KEY);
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
