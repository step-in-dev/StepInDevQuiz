import { describe, expect, it } from 'vitest';
import { buildCorrectOverlay, buildWrongOverlay, toPracticeDocument } from './review-document';
import type { ReviewQuestion, ReviewReport } from './review-types';

describe('toPracticeDocument', () => {
  it('maps all five question types into a practice document and presentation', () => {
    const questions = [
      choiceQuestion('q-single', 1, 'single-choice'),
      choiceQuestion('q-multi', 2, 'multiple-choice'),
      openQuestion(),
      matchQuestion(),
      orderQuestion(),
    ];
    const { document, presentation } = toPracticeDocument(report(questions), questions, (id) =>
      id === 'img-1' ? '/images/img-1?token=t' : '',
    );

    expect(document.practice).toBe(true);
    expect(document.questions).toHaveLength(5);
    expect(document.answerKey).toHaveLength(5);
    expect(presentation.questionIds).toEqual(questions.map((question) => question.questionId));
    expect(presentation.questionShuffle).toBe('none');

    const single = document.questions[0]!;
    expect(single.type).toBe('single-choice');
    expect(single.choices.map((choice) => choice.id)).toEqual(['q-single-ok', 'q-single-no']);
    expect(single.image).toEqual({ src: '/images/img-1?token=t', width: 10, height: 8 });
    expect(document.answerKey?.[0]).toEqual({
      questionId: 'q-single',
      points: 1,
      correctChoiceIds: ['q-single-ok'],
    });

    const open = document.questions[2]!;
    expect(open.type).toBe('open-text');
    expect(open.choices).toEqual([]);
    expect(document.answerKey?.[2]).toEqual({
      questionId: 'q-open',
      points: 1,
      acceptedAnswer: 'Париж',
    });

    const matching = document.questions[3]!;
    expect(matching.terms).toEqual(['A', 'B']);
    expect(matching.choices.map((choice) => choice.id)).toEqual(['match-0', 'match-1']);
    expect(document.answerKey?.[3]?.sequence).toEqual(['match-0', 'match-1']);

    const order = document.questions[4]!;
    expect(order.choices.map((choice) => choice.id)).toEqual(['step-0', 'step-1']);
    expect(document.answerKey?.[4]?.sequence).toEqual(['step-0', 'step-1']);
  });

  it('deterministically shuffles order and matching so they do not open already solved', () => {
    const order = orderQuestion();
    const matching = matchQuestion();
    const first = toPracticeDocument(report([order, matching]), [order, matching], () => '');
    const second = toPracticeDocument(report([order, matching]), [order, matching], () => '');

    expect(first.presentation.choiceIdsByQuestion['q-order']).toEqual(
      second.presentation.choiceIdsByQuestion['q-order'],
    );
    expect(first.presentation.choiceIdsByQuestion['q-match']).toEqual(
      second.presentation.choiceIdsByQuestion['q-match'],
    );
    expect(first.presentation.choiceIdsByQuestion['q-order']).not.toEqual(['step-0', 'step-1']);
    expect(first.presentation.choiceIdsByQuestion['q-match']).not.toEqual(['match-0', 'match-1']);
  });
});

describe('buildWrongOverlay', () => {
  it('highlights only the single most frequent wrong choice and keeps the first on a tie', () => {
    const question = choiceQuestion('q-single', 1, 'single-choice');
    question.choices = [
      { choiceId: 'ok', text: 'Верный', isCorrect: true, count: 4, percent: 40 },
      { choiceId: 'first', text: 'А', isCorrect: false, count: 3, percent: 30 },
      { choiceId: 'second', text: 'Б', isCorrect: false, count: 3, percent: 30 },
      { choiceId: 'rare', text: 'В', isCorrect: false, count: 1, percent: 10 },
    ];

    expect(buildWrongOverlay(question)).toEqual({
      kind: 'wrong',
      variant: 'choice',
      choiceId: 'first',
      badge: '3 из 10',
    });

    question.choices[2] = {
      choiceId: 'second',
      text: 'Б',
      isCorrect: false,
      count: 5,
      percent: 50,
    };
    expect(buildWrongOverlay(question)).toMatchObject({
      kind: 'wrong',
      variant: 'choice',
      choiceId: 'second',
    });
  });

  it('returns null when no wrong answers exist', () => {
    const question = choiceQuestion('q-ok', 1, 'single-choice');
    question.choices = [
      { choiceId: 'ok', text: 'Верный', isCorrect: true, count: 10, percent: 100 },
    ];
    expect(buildWrongOverlay(question)).toBeNull();
    expect(buildWrongOverlay(openQuestion())).not.toBeNull();
    const emptyOpen = openQuestion();
    emptyOpen.openText = { acceptedAnswer: 'Париж', wrongAnswers: [], otherWrongCount: 0 };
    expect(buildWrongOverlay(emptyOpen)).toBeNull();
  });

  it('builds captions for open-text, order, and matching overlays', () => {
    expect(buildWrongOverlay(openQuestion())).toEqual({
      kind: 'wrong',
      variant: 'text',
      text: 'Лион',
      caption: 'Частая ошибка · 2 из 10',
    });
    expect(buildWrongOverlay(orderQuestion())).toEqual({
      kind: 'wrong',
      variant: 'order',
      sequence: ['Проверьте вывод', 'Вызовите `print()`'],
      caption: 'Частая ошибка · 4 из 10',
    });
    expect(buildWrongOverlay(matchQuestion())).toEqual({
      kind: 'wrong',
      variant: 'matching',
      termMatches: [{ text: '2', badge: '3 из 10' }, null],
    });
  });
});

describe('buildCorrectOverlay', () => {
  it('returns the accepted answer, sequence, matches, and correct choice ids', () => {
    expect(buildCorrectOverlay(choiceQuestion('q-single', 1, 'single-choice'))).toEqual({
      kind: 'correct',
      variant: 'choice',
      choiceIds: ['q-single-ok'],
    });
    expect(buildCorrectOverlay(openQuestion())).toEqual({
      kind: 'correct',
      variant: 'text',
      text: 'Париж',
    });
    expect(buildCorrectOverlay(orderQuestion())).toEqual({
      kind: 'correct',
      variant: 'order',
      sequence: ['Вызовите `print()`', 'Проверьте вывод'],
    });
    expect(buildCorrectOverlay(matchQuestion())).toEqual({
      kind: 'correct',
      variant: 'matching',
      matches: ['1', '2'],
    });
  });
});

function report(questions: ReviewQuestion[]): ReviewReport {
  return {
    quizId: 'quiz',
    title: 'Контрольная',
    submittedAttempts: 10,
    latestSubmittedAt: null,
    questions,
  };
}

function choiceQuestion(
  id: string,
  number: number,
  type: 'single-choice' | 'multiple-choice',
): ReviewQuestion {
  return {
    questionId: id,
    number,
    prompt: 'Выберите ответ',
    type,
    isDeleted: false,
    seenCount: 10,
    answeredCount: 8,
    correctCount: 6,
    wrongCount: 2,
    skippedCount: 2,
    correctPercent: 60,
    image: id === 'q-single' ? { id: 'img-1', width: 10, height: 8 } : undefined,
    choices: [
      { choiceId: `${id}-ok`, text: 'Верный', isCorrect: true, count: 6, percent: 60 },
      { choiceId: `${id}-no`, text: 'Неверный', isCorrect: false, count: 2, percent: 20 },
    ],
  };
}

function openQuestion(): ReviewQuestion {
  return {
    questionId: 'q-open',
    number: 3,
    prompt: 'Столица Франции?',
    type: 'open-text',
    isDeleted: false,
    seenCount: 10,
    answeredCount: 8,
    correctCount: 5,
    wrongCount: 3,
    skippedCount: 2,
    correctPercent: 50,
    openText: {
      acceptedAnswer: 'Париж',
      wrongAnswers: [{ text: 'Лион', count: 2 }],
      otherWrongCount: 1,
    },
  };
}

function matchQuestion(): ReviewQuestion {
  return {
    questionId: 'q-match',
    number: 4,
    prompt: 'Соотнесите',
    type: 'matching',
    isDeleted: false,
    seenCount: 10,
    answeredCount: 9,
    correctCount: 4,
    wrongCount: 5,
    skippedCount: 1,
    correctPercent: 40,
    matching: {
      terms: [
        {
          term: 'A',
          expectedMatch: '1',
          correctCount: 6,
          wrongCount: 3,
          wrongMatches: [{ text: '2', count: 3 }],
        },
        {
          term: 'B',
          expectedMatch: '2',
          correctCount: 9,
          wrongCount: 0,
          wrongMatches: [],
        },
      ],
    },
  };
}

function orderQuestion(): ReviewQuestion {
  return {
    questionId: 'q-order',
    number: 5,
    prompt: 'Расставьте шаги',
    type: 'order',
    isDeleted: false,
    seenCount: 10,
    answeredCount: 7,
    correctCount: 2,
    wrongCount: 5,
    skippedCount: 3,
    correctPercent: 20,
    order: {
      correctSequence: ['Вызовите `print()`', 'Проверьте вывод'],
      wrongSequences: [{ sequence: ['Проверьте вывод', 'Вызовите `print()`'], count: 4 }],
    },
  };
}
