import { afterEach, describe, expect, it } from 'vitest';
import { parseTestDocument } from '../document';
import { clearPlayerDom, mountEmbedded, seedOrder, waitFor } from '../test/player-harness';
import { definePlayerElement } from './player-element';
import { paintReviewOverlay } from './review-overlay';
import { splitStepIndent } from './step-indent';

definePlayerElement();

const indentCases: Array<[string, { indent: number; body: string }]> = [
  ['    `print(i)`', { indent: 4, body: '`print(i)`' }],
  ['`    print(i)`', { indent: 4, body: '`print(i)`' }],
  ['  `  x`', { indent: 4, body: '`x`' }],
  ['\t`print(i)`', { indent: 4, body: '`print(i)`' }],
  ['`\tprint(i)`', { indent: 4, body: '`print(i)`' }],
  ['  s := s + 1;', { indent: 2, body: 's := s + 1;' }],
  ['    `print(i)`   ', { indent: 4, body: '`print(i)`' }],
  [`${' '.repeat(20)}\`print(i)\``, { indent: 16, body: '`print(i)`' }],
  ['```python\nprint(i)\n```', { indent: 0, body: '```python\nprint(i)\n```' }],
  ['`    x` — переменная', { indent: 0, body: '`    x` — переменная' }],
  ['  `    x` — переменная', { indent: 2, body: '`    x` — переменная' }],
  ['Select the sky', { indent: 0, body: 'Select the sky' }],
  ['   ', { indent: 0, body: '' }],
  ['`   `', { indent: 0, body: '' }],
  ['', { indent: 0, body: '' }],
];

describe('splitStepIndent', () => {
  for (const [raw, expected] of indentCases) {
    it(`splits ${JSON.stringify(raw)}`, () => {
      expect(splitStepIndent(raw)).toEqual(expected);
    });
  }
});

describe('order step indentation in the player', () => {
  afterEach(clearPlayerDom);

  it('indents nested code step cards and leaves top-level steps flush', async () => {
    const quizDocument = parseTestDocument({
      id: 'parsons-quiz',
      title: 'Loops',
      questions: [
        {
          id: 'q-order',
          prompt: 'Put the Python lines in order.',
          type: 'order',
          choices: [
            { id: 'a', text: '`i = 1`' },
            { id: 'b', text: '`while i <= n:`' },
            { id: 'c', text: '    `print(i)`' },
            { id: 'd', text: '`    i = i + 1`' },
          ],
        },
      ],
    });
    seedOrder(quizDocument);
    const player = mountEmbedded(quizDocument);

    await waitFor(
      () => (player.shadowRoot?.querySelectorAll('.step .choice-text') ?? []).length === 4,
    );

    const steps = [...(player.shadowRoot?.querySelectorAll('.step') ?? [])];
    const texts = steps.map((step) => step.querySelector<HTMLElement>('.choice-text') ?? null);

    expect(texts[0]?.dataset.indent).toBeUndefined();
    expect(texts[1]?.dataset.indent).toBeUndefined();
    expect(texts[2]?.dataset.indent).toBe('4');
    expect(texts[2]?.style.getPropertyValue('--step-indent')).toBe('4');
    expect(texts[2]?.querySelector('code.inline')?.textContent).toBe('print(i)');
    expect(texts[3]?.dataset.indent).toBe('4');
    expect(texts[3]?.querySelector('code.inline')?.textContent).toBe('i = i + 1');
    expect(steps[2]?.getAttribute('aria-label')).toBe('3, print(i)');
    expect(steps.every((step) => step.classList.contains('is-code-step'))).toBe(true);
    expect(player.shadowRoot?.querySelector('.steps')?.classList.contains('is-code-steps')).toBe(
      true,
    );

    const styles = player.shadowRoot?.querySelector('style')?.textContent ?? '';
    expect(styles).toMatch(/\.step \.choice-text\[data-indent\][\s\S]*?padding-left/);
  });

  it('applies the same indentation in the review overlay for correct and wrong', () => {
    const question = {
      id: 'q-order',
      prompt: 'Put the Pascal lines in order.',
      type: 'order' as const,
      choices: [
        { id: 'a', text: '`s := 0;`' },
        { id: 'b', text: '  `s := s + i;`' },
        { id: 'c', text: '`WriteLn(s);`' },
      ],
      terms: [],
    };
    const sequence = ['`s := 0;`', '  `s := s + i;`', '`WriteLn(s);`'];

    for (const overlay of [
      { kind: 'correct' as const, variant: 'order' as const, sequence },
      { kind: 'wrong' as const, variant: 'order' as const, sequence, caption: 'Неверно' },
    ]) {
      const fieldset = document.createElement('fieldset');
      paintReviewOverlay(document, fieldset, question, overlay);
      const texts = [...fieldset.querySelectorAll<HTMLElement>('.step .choice-text')];

      expect(texts).toHaveLength(3);
      expect(texts[0]?.dataset.indent).toBeUndefined();
      expect(texts[1]?.dataset.indent).toBe('2');
      expect(texts[1]?.style.getPropertyValue('--step-indent')).toBe('2');
      expect(texts[1]?.querySelector('code.inline')?.textContent).toBe('s := s + i;');
      expect(texts[2]?.dataset.indent).toBeUndefined();
      expect(
        [...fieldset.querySelectorAll('.step')].every((step) =>
          step.classList.contains('is-code-step'),
        ),
      ).toBe(true);
      expect(fieldset.querySelector('.steps')?.classList.contains('is-code-steps')).toBe(true);
    }
  });
});
