import { describe, expect, it } from 'vitest';
import { formatGradeStatus, type GradeResult } from './answers';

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

    expect(formatGradeStatus(result, 2)).toBe('Верно: 1 из 2 · баллы: 3 из 4.');
  });
});
