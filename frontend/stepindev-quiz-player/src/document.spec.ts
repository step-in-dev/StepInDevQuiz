import { describe, expect, it } from 'vitest';
import { parseTestDocument, serializeTestDocument } from './document';
import {
  firstSampleQuestion,
  matching,
  matchingDocumentJson,
  mixed,
  openTextQuestion,
  orderDocumentJson,
  sample,
} from './test/player-harness';

describe('parseTestDocument', () => {
  it('round-trips the sample fixture', () => {
    const parsed = parseTestDocument(JSON.parse(serializeTestDocument(sample)));
    expect(parsed).toEqual(sample);
  });

  it('accepts multiple-choice and open-text questions', () => {
    expect(mixed.questions.map((question) => question.type)).toEqual([
      'single-choice',
      'multiple-choice',
      'open-text',
    ]);
    expect(openTextQuestion.choices).toEqual([]);
  });

  it('accepts order questions with at least three steps', () => {
    const document = parseTestDocument(orderDocumentJson);
    expect(document.questions[0]?.type).toBe('order');
    expect(document.questions[0]?.choices).toHaveLength(3);
  });

  it('rejects order questions with fewer than three steps', () => {
    expect(() =>
      parseTestDocument({
        ...orderDocumentJson,
        questions: [
          {
            id: 'q',
            prompt: 'Put the steps in order.',
            type: 'order',
            choices: [
              { id: 'a', text: 'First' },
              { id: 'b', text: 'Second' },
            ],
          },
        ],
      }),
    ).toThrow(/не меньше трёх вариантов/);
  });

  it('accepts matching questions with three to six pairs', () => {
    expect(matching.questions[0]?.type).toBe('matching');
    expect(matching.questions[0]?.terms).toEqual([
      'photosynthesis',
      'respiration',
      'transpiration',
    ]);
    expect(matching.questions[0]?.choices).toHaveLength(3);

    const sixPair = parseTestDocument({
      ...matchingDocumentJson,
      questions: [
        {
          id: 'q',
          prompt: 'Match each term to its meaning.',
          type: 'matching',
          terms: ['one', 'two', 'three', 'four', 'five', 'six'],
          choices: [
            { id: 'a', text: '1' },
            { id: 'b', text: '2' },
            { id: 'c', text: '3' },
            { id: 'd', text: '4' },
            { id: 'e', text: '5' },
            { id: 'f', text: '6' },
          ],
        },
      ],
    });
    expect(sixPair.questions[0]?.choices).toHaveLength(6);
  });

  it('rejects matching questions with fewer than three pairs', () => {
    expect(() =>
      parseTestDocument({
        ...matchingDocumentJson,
        questions: [
          {
            id: 'q',
            prompt: 'Match each term to its meaning.',
            type: 'matching',
            terms: ['one', 'two'],
            choices: [
              { id: 'a', text: '1' },
              { id: 'b', text: '2' },
            ],
          },
        ],
      }),
    ).toThrow(/не меньше трёх пар/);
  });

  it('rejects matching questions with more than six pairs', () => {
    expect(() =>
      parseTestDocument({
        ...matchingDocumentJson,
        questions: [
          {
            id: 'q',
            prompt: 'Match each term to its meaning.',
            type: 'matching',
            terms: ['one', 'two', 'three', 'four', 'five', 'six', 'seven'],
            choices: [
              { id: 'a', text: '1' },
              { id: 'b', text: '2' },
              { id: 'c', text: '3' },
              { id: 'd', text: '4' },
              { id: 'e', text: '5' },
              { id: 'f', text: '6' },
              { id: 'g', text: '7' },
            ],
          },
        ],
      }),
    ).toThrow(/не больше 6 пар/);
  });

  it('rejects terms on choice questions', () => {
    expect(() =>
      parseTestDocument({
        ...sample,
        questions: [
          {
            ...firstSampleQuestion,
            terms: ['not for this type'],
          },
        ],
      }),
    ).toThrow(/не должен содержать термины/);
  });

  it('rejects choices on open-text questions', () => {
    expect(() =>
      parseTestDocument({
        ...mixed,
        questions: [
          {
            id: 'q',
            prompt: 'Name?',
            type: 'open-text',
            choices: [
              { id: 'a', text: 'A' },
              { id: 'b', text: 'B' },
            ],
          },
        ],
      }),
    ).toThrow(/не должен содержать варианты/);
  });

  it('accepts an optional timeLimitMinutes in range', () => {
    const document = parseTestDocument({ ...sample, timeLimitMinutes: 15 });
    expect(document.timeLimitMinutes).toBe(15);
  });

  it('rejects timeLimitMinutes outside 1..60', () => {
    expect(() => parseTestDocument({ ...sample, timeLimitMinutes: 0 })).toThrow(/минут/);
    expect(() => parseTestDocument({ ...sample, timeLimitMinutes: 61 })).toThrow(/минут/);
    expect(() => parseTestDocument({ ...sample, timeLimitMinutes: 1.5 })).toThrow(/минут/);
  });

  it('accepts forwardOnly true and omits false or missing', () => {
    expect(parseTestDocument({ ...sample, forwardOnly: true }).forwardOnly).toBe(true);
    expect(parseTestDocument({ ...sample, forwardOnly: false }).forwardOnly).toBeUndefined();
    expect(parseTestDocument({ ...sample, forwardOnly: null }).forwardOnly).toBeUndefined();
    expect(parseTestDocument(sample).forwardOnly).toBeUndefined();
  });

  it('rejects a non-boolean forwardOnly', () => {
    expect(() => parseTestDocument({ ...sample, forwardOnly: 'yes' })).toThrow(/forwardOnly/);
  });

  it('accepts practice true and omits false or missing', () => {
    expect(parseTestDocument({ ...sample, practice: true }).practice).toBe(true);
    expect(parseTestDocument({ ...sample, practice: false }).practice).toBeUndefined();
    expect(parseTestDocument(sample).practice).toBeUndefined();
  });

  it('rejects practice with timeLimitMinutes', () => {
    expect(() => parseTestDocument({ ...sample, practice: true, timeLimitMinutes: 10 })).toThrow(
      /практики.*ограничение времени/i,
    );
  });

  it('rejects practice with forwardOnly', () => {
    expect(() => parseTestDocument({ ...sample, practice: true, forwardOnly: true })).toThrow(
      /практики.*возврат/i,
    );
  });

  it('accepts questionShuffle values and treats unknown as all', () => {
    expect(parseTestDocument({ ...sample, questionShuffle: 'none' }).questionShuffle).toBe('none');
    expect(parseTestDocument({ ...sample, questionShuffle: 'byPoints' }).questionShuffle).toBe(
      'byPoints',
    );
    expect(parseTestDocument({ ...sample, questionShuffle: 'all' }).questionShuffle).toBe('all');
    expect(parseTestDocument({ ...sample, questionShuffle: 'other' }).questionShuffle).toBe('all');
    expect(parseTestDocument(sample).questionShuffle).toBeUndefined();
  });

  it('rejects practice with questionShuffle', () => {
    expect(() => parseTestDocument({ ...sample, practice: true, questionShuffle: 'none' })).toThrow(
      /практики.*перемешивания/i,
    );
  });

  it('accepts optional question points and rejects out of range', () => {
    const withPoints = parseTestDocument({
      ...sample,
      questions: [{ ...firstSampleQuestion, points: 3 }, sample.questions[1]],
    });
    expect(withPoints.questions[0]?.points).toBe(3);

    expect(() =>
      parseTestDocument({
        ...sample,
        questions: [{ ...firstSampleQuestion, points: 0 }, sample.questions[1]],
      }),
    ).toThrow(/баллы/);

    expect(() =>
      parseTestDocument({
        ...sample,
        questions: [{ ...firstSampleQuestion, points: 6 }, sample.questions[1]],
      }),
    ).toThrow(/баллы/);
  });

  it('rejects answerKey without practice', () => {
    expect(() =>
      parseTestDocument({
        ...sample,
        answerKey: [{ questionId: 'q-sum', points: 1, correctChoiceIds: ['b'] }],
      }),
    ).toThrow(/практики/);
  });

  it('accepts answerKey in practice mode and round-trips', () => {
    const raw = {
      ...sample,
      practice: true,
      answerKey: [
        { questionId: 'q-sum', points: 1, correctChoiceIds: ['b'] },
        { questionId: 'q-product', points: 1, correctChoiceIds: ['b'] },
      ],
    };
    const document = parseTestDocument(raw);
    expect(document.practice).toBe(true);
    expect(document.answerKey).toHaveLength(2);
    expect(JSON.parse(serializeTestDocument(document)).answerKey).toHaveLength(2);
  });

  const imageHash = 'a'.repeat(64);

  it('accepts a relative question image path', () => {
    const document = parseTestDocument({
      ...sample,
      questions: [
        {
          ...firstSampleQuestion,
          image: { src: `images/${imageHash}`, width: 320, height: 200 },
        },
        sample.questions[1]!,
      ],
    });
    expect(document.questions[0]?.image).toEqual({
      src: `images/${imageHash}`,
      width: 320,
      height: 200,
    });
  });

  it('accepts a data URI question image', () => {
    const src = 'data:image/png;base64,iVBORw0KGgo=';
    const document = parseTestDocument({
      ...sample,
      questions: [
        {
          ...firstSampleQuestion,
          image: { src, width: 1, height: 1 },
        },
        sample.questions[1]!,
      ],
    });
    expect(document.questions[0]?.image?.src).toBe(src);
  });

  it('rejects external and malformed image src values', () => {
    expect(() =>
      parseTestDocument({
        ...sample,
        questions: [
          {
            ...firstSampleQuestion,
            image: { src: 'https://example.com/x.png', width: 1, height: 1 },
          },
          sample.questions[1]!,
        ],
      }),
    ).toThrow(/недопустимая ссылка/);

    expect(() =>
      parseTestDocument({
        ...sample,
        questions: [
          {
            ...firstSampleQuestion,
            image: { src: `images/${'g'.repeat(64)}`, width: 1, height: 1 },
          },
          sample.questions[1]!,
        ],
      }),
    ).toThrow(/недопустимая ссылка/);

    expect(() =>
      parseTestDocument({
        ...sample,
        questions: [
          {
            ...firstSampleQuestion,
            image: { src: `images/${imageHash}`, width: 0, height: 1 },
          },
          sample.questions[1]!,
        ],
      }),
    ).toThrow(/ширина изображения/);
  });
});
