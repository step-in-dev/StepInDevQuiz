import { describe, expect, it } from 'vitest';
import type { StudentTypingTextDocument } from './typing-document';
import { applyKeyInput, computeMetrics, createTypingState } from './typing-engine';

const documentModel: StudentTypingTextDocument = {
  id: 't1',
  title: 'Проба',
  language: 'ru',
  category: null,
  body: 'кот',
  isBuiltIn: false,
};

describe('typing-engine', () => {
  it('blocks the cursor on a mistake and counts accuracy', () => {
    let state = createTypingState(documentModel);
    state = applyKeyInput(state, { key: 'к', code: 'KeyR', nowMs: 1000 });
    state = applyKeyInput(state, { key: 'и', code: 'KeyB', nowMs: 1100 });
    expect(state.index).toBe(1);
    expect(state.errorCount).toBe(1);
    expect(state.lastErrorKey).toBe('и');

    state = applyKeyInput(state, { key: 'о', code: 'KeyJ', nowMs: 1200 });
    state = applyKeyInput(state, { key: 'т', code: 'KeyN', nowMs: 1800 });
    expect(state.index).toBe(3);
    expect(state.finishedAtMs).toBe(1800);

    const metrics = computeMetrics(state, 1800);
    expect(metrics.accuracy).toBe(75);
    expect(metrics.progress).toBe(100);
    expect(metrics.weakChars).toEqual(['о']);
  });

  it('computes cpm after 500ms and ranks weak keys', () => {
    let state = createTypingState(documentModel);
    state = applyKeyInput(state, { key: 'к', code: 'KeyR', nowMs: 0 });
    expect(computeMetrics(state, 200).cpm).toBe(0);

    state = applyKeyInput(state, { key: 'а', code: 'KeyF', nowMs: 100 });
    state = applyKeyInput(state, { key: 'а', code: 'KeyF', nowMs: 200 });
    state = applyKeyInput(state, { key: 'о', code: 'KeyJ', nowMs: 700 });
    const metrics = computeMetrics(state, 700);
    expect(metrics.cpm).toBeGreaterThan(0);
    expect(metrics.wpm).toBe(Math.round(metrics.cpm / 5));
    expect(metrics.weakChars[0]).toBe('о');
  });

  it('restarts from a fresh state', () => {
    let state = createTypingState(documentModel);
    state = applyKeyInput(state, { key: 'к', code: 'KeyR', nowMs: 10 });
    const restarted = createTypingState(documentModel);
    expect(restarted.index).toBe(0);
    expect(restarted.totalKeystrokes).toBe(0);
    expect(state.index).toBe(1);
  });

  it('flags wrong layout without penalties or starting the timer', () => {
    let state = createTypingState(documentModel);
    state = applyKeyInput(state, { key: 'r', code: 'KeyR', nowMs: 1000 });
    expect(state.wrongLayout).toBe(true);
    expect(state.index).toBe(0);
    expect(state.errorCount).toBe(0);
    expect(state.totalKeystrokes).toBe(0);
    expect(state.errorSeq).toBe(0);
    expect(state.errorsByChar).toEqual({});
    expect(state.startedAtMs).toBeNull();
    expect(state.lastErrorKey).toBeNull();
    expect(state.lastErrorCode).toBeNull();

    // Another wrong-layout key on a different physical key keeps wrongLayout without penalties
    state = applyKeyInput(state, { key: 'x', code: 'KeyX', nowMs: 1200 });
    expect(state.wrongLayout).toBe(true);
    expect(state.errorCount).toBe(0);
    expect(state.totalKeystrokes).toBe(0);
    expect(state.startedAtMs).toBeNull();

    // Mid-text wrong layout preserves startedAtMs
    state = applyKeyInput(state, { key: 'к', code: 'KeyR', nowMs: 2000 });
    expect(state.wrongLayout).toBe(false);
    expect(state.startedAtMs).toBe(2000);
    state = applyKeyInput(state, { key: 'j', code: 'KeyJ', nowMs: 2500 });
    expect(state.wrongLayout).toBe(true);
    expect(state.startedAtMs).toBe(2000);
    expect(state.errorCount).toBe(0);
    expect(state.index).toBe(1);
  });

  it('clears wrongLayout on target-layout typo or correct key, keeps it on shared keys', () => {
    let state = createTypingState(documentModel);
    state = applyKeyInput(state, { key: 'x', code: 'KeyX', nowMs: 1000 });
    expect(state.wrongLayout).toBe(true);

    // Shared key counts as an ordinary error and keeps the banner visible
    state = applyKeyInput(state, { key: ' ', code: 'Space', nowMs: 1100 });
    expect(state.wrongLayout).toBe(true);
    expect(state.errorCount).toBe(1);
    expect(state.totalKeystrokes).toBe(1);
    expect(state.startedAtMs).toBe(1100);

    // Target-layout typo counts as an error and clears wrongLayout
    state = applyKeyInput(state, { key: 'а', code: 'KeyF', nowMs: 1200 });
    expect(state.wrongLayout).toBe(false);
    expect(state.errorCount).toBe(2);
    expect(state.totalKeystrokes).toBe(2);
    expect(state.lastErrorKey).toBe('а');
    expect(state.lastErrorCode).toBe('KeyF');

    // Wrong-layout key immediately after a normal typo clears stale error state without new error
    state = applyKeyInput(state, { key: 'x', code: 'KeyX', nowMs: 1300 });
    expect(state.wrongLayout).toBe(true);
    expect(state.lastErrorKey).toBeNull();
    expect(state.lastErrorCode).toBeNull();
    expect(state.errorCount).toBe(2);
    expect(state.totalKeystrokes).toBe(2);
  });
});
