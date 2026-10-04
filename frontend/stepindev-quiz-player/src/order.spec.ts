import { afterEach, describe, expect, it } from 'vitest';
import mixedJson from '../fixtures/mixed-document.json';
import sampleJson from '../fixtures/sample-document.json';
import { parseTestDocument, type TestDocument } from './document';
import {
  identityPresentation,
  isValidPresentation,
  orderStorageKey,
  resolvePresentation,
  shufflePresentation,
} from './order';

const sample = parseTestDocument(sampleJson);
const mixed = parseTestDocument(mixedJson);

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
});

describe('isValidPresentation', () => {
  it('accepts the identity order including empty open-text choices', () => {
    expect(isValidPresentation(mixed, identityPresentation(mixed))).toBe(true);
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
