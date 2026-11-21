import { describe, expect, it } from 'vitest';
import type { TestDocument } from '../document';
import {
  emptyMatchingChoiceId,
  formatGradeStatus,
  type GradeResult,
  toSubmission,
} from './answers';

describe('formatGradeStatus', () => {
  it('keeps the single result line when every question is worth one point', () => {
    const result: GradeResult = {
      correct: 1,
      total: 2,
      questions: [
        { questionId: 'a', isCorrect: true },
        { questionId: 'b', isCorrect: false },
      ],
    };

    expect(formatGradeStatus(result, 2)).toBe('Результат: 1 из 2.');
  });

  it('shows correct count and points when the quiz is weighted', () => {
    const result: GradeResult = {
      correct: 3,
      total: 4,
      questions: [
        { questionId: 'a', isCorrect: true },
        { questionId: 'b', isCorrect: false },
      ],
    };

    expect(formatGradeStatus(result, 2)).toBe('Верно: 1 из 2. Баллы: 3 из 4.');
  });
});

describe('toSubmission', () => {
  it('keeps matching holes slot-aligned instead of compacting them', () => {
    const document: TestDocument = {
      id: 'quiz',
      title: 'Match',
      questions: [
        {
          id: 'q-match',
          prompt: 'Match',
          type: 'matching',
          terms: ['one', 'two', 'three'],
          choices: [
            { id: 'a', text: 'A' },
            { id: 'b', text: 'B' },
            { id: 'c', text: 'C' },
          ],
        },
      ],
    };

    const payload = toSubmission(document, { 'q-match': ['', 'b', 'a'] }, null, null, 0);

    expect(payload.answers).toEqual([
      {
        questionId: 'q-match',
        choiceIds: [emptyMatchingChoiceId, 'b', 'a'],
      },
    ]);
  });
});
