import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';
import type { AnswerKeyEntry, Question, TestDocument } from '../document';
import type { AnswerMap, AnswerValue } from './answers';
import { gradeLocally } from './grade-local';

interface GradingCase {
  name: string;
  question: {
    id: string;
    type: string;
    points: number;
    correctChoiceIds?: string[];
    acceptedAnswer?: string;
    sequence?: string[];
  };
  answer: AnswerValue;
  expectedCorrect: boolean;
}

const fixturePath = join(
  dirname(fileURLToPath(import.meta.url)),
  '../../../../tests/fixtures/grading-cases.json',
);

const cases = JSON.parse(readFileSync(fixturePath, 'utf8')) as GradingCase[];

describe('gradeLocally shared fixture', () => {
  for (const gradingCase of cases) {
    it(gradingCase.name, () => {
      const document = buildDocument(gradingCase);
      const answers: AnswerMap = { [gradingCase.question.id]: gradingCase.answer };
      const result = gradeLocally(document, answers);
      const grade = result.questions.find((item) => item.questionId === gradingCase.question.id);
      expect(grade?.isCorrect).toBe(gradingCase.expectedCorrect);
    });
  }
});

function buildDocument(gradingCase: GradingCase): TestDocument {
  const question = toQuestion(gradingCase);
  const entry = toAnswerKey(gradingCase);
  return {
    id: 'fixture',
    title: 'Fixture',
    practice: true,
    questions: [question],
    answerKey: [entry],
  };
}

function toQuestion(gradingCase: GradingCase): Question {
  const { id, type } = gradingCase.question;
  if (type === 'open-text') {
    return { id, prompt: id, type: 'open-text', choices: [], terms: [] };
  }

  if (type === 'matching') {
    const sequence = gradingCase.question.sequence ?? [];
    return {
      id,
      prompt: id,
      type: 'matching',
      choices: sequence.map((choiceId) => ({ id: choiceId, text: choiceId })),
      terms: sequence.map((_, index) => `t${index}`),
    };
  }

  if (type === 'order') {
    const sequence = gradingCase.question.sequence ?? [];
    return {
      id,
      prompt: id,
      type: 'order',
      choices: sequence.map((choiceId) => ({ id: choiceId, text: choiceId })),
      terms: [],
    };
  }

  const choiceIds =
    gradingCase.question.correctChoiceIds ??
    (typeof gradingCase.answer === 'string' ? [gradingCase.answer] : gradingCase.answer);
  const extras = Array.isArray(gradingCase.answer) ? gradingCase.answer : [gradingCase.answer];
  const allIds = [...new Set([...choiceIds, ...extras.filter((item) => typeof item === 'string')])];
  return {
    id,
    prompt: id,
    type: type as 'single-choice' | 'multiple-choice',
    choices: allIds.map((choiceId) => ({ id: choiceId, text: choiceId })),
    terms: [],
  };
}

function toAnswerKey(gradingCase: GradingCase): AnswerKeyEntry {
  const { id, points, correctChoiceIds, acceptedAnswer, sequence } = gradingCase.question;
  return {
    questionId: id,
    points,
    ...(correctChoiceIds ? { correctChoiceIds } : {}),
    ...(acceptedAnswer !== undefined ? { acceptedAnswer } : {}),
    ...(sequence ? { sequence } : {}),
  };
}
