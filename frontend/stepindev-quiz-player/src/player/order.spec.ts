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

  it('keeps question order when questionShuffle is none', () => {
    const document = parseTestDocument({ ...sampleJson, questionShuffle: 'none' });
    const presentation = shufflePresentation(document, () => 0);

    expect(presentation.questionIds).toEqual(['q-sum', 'q-product']);
    expect(presentation.choiceIdsByQuestion['q-sum']).toEqual(['b', 'c', 'a']);
  });

  it('shuffles only within equal point groups', () => {
    const document = parseTestDocument({
      id: 'points-quiz',
      title: 'Points',
      questionShuffle: 'byPoints',
      questions: [
        {
          id: 'q1a',
          prompt: '1a',
          type: 'single-choice',
          points: 1,
          choices: [
            { id: 'a', text: 'A' },
            { id: 'b', text: 'B' },
          ],
        },
        {
          id: 'q1b',
          prompt: '1b',
          type: 'single-choice',
          points: 1,
          choices: [
            { id: 'a', text: 'A' },
            { id: 'b', text: 'B' },
          ],
        },
        {
          id: 'q2',
          prompt: '2',
          type: 'single-choice',
          points: 2,
          choices: [
            { id: 'a', text: 'A' },
            { id: 'b', text: 'B' },
          ],
        },
        {
          id: 'q3a',
          prompt: '3a',
          type: 'single-choice',
          points: 3,
          choices: [
            { id: 'a', text: 'A' },
            { id: 'b', text: 'B' },
          ],
        },
        {
          id: 'q3b',
          prompt: '3b',
          type: 'single-choice',
          points: 3,
          choices: [
            { id: 'a', text: 'A' },
            { id: 'b', text: 'B' },
          ],
        },
      ],
    });
    const presentation = shufflePresentation(document, () => 0);

    expect(presentation.questionIds).toEqual(['q1b', 'q1a', 'q2', 'q3b', 'q3a']);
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
      questionShuffle: 'all' as const,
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

  it('rejects a stored full shuffle after switching to none', () => {
    const shuffled = {
      questionIds: ['q-product', 'q-sum'],
      choiceIdsByQuestion: identityPresentation(sample).choiceIdsByQuestion,
      questionShuffle: 'all' as const,
    };
    sessionStorage.setItem(orderStorageKey(sample), JSON.stringify(shuffled));

    const noneDocument = parseTestDocument({ ...sampleJson, questionShuffle: 'none' });
    const presentation = resolvePresentation(noneDocument, sessionStorage, () => 0);

    expect(presentation.questionIds).toEqual(['q-sum', 'q-product']);
    expect(presentation.questionShuffle).toBe('none');
  });

  it('rebuilds after switching from none to all', () => {
    const noneDocument = parseTestDocument({ ...sampleJson, questionShuffle: 'none' });
    resolvePresentation(noneDocument, sessionStorage, () => 0);

    const allDocument = parseTestDocument({ ...sampleJson, questionShuffle: 'all' });
    const presentation = resolvePresentation(allDocument, sessionStorage, () => 0);

    expect(presentation.questionIds).toEqual(['q-product', 'q-sum']);
    expect(presentation.questionShuffle).toBe('all');
  });

  it('rebuilds after switching from none to byPoints', () => {
    const documentBase = {
      id: 'points-quiz',
      title: 'Points',
      questions: [
        {
          id: 'q1a',
          prompt: '1a',
          type: 'single-choice' as const,
          points: 1,
          choices: [
            { id: 'a', text: 'A' },
            { id: 'b', text: 'B' },
          ],
        },
        {
          id: 'q1b',
          prompt: '1b',
          type: 'single-choice' as const,
          points: 1,
          choices: [
            { id: 'a', text: 'A' },
            { id: 'b', text: 'B' },
          ],
        },
      ],
    };
    const noneDocument = parseTestDocument({ ...documentBase, questionShuffle: 'none' });
    resolvePresentation(noneDocument, sessionStorage, () => 0);

    const byPointsDocument = parseTestDocument({ ...documentBase, questionShuffle: 'byPoints' });
    const presentation = resolvePresentation(byPointsDocument, sessionStorage, () => 0);

    expect(presentation.questionIds).toEqual(['q1b', 'q1a']);
    expect(presentation.questionShuffle).toBe('byPoints');
  });

  it('rejects a stored byPoints order that breaks after point edits', () => {
    const document = parseTestDocument({
      id: 'points-quiz',
      title: 'Points',
      questionShuffle: 'byPoints',
      questions: [
        {
          id: 'q1a',
          prompt: '1a',
          type: 'single-choice',
          points: 1,
          choices: [
            { id: 'a', text: 'A' },
            { id: 'b', text: 'B' },
          ],
        },
        {
          id: 'q1b',
          prompt: '1b',
          type: 'single-choice',
          points: 1,
          choices: [
            { id: 'a', text: 'A' },
            { id: 'b', text: 'B' },
          ],
        },
      ],
    });
    sessionStorage.setItem(
      orderStorageKey(document),
      JSON.stringify({
        questionIds: ['q1b', 'q1a'],
        choiceIdsByQuestion: identityPresentation(document).choiceIdsByQuestion,
        questionShuffle: 'byPoints',
      }),
    );

    const edited = withQuestions(document, [
      { ...document.questions[0]!, points: 2 },
      document.questions[1]!,
    ]);
    const presentation = resolvePresentation(edited, sessionStorage, () => 0);
    expect(presentation.questionIds).toEqual(['q1a', 'q1b']);
    expect(presentation.questionShuffle).toBe('byPoints');
  });

  it('rejects a stored full shuffle that breaks by-points slots', () => {
    const document = parseTestDocument({
      id: 'points-quiz',
      title: 'Points',
      questionShuffle: 'byPoints',
      questions: [
        {
          id: 'q1',
          prompt: '1',
          type: 'single-choice',
          points: 1,
          choices: [
            { id: 'a', text: 'A' },
            { id: 'b', text: 'B' },
          ],
        },
        {
          id: 'q2',
          prompt: '2',
          type: 'single-choice',
          points: 2,
          choices: [
            { id: 'a', text: 'A' },
            { id: 'b', text: 'B' },
          ],
        },
      ],
    });
    sessionStorage.setItem(
      orderStorageKey(document),
      JSON.stringify({
        questionIds: ['q2', 'q1'],
        choiceIdsByQuestion: identityPresentation(document).choiceIdsByQuestion,
        questionShuffle: 'byPoints',
      }),
    );

    const presentation = resolvePresentation(document, sessionStorage, () => 0);
    expect(presentation.questionIds).toEqual(['q1', 'q2']);
  });

  it('rebuilds a legacy stored order that omits questionShuffle', () => {
    sessionStorage.setItem(
      orderStorageKey(sample),
      JSON.stringify({
        questionIds: ['q-sum', 'q-product'],
        choiceIdsByQuestion: identityPresentation(sample).choiceIdsByQuestion,
      }),
    );

    const presentation = resolvePresentation(sample, sessionStorage, () => 0);
    expect(presentation.questionIds).toEqual(['q-product', 'q-sum']);
    expect(presentation.questionShuffle).toBe('all');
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
