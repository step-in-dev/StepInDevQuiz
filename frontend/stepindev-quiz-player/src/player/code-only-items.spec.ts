import { afterEach, describe, expect, it } from 'vitest';
import { CROSSWORD_TAG } from '../constants';
import { defineCrosswordElement } from '../crossword/crossword-element';
import { parseTestDocument, type Question } from '../document';
import {
  clearPlayerDom,
  jsonResponse,
  mountEmbedded,
  seedOrder,
  stubFetch,
  waitFor,
} from '../test/player-harness';
import { definePlayerElement } from './player-element';
import { paintReviewOverlay } from './review-overlay';

definePlayerElement();
defineCrosswordElement();

afterEach(clearPlayerDom);

function quizDocument(question: Record<string, unknown>) {
  return parseTestDocument({
    id: 'code-only-quiz',
    title: 'Code',
    questions: [question],
  });
}

function choiceText(root: ParentNode, choiceId: string): Element | null | undefined {
  return root
    .querySelector(`input[value="${choiceId}"]`)
    ?.closest('label')
    ?.querySelector('.choice-text');
}

async function mountQuestion(question: Record<string, unknown>): Promise<ShadowRoot> {
  const document = quizDocument(question);
  seedOrder(document);
  const player = mountEmbedded(document);
  await waitFor(() => player.shadowRoot?.querySelector('fieldset') instanceof HTMLElement);
  const root = player.shadowRoot;
  if (root === null) {
    throw new Error('Expected player shadow root.');
  }

  return root;
}

describe('code-only choice items', () => {
  it('marks a standalone code option and drops raw backticks', async () => {
    const root = await mountQuestion({
      id: 'q-choice',
      prompt: 'What is the name?',
      type: 'single-choice',
      choices: [
        { id: 'a', text: '`def move_up2_right():`' },
        { id: 'b', text: 'plain option' },
      ],
    });

    const codeOnly = choiceText(root, 'a');
    expect(codeOnly?.classList.contains('is-code-only')).toBe(true);
    expect(codeOnly?.querySelector('code.inline')?.textContent).toBe('def move_up2_right():');
    expect(codeOnly?.textContent).toBe('def move_up2_right():');
    expect(codeOnly?.textContent).not.toContain('`');
  });

  it('treats surrounding whitespace around a single code span as code-only', async () => {
    const root = await mountQuestion({
      id: 'q-choice',
      prompt: 'What is assigned?',
      type: 'multiple-choice',
      choices: [
        { id: 'a', text: '  `x = 1`  ' },
        { id: 'b', text: 'plain option' },
      ],
    });

    const codeOnly = choiceText(root, 'a');
    expect(codeOnly?.classList.contains('is-code-only')).toBe(true);
    expect(codeOnly?.querySelector('code.inline')?.textContent).toBe('x = 1');
  });

  it('does not treat a trailing newline around a single code span as code-only', async () => {
    const root = await mountQuestion({
      id: 'q-choice',
      prompt: 'What is x?',
      type: 'single-choice',
      choices: [
        { id: 'a', text: '`x`\n' },
        { id: 'b', text: 'plain option' },
      ],
    });

    const wrapped = choiceText(root, 'a');
    expect(wrapped?.classList.contains('is-code-only')).toBe(false);
    expect(wrapped?.querySelector('code.inline')?.textContent).toBe('x');
  });

  it('does not mark prose or multi-span options as code-only', async () => {
    const root = await mountQuestion({
      id: 'q-choice',
      prompt: 'Pick the description.',
      type: 'single-choice',
      choices: [
        { id: 'a', text: 'Вызывает `step()`' },
        { id: 'b', text: '`a` и `b`' },
      ],
    });

    const prose = choiceText(root, 'a');
    const multi = choiceText(root, 'b');
    expect(prose?.classList.contains('is-code-only')).toBe(false);
    expect(prose?.querySelector('code.inline')?.textContent).toBe('step()');
    expect(multi?.classList.contains('is-code-only')).toBe(false);
    expect(
      [...(multi?.querySelectorAll('code.inline') ?? [])].map((node) => node.textContent),
    ).toEqual(['a', 'b']);
  });

  it('marks a standalone code option in the review overlay', () => {
    const question: Question = {
      id: 'q-choice',
      prompt: 'What is the name?',
      type: 'single-choice',
      choices: [
        { id: 'a', text: '`def move_up2_right():`' },
        { id: 'b', text: 'plain option' },
      ],
      terms: [],
    };

    const fieldset = document.createElement('fieldset');
    paintReviewOverlay(document, fieldset, question, {
      kind: 'correct',
      variant: 'choice',
      choiceIds: ['a'],
    });

    const codeOnly = choiceText(fieldset, 'a');
    expect(codeOnly?.classList.contains('is-code-only')).toBe(true);
    expect(codeOnly?.textContent).toBe('def move_up2_right():');
    expect(fieldset.textContent).not.toContain('`def move_up2_right():`');
  });
});

describe('code-only order steps', () => {
  const allCodeChoices = [
    { id: 'a', text: '`i = 1`' },
    { id: 'b', text: '`while i <= n:`' },
    { id: 'c', text: '    `print(i)`' },
  ];

  it('marks an all-code Order question as Parsons code lines', async () => {
    const root = await mountQuestion({
      id: 'q-order',
      prompt: 'Put the Python lines in order.',
      type: 'order',
      choices: allCodeChoices,
    });

    const list = root.querySelector('.steps');
    const steps = [...(list?.querySelectorAll('.step') ?? [])];
    expect(steps).toHaveLength(3);
    expect(steps.every((step) => step.querySelector('.choice-text.is-code-only') !== null)).toBe(
      true,
    );
    expect(list?.classList.contains('is-code-steps')).toBe(true);
  });

  it('marks only code steps when an Order question mixes prose', async () => {
    const root = await mountQuestion({
      id: 'q-order',
      prompt: 'Put the steps in order.',
      type: 'order',
      choices: [
        { id: 'a', text: 'Select the sky' },
        { id: 'b', text: '`print(i)`' },
        { id: 'c', text: 'Choose Invert' },
      ],
    });

    const list = root.querySelector('.steps');
    const steps = [...(list?.querySelectorAll('.step') ?? [])];
    expect(steps.map((step) => step.querySelector('.choice-text.is-code-only') !== null)).toEqual([
      false,
      true,
      false,
    ]);
    expect(list?.classList.contains('is-code-steps')).toBe(false);
  });

  it('applies the same code-step classes in the review overlay', () => {
    const question: Question = {
      id: 'q-order',
      prompt: 'Put the Python lines in order.',
      type: 'order',
      choices: allCodeChoices,
      terms: [],
    };
    const sequence = allCodeChoices.map((choice) => choice.text);

    for (const overlay of [
      { kind: 'correct' as const, variant: 'order' as const, sequence },
      { kind: 'wrong' as const, variant: 'order' as const, sequence, caption: 'Неверно' },
    ]) {
      const fieldset = document.createElement('fieldset');
      paintReviewOverlay(document, fieldset, question, overlay);
      const list = fieldset.querySelector('.steps');
      const steps = [...(list?.querySelectorAll('.step') ?? [])];
      expect(steps.every((step) => step.querySelector('.choice-text.is-code-only') !== null)).toBe(
        true,
      );
      expect(list?.classList.contains('is-code-steps')).toBe(true);
    }
  });

  it('keeps mixed Order review overlays on uniform cards', () => {
    const mixed = [
      { id: 'a', text: 'Select the sky' },
      { id: 'b', text: '`print(i)`' },
      { id: 'c', text: 'Choose Invert' },
    ];
    const question: Question = {
      id: 'q-order',
      prompt: 'Put the steps in order.',
      type: 'order',
      choices: mixed,
      terms: [],
    };

    const fieldset = document.createElement('fieldset');
    paintReviewOverlay(document, fieldset, question, {
      kind: 'correct',
      variant: 'order',
      sequence: mixed.map((choice) => choice.text),
    });

    const list = fieldset.querySelector('.steps');
    const steps = [...(list?.querySelectorAll('.step') ?? [])];
    expect(steps.map((step) => step.querySelector('.choice-text.is-code-only') !== null)).toEqual([
      false,
      true,
      false,
    ]);
    expect(list?.classList.contains('is-code-steps')).toBe(false);
    expect(fieldset.textContent).not.toContain('`print(i)`');
  });
});

describe('code-only matching terms and meanings', () => {
  const matchingQuestion = {
    id: 'q-match',
    prompt: 'Match each term to its meaning.',
    type: 'matching',
    terms: ['`def`', 'отступ', 'Оператор `mod`'],
    choices: [
      { id: 'a', text: '`step2()`' },
      { id: 'b', text: 'пробел слева' },
      { id: 'c', text: 'вызывает `step2()`' },
    ],
  };

  it('parses matching terms and meanings in the live player', async () => {
    const root = await mountQuestion(matchingQuestion);

    const terms = [...root.querySelectorAll('.match-term')];
    expect(terms[0]?.classList.contains('is-code-only')).toBe(true);
    expect(terms[0]?.querySelector('code.inline')?.textContent).toBe('def');
    expect(terms[0]?.textContent).toBe('def');
    expect(terms[0]?.innerHTML).toBe('<code class="inline">def</code>');

    const defSlot = terms[0]?.nextElementSibling;
    expect(defSlot?.getAttribute('aria-label')).toBe('Значение для def');

    expect(terms[1]?.classList.contains('is-code-only')).toBe(false);
    expect(terms[1]?.querySelector('code')).toBeNull();
    expect(terms[1]?.textContent).toBe('отступ');

    expect(terms[2]?.classList.contains('is-code-only')).toBe(false);
    expect(terms[2]?.querySelector('code.inline')?.textContent).toBe('mod');

    const byId = Object.fromEntries(
      [...root.querySelectorAll<HTMLElement>('.match-meaning')].map((card) => [
        card.dataset.choiceId,
        card.querySelector('.choice-text'),
      ]),
    );
    expect(byId.a?.classList.contains('is-code-only')).toBe(true);
    expect(byId.a?.querySelector('code.inline')?.textContent).toBe('step2()');
    expect(byId.c?.classList.contains('is-code-only')).toBe(false);
    expect(byId.c?.querySelector('code.inline')?.textContent).toBe('step2()');
  });

  it('parses matching terms in the review overlay without raw backticks', () => {
    const question: Question = {
      id: matchingQuestion.id,
      prompt: matchingQuestion.prompt,
      type: 'matching',
      terms: matchingQuestion.terms,
      choices: matchingQuestion.choices,
    };

    for (const overlay of [
      {
        kind: 'correct' as const,
        variant: 'matching' as const,
        matches: ['`step2()`', 'пробел слева', 'вызывает `step2()`'],
      },
      {
        kind: 'wrong' as const,
        variant: 'matching' as const,
        termMatches: [
          { text: '`step2()`', badge: 'Частая ошибка' },
          null,
          { text: 'вызывает `step2()`', badge: 'Частая ошибка' },
        ],
      },
    ]) {
      const fieldset = document.createElement('fieldset');
      paintReviewOverlay(document, fieldset, question, overlay);
      const terms = [...fieldset.querySelectorAll('.match-term')];
      expect(terms[0]?.classList.contains('is-code-only')).toBe(true);
      expect(terms[0]?.textContent).toBe('def');
      expect(terms[0]?.textContent).not.toContain('`');
      expect(terms[1]?.textContent).toBe('отступ');
      expect(terms[2]?.querySelector('code.inline')?.textContent).toBe('mod');

      const meanings = [...fieldset.querySelectorAll('.match-meaning .choice-text')];
      expect(meanings[0]?.classList.contains('is-code-only')).toBe(true);
      expect(meanings[0]?.textContent).toBe('step2()');
      if (overlay.kind === 'correct') {
        expect(meanings).toHaveLength(3);
        expect(meanings[1]?.classList.contains('is-code-only')).toBe(false);
        expect(meanings[1]?.textContent).toBe('пробел слева');
        expect(meanings[2]?.classList.contains('is-code-only')).toBe(false);
        expect(meanings[2]?.querySelector('code.inline')?.textContent).toBe('step2()');
      } else {
        expect(meanings).toHaveLength(2);
        expect(meanings[1]?.classList.contains('is-code-only')).toBe(false);
        expect(meanings[1]?.querySelector('code.inline')?.textContent).toBe('step2()');
      }

      expect(fieldset.textContent).not.toContain('`def`');
      expect(fieldset.textContent).not.toContain('`step2()`');
    }
  });
});

describe('code-only stylesheet contract', () => {
  it('ships translucent inline-bg and code-only card rules in the player sheet', async () => {
    const root = await mountQuestion({
      id: 'q-choice',
      prompt: 'What is printed?',
      type: 'single-choice',
      choices: [
        { id: 'a', text: '`print(1)`' },
        { id: 'b', text: 'nothing' },
      ],
    });

    const styles = root.querySelector('style')?.textContent ?? '';
    expect(styles).toContain('--inline-bg: rgba(');
    expect(styles).toMatch(
      /\.choice-text\.is-code-only > \.inline[\s\S]*?background:\s*transparent/,
    );
    expect(styles).toContain('.steps.is-code-steps');
    expect(styles).toContain('.steps.is-code-steps > :where(.step)');
    expect(styles).not.toMatch(/\.steps\.is-code-steps\s*>\s*\.step\s*\{/);
    const parsons = styles.indexOf('.steps.is-code-steps > :where(.step)');
    expect(styles.indexOf('.step:hover', parsons)).toBeGreaterThan(parsons);
    expect(styles.indexOf('.step.is-review-wrong', parsons)).toBeGreaterThan(parsons);
  });
});

describe('crossword clue banner', () => {
  it('keeps the inline-code pill next to banner meta for a code-only clue', async () => {
    stubFetch(async () =>
      jsonResponse({
        id: 'play-elif',
        title: 'Python',
        rows: 1,
        columns: 4,
        across: [{ number: 1, row: 0, column: 0, answer: 'ELIF', clue: '`elif`' }],
        down: [],
      }),
    );

    const element = document.createElement(CROSSWORD_TAG);
    element.setAttribute('src', '/api/crosswords/ABCDEF');
    document.body.append(element);
    await waitFor(
      () =>
        element.shadowRoot?.querySelector('.clue-banner-text code.inline') instanceof HTMLElement,
    );

    const bannerCode = element.shadowRoot?.querySelector('.clue-banner-text code.inline');
    const listCode = element.shadowRoot?.querySelector('.clue-item code.inline');
    expect(bannerCode?.textContent).toBe('elif');
    expect(bannerCode?.closest('.choice-text')).toBeNull();
    expect(bannerCode?.closest('.is-code-only')).toBeNull();
    expect(listCode?.textContent).toBe('elif');
  });

  it('keeps newlines in a multi-line clue via pre-wrap on the banner', async () => {
    stubFetch(async () =>
      jsonResponse({
        id: 'play-lines',
        title: 'Python',
        rows: 1,
        columns: 3,
        across: [
          {
            number: 1,
            row: 0,
            column: 0,
            answer: 'FOR',
            clue: 'цикл\nпо списку',
          },
        ],
        down: [],
      }),
    );

    const element = document.createElement(CROSSWORD_TAG);
    element.setAttribute('src', '/api/crosswords/ABCDEF');
    document.body.append(element);
    await waitFor(
      () =>
        element.shadowRoot?.querySelector('.clue-banner-text')?.textContent?.includes('цикл') ===
        true,
    );

    const styles = element.shadowRoot?.querySelector('style')?.textContent ?? '';
    expect(styles).toMatch(/\.clue-banner-text\s*\{[^}]*white-space:\s*pre-wrap/);
    expect(element.shadowRoot?.querySelector('.clue-banner-text')?.textContent).toContain(
      'цикл\nпо списку',
    );
  });
});
