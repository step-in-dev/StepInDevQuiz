import { detectWrongLayout } from './layout-detect';
import type { StudentTypingTextDocument, TypingLanguage } from './typing-document';

export interface TypingKeyInput {
  key: string;
  code: string;
  nowMs: number;
}

export interface TypingState {
  document: StudentTypingTextDocument;
  index: number;
  startedAtMs: number | null;
  finishedAtMs: number | null;
  totalKeystrokes: number;
  correctKeystrokes: number;
  errorCount: number;
  lastErrorKey: string | null;
  lastErrorCode: string | null;
  errorSeq: number;
  errorsByChar: Record<string, number>;
  consecutiveLayoutMismatches: number;
  suspectedLayout: TypingLanguage | null;
}

export interface TypingMetrics {
  elapsedMs: number;
  cpm: number;
  wpm: number;
  accuracy: number;
  progress: number;
  weakChars: string[];
}

export function createTypingState(document: StudentTypingTextDocument): TypingState {
  return {
    document,
    index: 0,
    startedAtMs: null,
    finishedAtMs: null,
    totalKeystrokes: 0,
    correctKeystrokes: 0,
    errorCount: 0,
    lastErrorKey: null,
    lastErrorCode: null,
    errorSeq: 0,
    errorsByChar: {},
    consecutiveLayoutMismatches: 0,
    suspectedLayout: null,
  };
}

export function applyKeyInput(state: TypingState, input: TypingKeyInput): TypingState {
  if (state.finishedAtMs !== null || input.key.length !== 1) {
    return state;
  }

  const expected = state.document.body[state.index];
  if (expected === undefined) {
    return state;
  }

  const startedAtMs = state.startedAtMs ?? input.nowMs;
  if (input.key === expected) {
    return applyCorrect(state, startedAtMs, input.nowMs);
  }

  return applyError(state, input, expected, startedAtMs);
}

export function computeMetrics(state: TypingState, nowMs: number): TypingMetrics {
  const elapsedMs =
    state.startedAtMs === null ? 0 : Math.max(0, (state.finishedAtMs ?? nowMs) - state.startedAtMs);
  const cpm = elapsedMs < 500 ? 0 : Math.round((state.correctKeystrokes / elapsedMs) * 60_000);
  const accuracy =
    state.totalKeystrokes === 0
      ? 100
      : Math.round((state.correctKeystrokes / state.totalKeystrokes) * 1000) / 10;
  const length = state.document.body.length;
  return {
    elapsedMs,
    cpm,
    wpm: Math.round(cpm / 5),
    accuracy,
    progress: length === 0 ? 0 : Math.round((state.index / length) * 100),
    weakChars: rankWeakChars(state.errorsByChar),
  };
}

function applyCorrect(state: TypingState, startedAtMs: number, nowMs: number): TypingState {
  const index = state.index + 1;
  const finished = index >= state.document.body.length;
  return {
    ...state,
    index,
    startedAtMs,
    finishedAtMs: finished ? nowMs : null,
    totalKeystrokes: state.totalKeystrokes + 1,
    correctKeystrokes: state.correctKeystrokes + 1,
    lastErrorKey: null,
    lastErrorCode: null,
    consecutiveLayoutMismatches: 0,
    suspectedLayout: null,
  };
}

function applyError(
  state: TypingState,
  input: TypingKeyInput,
  expected: string,
  startedAtMs: number,
): TypingState {
  const detected = detectWrongLayout(input.code, input.key, expected, state.document.language);
  const consecutive = detected === null ? 0 : state.consecutiveLayoutMismatches + 1;
  const errorsByChar = {
    ...state.errorsByChar,
    [expected]: (state.errorsByChar[expected] ?? 0) + 1,
  };
  return {
    ...state,
    startedAtMs,
    totalKeystrokes: state.totalKeystrokes + 1,
    errorCount: state.errorCount + 1,
    lastErrorKey: input.key,
    lastErrorCode: input.code,
    errorSeq: state.errorSeq + 1,
    errorsByChar,
    consecutiveLayoutMismatches: consecutive,
    suspectedLayout: consecutive >= 2 ? detected : null,
  };
}

function rankWeakChars(errorsByChar: Record<string, number>): string[] {
  return Object.entries(errorsByChar)
    .sort((left, right) => right[1] - left[1] || left[0].localeCompare(right[0]))
    .slice(0, 5)
    .map(([char]) => char);
}
