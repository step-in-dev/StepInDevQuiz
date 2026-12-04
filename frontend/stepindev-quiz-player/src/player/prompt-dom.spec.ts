import { afterEach, describe, expect, it } from 'vitest';
import {
  clearPlayerDom,
  firstSampleChoice,
  firstSampleQuestion,
  mountEmbedded,
  sample,
  secondSampleQuestion,
  seedOrder,
  waitFor,
} from '../test/player-harness';
import { definePlayerElement } from './player-element';

definePlayerElement();

describe('stepindev-player prompt DOM', () => {
  afterEach(clearPlayerDom);

  it('renders a fenced program in a pre tag', async () => {
    const fenced = {
      ...sample,
      questions: [
        {
          ...firstSampleQuestion,
          prompt: 'Read this:\n```\nprint(2 < 3)\n```\nWhat is printed?',
        },
        secondSampleQuestion,
      ],
    };
    seedOrder(fenced);
    const player = mountEmbedded(fenced);

    await waitFor(() => player.shadowRoot?.querySelector('.prompt pre') instanceof HTMLPreElement);

    const prompt = player.shadowRoot?.querySelector('.prompt');
    expect(prompt).toBeInstanceOf(HTMLDivElement);
    const code = prompt?.querySelector('code');
    expect(code?.textContent).toBe('print(2 < 3)');
    expect(code?.childNodes).toHaveLength(1);
    expect(code?.childNodes[0]).toBeInstanceOf(Text);
    expect(prompt?.querySelector('b, em, span, print')).toBeNull();
    expect(
      [...(prompt?.querySelectorAll('p') ?? [])].map((paragraph) => paragraph.textContent),
    ).toEqual(['Read this:', 'What is printed?']);
  });

  it('keeps fenced code horizontally scrollable inside the card', async () => {
    const fenced = {
      ...sample,
      questions: [
        {
          ...firstSampleQuestion,
          prompt: 'Read this:\n```\nprint(2 < 3)\n```\nWhat is printed?',
        },
        secondSampleQuestion,
      ],
    };
    seedOrder(fenced);
    const player = mountEmbedded(fenced);

    await waitFor(() => player.shadowRoot?.querySelector('.prompt pre') instanceof HTMLPreElement);

    const styles = player.shadowRoot?.querySelector('style')?.textContent ?? '';
    expect(styles).toMatch(/fieldset\s*\{[^}]*min-width:\s*0/);
    expect(styles).toMatch(/fieldset\s*\{[^}]*max-width:\s*100%/);
    expect(styles).toMatch(/\.prompt pre[\s\S]*?max-width:\s*100%/);
    expect(styles).toMatch(/\.prompt pre[\s\S]*?min-width:\s*0/);
    expect(styles).toMatch(/\.prompt pre[\s\S]*?overflow-x:\s*auto/);
    expect(styles).toMatch(/\.prompt pre code[\s\S]*?font-family:\s*ui-monospace/);
    expect(styles).toMatch(/\.prompt pre code[\s\S]*?font-size:\s*1em/);
    expect(styles).toMatch(/--code-ln:\s*#4f6663/);
  });

  it('wraps choice text so inline code stays in one aligned block', async () => {
    const withInlineChoice = {
      ...sample,
      questions: [
        {
          ...firstSampleQuestion,
          choices: [
            { ...firstSampleQuestion.choices[0]!, text: 'plain option' },
            {
              ...firstSampleChoice,
              text: 'Внутри `draw` будет создаваться новая локальная переменная, и круг не сдвинется',
            },
          ],
        },
        secondSampleQuestion,
      ],
    };
    seedOrder(withInlineChoice);
    const player = mountEmbedded(withInlineChoice);

    await waitFor(
      () => player.shadowRoot?.querySelector('.choice-text code.inline') instanceof HTMLElement,
    );

    const label = player.shadowRoot
      ?.querySelector(`input[value="${firstSampleChoice.id}"]`)
      ?.closest('label');
    expect(label?.children).toHaveLength(2);
    const wrapper = label?.children[1];
    expect(wrapper).toBeInstanceOf(HTMLSpanElement);
    expect(wrapper?.className).toBe('choice-text');
    expect(wrapper?.querySelector('code.inline')?.textContent).toBe('draw');
    expect(wrapper?.textContent).toBe(
      'Внутри draw будет создаваться новая локальная переменная, и круг не сдвинется',
    );
  });

  it('highlights python and pascal in prompts and choices', async () => {
    const highlighted = {
      ...sample,
      questions: [
        {
          ...firstSampleQuestion,
          prompt:
            "Read this:\n```python\nfor i in range(2):\n    pass  # done\n```\nAnd this:\n```pascal\nbegin\n  WriteLn('hi');\nend.\n```\nWhat happens?",
          choices: [
            {
              ...firstSampleQuestion.choices[0]!,
              text: '```python\nif True:\n    pass\n```',
            },
            {
              ...firstSampleChoice,
              text: "```pascal\nbegin\n  WriteLn('hi');\nend.\n```",
            },
          ],
        },
        secondSampleQuestion,
      ],
    };
    seedOrder(highlighted);
    const player = mountEmbedded(highlighted);

    await waitFor(() => player.shadowRoot?.querySelector('.prompt pre') instanceof HTMLPreElement);

    const prompt = player.shadowRoot?.querySelector('.prompt');
    const promptBlocks = [...(prompt?.querySelectorAll('pre') ?? [])];
    expect(
      [...(promptBlocks[0]?.querySelectorAll('.tok-keyword') ?? [])].map(
        (node) => node.textContent,
      ),
    ).toEqual(['for', 'in', 'pass']);
    expect(promptBlocks[0]?.querySelector('.tok-comment')?.textContent).toBe('# done');
    expect(
      [...(promptBlocks[1]?.querySelectorAll('.tok-keyword') ?? [])].map(
        (node) => node.textContent,
      ),
    ).toEqual(['begin', 'end']);
    expect(promptBlocks[1]?.querySelector('.tok-string')?.textContent).toBe("'hi'");
    expect(numberedBlockText(promptBlocks[0]!)).toBe('for i in range(2):\n    pass  # done');
    expect(numberedBlockText(promptBlocks[1]!)).toBe("begin\n  WriteLn('hi');\nend.");
    expect(prompt?.querySelector('.prompt-ask')?.textContent).toBe('What happens?');

    const pythonChoice = player.shadowRoot
      ?.querySelector(`input[value="${firstSampleQuestion.choices[0]!.id}"]`)
      ?.closest('label');
    expect(
      [...(pythonChoice?.querySelectorAll('.tok-keyword') ?? [])].map((node) => node.textContent),
    ).toEqual(['if', 'True', 'pass']);
    expect(pythonChoice?.querySelector('code')?.textContent).toBe('if True:\n    pass');
    expect(pythonChoice?.querySelector('pre')?.classList.contains('has-line-numbers')).toBe(false);

    const pascalChoice = player.shadowRoot
      ?.querySelector(`input[value="${firstSampleChoice.id}"]`)
      ?.closest('label');
    expect(
      [...(pascalChoice?.querySelectorAll('.tok-keyword') ?? [])].map((node) => node.textContent),
    ).toEqual(['begin', 'end']);
    expect(pascalChoice?.querySelector('.tok-string')?.textContent).toBe("'hi'");
    expect(pascalChoice?.querySelector('code')?.textContent).toBe("begin\n  WriteLn('hi');\nend.");
    expect(pascalChoice?.querySelector('pre')?.classList.contains('has-line-numbers')).toBe(false);
  });

  it('shows line numbers on multiline prompt blocks and not on single-line ones', async () => {
    const numbered = {
      ...sample,
      questions: [
        {
          ...firstSampleQuestion,
          prompt:
            'Tagged:\n```python\npass\npass\n```\nUntagged:\n```\na = 1\n\nb = 2\n```\nSingle:\n```python\npass\n```\nUnknown:\n```js\nfunction foo() {\n  return 1;\n}\n```\nWhat is printed?',
        },
        secondSampleQuestion,
      ],
    };
    seedOrder(numbered);
    const player = mountEmbedded(numbered);

    await waitFor(() => player.shadowRoot?.querySelectorAll('.prompt pre').length === 4);

    const blocks = [...(player.shadowRoot?.querySelectorAll('.prompt pre') ?? [])];
    const tagged = blocks[0]!;
    const untagged = blocks[1]!;
    const single = blocks[2]!;
    const unknown = blocks[3]!;

    expect(tagged.classList.contains('has-line-numbers')).toBe(true);
    expect(
      [...tagged.querySelectorAll('.code-ln')].map((node) => ({
        text: node.textContent,
        hidden: node.getAttribute('aria-hidden'),
      })),
    ).toEqual([
      { text: '1', hidden: 'true' },
      { text: '2', hidden: 'true' },
    ]);
    expect(tagged.querySelectorAll('.tok-keyword')).toHaveLength(2);

    expect(untagged.classList.contains('has-line-numbers')).toBe(true);
    expect([...untagged.querySelectorAll('.code-ln')].map((node) => node.textContent)).toEqual([
      '1',
      '2',
      '3',
    ]);
    expect(untagged.querySelector('.tok-keyword, .tok-string, .tok-comment')).toBeNull();
    expect(untagged.querySelectorAll('.code-line-text')[1]?.textContent).toBe('');
    expect(untagged.querySelector('.code-line-text')?.childNodes[0]).toBeInstanceOf(Text);
    expect(numberedBlockText(untagged)).toBe('a = 1\n\nb = 2');
    expect(numberedBlockText(unknown)).toBe('function foo() {\n  return 1;\n}');

    expect(single.classList.contains('has-line-numbers')).toBe(false);
    expect(single.querySelector('.code-ln')).toBeNull();
    expect(single.querySelector('.tok-keyword')?.textContent).toBe('pass');
    expect(unknown.classList.contains('has-line-numbers')).toBe(true);
    expect(unknown.querySelector('.tok-keyword, .tok-string, .tok-comment')).toBeNull();
    expect(player.shadowRoot?.querySelector('.prompt-ask')?.textContent).toBe('What is printed?');
    expect(player.shadowRoot?.querySelector('.prompt-ask')?.previousElementSibling).toBeInstanceOf(
      HTMLPreElement,
    );
  });

  it('keeps an untagged single-line fence as one text node', async () => {
    const fenced = {
      ...sample,
      questions: [
        {
          ...firstSampleQuestion,
          prompt: 'Read this:\n```\nprint(2 < 3)\n```\nWhat is printed?',
        },
        secondSampleQuestion,
      ],
    };
    seedOrder(fenced);
    const player = mountEmbedded(fenced);

    await waitFor(() => player.shadowRoot?.querySelector('.prompt pre') instanceof HTMLPreElement);

    const code = player.shadowRoot?.querySelector('.prompt pre code');
    expect(code?.textContent).toBe('print(2 < 3)');
    expect(code?.childNodes).toHaveLength(1);
    expect(code?.childNodes[0]).toBeInstanceOf(Text);
    expect(code?.querySelector('.tok-keyword, .tok-string, .tok-comment, .code-ln')).toBeNull();
  });

  it('renders inline code in the prompt paragraph', async () => {
    const inline = {
      ...sample,
      questions: [
        { ...firstSampleQuestion, prompt: 'Run `print(2 < 3)` now.' },
        secondSampleQuestion,
      ],
    };
    seedOrder(inline);
    const player = mountEmbedded(inline);

    await waitFor(
      () => player.shadowRoot?.querySelector('.prompt code.inline') instanceof HTMLElement,
    );

    const prompt = player.shadowRoot?.querySelector('.prompt');
    expect(prompt).toBeInstanceOf(HTMLParagraphElement);
    const code = prompt?.querySelector('code.inline');
    expect(code?.textContent).toBe('print(2 < 3)');
    expect(code?.childNodes).toHaveLength(1);
    expect(code?.childNodes[0]).toBeInstanceOf(Text);
    expect(prompt?.childNodes[0]).toBeInstanceOf(Text);
    expect(prompt?.childNodes[0]?.textContent).toBe('Run ');
    expect(prompt?.childNodes[2]?.textContent).toBe(' now.');
  });

  it('renders a markdown pipe table in the prompt', async () => {
    const withTable = {
      ...sample,
      questions: [
        {
          ...firstSampleQuestion,
          prompt:
            'Look at this:\n| A | B | C |\n|:--- | :---: | ---:|\n| 0 | 1 | `=A1+B1` |\nWhat is C?',
        },
        secondSampleQuestion,
      ],
    };
    seedOrder(withTable);
    const player = mountEmbedded(withTable);

    await waitFor(
      () => player.shadowRoot?.querySelector('.prompt-table') instanceof HTMLTableElement,
    );

    const prompt = player.shadowRoot?.querySelector('.prompt');
    expect(prompt).toBeInstanceOf(HTMLDivElement);
    const wrap = prompt?.querySelector('.prompt-table-wrap');
    expect(wrap).toBeInstanceOf(HTMLDivElement);
    const table = wrap?.querySelector('table.prompt-table');
    expect(table).toBeInstanceOf(HTMLTableElement);
    expect(
      [...(table?.querySelectorAll('thead th') ?? [])].map((cell) => cell.textContent),
    ).toEqual(['A', 'B', 'C']);
    expect(
      [...(table?.querySelectorAll('thead th') ?? [])].map((cell) => cell.getAttribute('scope')),
    ).toEqual(['col', 'col', 'col']);
    expect(
      [...(table?.querySelectorAll('thead th') ?? [])].map((cell) =>
        cell.getAttribute('data-align'),
      ),
    ).toEqual([null, 'center', 'right']);
    const bodyCells = [...(table?.querySelectorAll('tbody td') ?? [])];
    expect(bodyCells.map((cell) => cell.textContent)).toEqual(['0', '1', '=A1+B1']);
    expect(bodyCells[2]?.querySelector('code.inline')?.textContent).toBe('=A1+B1');
    expect(bodyCells.map((cell) => cell.getAttribute('data-align'))).toEqual([
      null,
      'center',
      'right',
    ]);
    expect(prompt?.querySelector('.prompt-ask')?.textContent).toBe('What is C?');
    expect(prompt?.querySelector('.prompt-ask')?.previousElementSibling).toBe(wrap);

    const styles = player.shadowRoot?.querySelector('style')?.textContent ?? '';
    expect(styles).toMatch(/\.prompt-table-wrap[\s\S]*?overflow-x:\s*auto/);
    expect(styles).toMatch(/\.prompt-table-wrap[\s\S]*?max-width:\s*100%/);
    expect(table?.querySelector('tbody th')).toBeNull();
  });

  it('renders the first body cell as a row header when the top-left header is empty', async () => {
    const withGrid = {
      ...sample,
      questions: [
        {
          ...firstSampleQuestion,
          prompt:
            'Look:\n| | A | B |\n| :---: | ---: | ---: |\n| 1 | 2 | 5 |\n| 2 | 3 | 6 |\nWhat is B2?',
        },
        secondSampleQuestion,
      ],
    };
    seedOrder(withGrid);
    const player = mountEmbedded(withGrid);

    await waitFor(
      () => player.shadowRoot?.querySelector('.prompt-table') instanceof HTMLTableElement,
    );

    const table = player.shadowRoot?.querySelector('table.prompt-table');
    const headerRow = [...(table?.querySelector('thead tr')?.children ?? [])];
    expect(headerRow.map((cell) => cell.tagName)).toEqual(['TD', 'TH', 'TH']);
    expect(headerRow.map((cell) => cell.textContent)).toEqual(['', 'A', 'B']);
    expect(headerRow.map((cell) => cell.getAttribute('scope'))).toEqual([null, 'col', 'col']);
    const bodyRows = [...(table?.querySelectorAll('tbody tr') ?? [])];
    expect(bodyRows).toHaveLength(2);
    const firstRow = [...(bodyRows[0]?.children ?? [])];
    expect(firstRow[0]?.tagName).toBe('TH');
    expect(firstRow[0]?.getAttribute('scope')).toBe('row');
    expect(firstRow[0]?.textContent).toBe('1');
    expect(firstRow[0]?.getAttribute('data-align')).toBe('center');
    expect(firstRow[1]?.tagName).toBe('TD');
    expect(firstRow[1]?.textContent).toBe('2');
    expect(firstRow[1]?.getAttribute('data-align')).toBe('right');
    expect(firstRow[2]?.tagName).toBe('TD');
    expect(firstRow[2]?.textContent).toBe('5');
    const secondRow = [...(bodyRows[1]?.children ?? [])];
    expect(secondRow[0]?.tagName).toBe('TH');
    expect(secondRow[0]?.getAttribute('scope')).toBe('row');
    expect(secondRow[0]?.textContent).toBe('2');
    expect(secondRow[1]?.tagName).toBe('TD');
    expect(secondRow[1]?.textContent).toBe('3');
    expect(secondRow[2]?.tagName).toBe('TD');
    expect(secondRow[2]?.textContent).toBe('6');

    const styles = player.shadowRoot?.querySelector('style')?.textContent ?? '';
    expect(styles).toMatch(
      /\.prompt-table thead th,\s*\.prompt-table thead td,\s*\.prompt-table tbody th/,
    );
  });

  it('does not treat inline code in the corner as an empty row-header grid', async () => {
    const withCodeCorner = {
      ...sample,
      questions: [
        {
          ...firstSampleQuestion,
          prompt: '| `x` | A | B |\n| --- | --- | --- |\n| 1 | 2 | 5 |\nWhat is A?',
        },
        secondSampleQuestion,
      ],
    };
    seedOrder(withCodeCorner);
    const player = mountEmbedded(withCodeCorner);

    await waitFor(
      () => player.shadowRoot?.querySelector('.prompt-table') instanceof HTMLTableElement,
    );

    const table = player.shadowRoot?.querySelector('table.prompt-table');
    expect(
      [...(table?.querySelectorAll('thead th') ?? [])].map((cell) => cell.textContent),
    ).toEqual(['x', 'A', 'B']);
    expect(table?.querySelector('thead td')).toBeNull();
    expect(table?.querySelector('tbody th')).toBeNull();
  });

  it('keeps a following sentence with a pipe after a blank line', async () => {
    const withAsk = {
      ...sample,
      questions: [
        {
          ...firstSampleQuestion,
          prompt: '| A | B |\n| --- | --- |\n| 0 | 0 |\n\nКакое значение у `A | B` при A=1?',
        },
        secondSampleQuestion,
      ],
    };
    seedOrder(withAsk);
    const player = mountEmbedded(withAsk);

    await waitFor(
      () => player.shadowRoot?.querySelector('.prompt-table') instanceof HTMLTableElement,
    );

    const prompt = player.shadowRoot?.querySelector('.prompt');
    const table = prompt?.querySelector('table.prompt-table');
    expect(
      [...(table?.querySelectorAll('tbody td') ?? [])].map((cell) => cell.textContent),
    ).toEqual(['0', '0']);
    expect(prompt?.querySelector('.prompt-ask')?.textContent?.trim()).toBe(
      'Какое значение у A | B при A=1?',
    );
  });

  it('treats the next pipe sentence as a table row when there is no blank line', async () => {
    const gluedAsk = {
      ...sample,
      questions: [
        {
          ...firstSampleQuestion,
          prompt: '| A | B |\n| --- | --- |\n| 0 | 0 |\nКакое значение у A | B при A=1?',
        },
        secondSampleQuestion,
      ],
    };
    seedOrder(gluedAsk);
    const player = mountEmbedded(gluedAsk);

    await waitFor(
      () => player.shadowRoot?.querySelector('.prompt-table') instanceof HTMLTableElement,
    );

    const prompt = player.shadowRoot?.querySelector('.prompt');
    const table = prompt?.querySelector('table.prompt-table');
    expect(
      [...(table?.querySelectorAll('tbody td') ?? [])].map((cell) => cell.textContent),
    ).toEqual(['0', '0', 'Какое значение у A', 'B при A=1?']);
    expect(prompt?.querySelector('.prompt-ask')).toBeNull();
  });

  it('leaves pipe tables in choice text as plain text', async () => {
    const tableChoice = '| A | B |\n| --- | --- |\n| 1 | 0 |';
    const withTableChoice = {
      ...sample,
      questions: [
        {
          ...firstSampleQuestion,
          choices: [
            { ...firstSampleQuestion.choices[0]!, text: 'plain option' },
            { ...firstSampleChoice, text: tableChoice },
          ],
        },
        secondSampleQuestion,
      ],
    };
    seedOrder(withTableChoice);
    const player = mountEmbedded(withTableChoice);

    await waitFor(() => player.shadowRoot?.querySelector('.choice-text') instanceof HTMLElement);

    const label = player.shadowRoot
      ?.querySelector(`input[value="${firstSampleChoice.id}"]`)
      ?.closest('label');
    const wrapper = label?.querySelector('.choice-text');
    expect(wrapper?.querySelector('table')).toBeNull();
    expect(wrapper?.textContent).toBe(tableChoice);
  });
});

function numberedBlockText(pre: Element): string {
  return [...pre.querySelectorAll('.code-line-text')]
    .map((line) => line.textContent ?? '')
    .join('\n');
}
