import { afterEach, describe, expect, it } from 'vitest';
import matchingJson from '../../fixtures/matching-document.json';
import mixedJson from '../../fixtures/mixed-document.json';
import sampleJson from '../../fixtures/sample-document.json';
import { parseTestDocument, type TestDocument } from '../document';
import {
  identityPresentation,
  isValidPresentation,
  orderStorageKey,
  presentQuestions,
  resolvePresentation,
  shufflePresentation,
} from './order';

const sample = parseTestDocument(sampleJson);
const mixed = parseTestDocument(mixedJson);
const matching = parseTestDocument(matchingJson);

describe('shufflePresentation', () => {
  it('reorders questions and choices with Fisher-Yates', () => {
    const presentation = shufflePresentation(sample, () => 0);

    expect(presentation.questionIds).toEqual(['q-product', 'q-sum']);
    expect(presentation.choiceIdsByQuestion['q-sum']).toEqual(['b', 'c', 'a']);
    expect(presentation.choiceIdsByQuestion['q-product']).toEqual(['b', 'c', 'a']);
    expect(isValidPresentation(sample, presentation)).toBe(true);
  });

  it('leaves a single question in place and shuffles its choices', () => {
    const oneQuestion = withQuestions(sample, [sample.questions[0]!]);
    const presentation = shufflePresentation(oneQuestion, () => 0);
    expect(presentation.questionIds).toEqual(['q-sum']);
    expect(presentation.choiceIdsByQuestion['q-sum']).toEqual(['b', 'c', 'a']);
  });

  it('keeps order-question steps in document order', () => {
    const presentation = shufflePresentation(orderDocument, () => 0);

    expect(presentation.questionIds).toEqual(['q-order']);
    expect(presentation.choiceIdsByQuestion['q-order']).toEqual(['a', 'b', 'c']);
  });

  it('keeps question order in practice mode but still shuffles choices', () => {
    const practice = parseTestDocument({ ...sampleJson, practice: true });
    const presentation = shufflePresentation(practice, () => 0);

    expect(presentation.questionIds).toEqual(['q-sum', 'q-product']);
    expect(presentation.choiceIdsByQuestion['q-sum']).toEqual(['b', 'c', 'a']);
  });

  it('shuffles matching meanings and leaves terms in document order', () => {
    const presentation = shufflePresentation(matching, () => 0);
    const presented = presentQuestions(matching, presentation);

    expect(presentation.questionIds).toEqual(['q-match']);
    expect(presentation.choiceIdsByQuestion['q-match']).toEqual(['b', 'c', 'a']);
    expect(presented[0]?.terms).toEqual(['photosynthesis', 'respiration', 'transpiration']);
    expect(presented[0]?.choices.map((choice) => choice.id)).toEqual(['b', 'c', 'a']);
  });
});

describe('resolvePresentation', () => {
  afterEach(() => {
    sessionStorage.clear();
  });

  it('stores a shuffled order and reuses it on the next load', () => {
    const first = resolvePresentation(sample, sessionStorage, () => 0);
    expect(first.questionIds).toEqual(['q-product', 'q-sum']);

    const stored = sessionStorage.getItem(orderStorageKey(sample));
    expect(stored).toBe(JSON.stringify(first));

    const second = resolvePresentation(sample, sessionStorage, () => {
      throw new Error('must not shuffle again');
    });
    expect(second).toEqual(first);
  });

  it('replaces a stored order that is not a permutation of the document', () => {
    sessionStorage.setItem(
      orderStorageKey(sample),
      JSON.stringify({
        questionIds: ['q-sum'],
        choiceIdsByQuestion: identityPresentation(sample).choiceIdsByQuestion,
      }),
    );

    const presentation = resolvePresentation(sample, sessionStorage, () => 0);
    expect(presentation.questionIds).toEqual(['q-product', 'q-sum']);
    expect(JSON.parse(sessionStorage.getItem(orderStorageKey(sample))!)).toEqual(presentation);
  });

  it('replaces stored choice ids that do not match a question', () => {
    const identity = identityPresentation(mixed);
    sessionStorage.setItem(
      orderStorageKey(mixed),
      JSON.stringify({
        questionIds: identity.questionIds,
        choiceIdsByQuestion: {
          ...identity.choiceIdsByQuestion,
          'q-vowels': ['a', 'b'],
        },
      }),
    );

    const presentation = resolvePresentation(mixed, sessionStorage, () => 0);
    expect(presentation.questionIds).toEqual(['q-vowels', 'q-capital', 'q-sum']);
    expect(presentation.choiceIdsByQuestion['q-vowels']).toEqual(['b', 'c', 'a']);
  });

  it('reuses a stored order-step sequence when the document choices were reshuffled', () => {
    const stored = {
      questionIds: ['q-order'],
      choiceIdsByQuestion: { 'q-order': ['c', 'a', 'b'] },
    };
    sessionStorage.setItem(orderStorageKey(orderDocument), JSON.stringify(stored));

    const reshuffledDocument = withQuestions(orderDocument, [
      {
        ...orderDocument.questions[0]!,
        choices: [
          orderDocument.questions[0]!.choices[1]!,
          orderDocument.questions[0]!.choices[2]!,
          orderDocument.questions[0]!.choices[0]!,
        ],
      },
    ]);

    const presentation = resolvePresentation(reshuffledDocument, sessionStorage, () => {
      throw new Error('must not shuffle again');
    });
    expect(presentation).toEqual(stored);
  });
});

describe('isValidPresentation', () => {
  it('accepts the identity order including empty open-text choices', () => {
    expect(isValidPresentation(mixed, identityPresentation(mixed))).toBe(true);
  });

  it('accepts a shuffled order-question step list', () => {
    const identity = identityPresentation(orderDocument);
    expect(
      isValidPresentation(orderDocument, {
        ...identity,
        choiceIdsByQuestion: { 'q-order': ['b', 'c', 'a'] },
      }),
    ).toBe(true);
  });

  it('accepts a shuffled matching meaning list', () => {
    const identity = identityPresentation(matching);
    expect(
      isValidPresentation(matching, {
        ...identity,
        choiceIdsByQuestion: { 'q-match': ['b', 'c', 'a'] },
      }),
    ).toBe(true);
  });

  it('rejects duplicate question ids', () => {
    const identity = identityPresentation(sample);
    expect(
      isValidPresentation(sample, {
        questionIds: ['q-sum', 'q-sum'],
        choiceIdsByQuestion: identity.choiceIdsByQuestion,
      }),
    ).toBe(false);
  });
});

function withQuestions(document: TestDocument, questions: TestDocument['questions']): TestDocument {
  return { ...document, questions };
}

const orderDocument = parseTestDocument({
  id: 'order-quiz',
  title: 'Order',
  questions: [
    {
      id: 'q-order',
      prompt: 'Put the steps in order.',
      type: 'order',
      choices: [
        { id: 'a', text: 'Select the sky' },
        { id: 'b', text: 'Choose the sky layer' },
        { id: 'c', text: 'Choose Invert' },
      ],
    },
  ],
});
