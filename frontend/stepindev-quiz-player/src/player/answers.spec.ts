// @vitest-environment node
import { describe, expect, it } from 'vitest';
import type { TestDocument } from '../document';
import {
  emptyMatchingChoiceId,
  formatGradeStatus,
  type GradeResult,
  parseGradeResult,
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

  it('mentions partial answers when at least one question earned some points', () => {
    const result: GradeResult = {
      correct: 2,
      total: 3,
      questions: [
        { questionId: 'a', isCorrect: true, earnedPoints: 1, totalPoints: 1 },
        { questionId: 'b', isCorrect: false, earnedPoints: 1, totalPoints: 2 },
      ],
    };

    expect(formatGradeStatus(result, 2)).toBe('Верно: 1 из 2, частично: 1. Баллы: 2 из 3.');
  });

  it('does not count a malformed full-points miss as partial', () => {
    const result: GradeResult = {
      correct: 2,
      total: 3,
      questions: [
        { questionId: 'a', isCorrect: true, earnedPoints: 1, totalPoints: 1 },
        { questionId: 'b', isCorrect: false, earnedPoints: 2, totalPoints: 2 },
      ],
    };

    expect(formatGradeStatus(result, 2)).toBe('Верно: 1 из 2. Баллы: 2 из 3.');
  });
});

describe('parseGradeResult', () => {
  it('keeps earnedPoints and totalPoints when they are finite and non-negative', () => {
    expect(
      parseGradeResult({
        correct: 1,
        total: 2,
        questions: [
          {
            questionId: 'q1',
            isCorrect: false,
            earnedPoints: 1,
            totalPoints: 2,
          },
        ],
      }),
    ).toEqual({
      correct: 1,
      total: 2,
      questions: [
        {
          questionId: 'q1',
          isCorrect: false,
          earnedPoints: 1,
          totalPoints: 2,
        },
      ],
    });
  });

  it('leaves earnedPoints and totalPoints undefined when the payload omits them', () => {
    expect(
      parseGradeResult({
        correct: 1,
        total: 1,
        questions: [{ questionId: 'q1', isCorrect: true }],
      }),
    ).toEqual({
      correct: 1,
      total: 1,
      questions: [{ questionId: 'q1', isCorrect: true }],
    });
  });

  it('drops earnedPoints and totalPoints that are negative, NaN, or non-finite', () => {
    expect(
      parseGradeResult({
        correct: 0,
        total: 2,
        questions: [
          {
            questionId: 'q1',
            isCorrect: false,
            earnedPoints: -1,
            totalPoints: 2,
          },
          {
            questionId: 'q2',
            isCorrect: false,
            earnedPoints: Number.NaN,
            totalPoints: Number.POSITIVE_INFINITY,
          },
        ],
      }),
    ).toEqual({
      correct: 0,
      total: 2,
      questions: [
        { questionId: 'q1', isCorrect: false, totalPoints: 2 },
        { questionId: 'q2', isCorrect: false },
      ],
    });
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

  it('includes currentQuestion only when it is a positive integer', () => {
    const document: TestDocument = {
      id: 'quiz',
      title: 'Open',
      questions: [{ id: 'q1', prompt: 'Q', type: 'open-text', choices: [], terms: [] }],
    };

    expect(toSubmission(document, {}, null, null, 0, 3).currentQuestion).toBe(3);
    expect(toSubmission(document, {}, null, null, 0).currentQuestion).toBeUndefined();
    expect(toSubmission(document, {}, null, null, 0, 0).currentQuestion).toBeUndefined();
    expect(toSubmission(document, {}, null, null, 0, 1.5).currentQuestion).toBeUndefined();
  });
});
