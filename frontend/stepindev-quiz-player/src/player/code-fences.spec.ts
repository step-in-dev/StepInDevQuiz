// @vitest-environment node
import { describe, expect, it } from 'vitest';
import { splitCodeFences } from './code-fences';

describe('splitCodeFences', () => {
  it('keeps a string with no fence as one text segment', () => {
    expect(splitCodeFences('Read this:\n2 + 2')).toEqual([
      { kind: 'text', text: 'Read this:\n2 + 2' },
    ]);
  });

  it('splits prose around a fenced program', () => {
    expect(splitCodeFences('Read this:\n```\na = 2\nprint(a + 2)\n```\nWhat is printed?')).toEqual([
      { kind: 'text', text: 'Read this:' },
      { kind: 'code', text: 'a = 2\nprint(a + 2)' },
      { kind: 'text', text: 'What is printed?' },
    ]);
  });

  it('splits prose around a fenced program with CRLF newlines', () => {
    expect(
      splitCodeFences('Read this:\r\n```\r\na = 2\r\nprint(a + 2)\r\n```\r\nWhat is printed?'),
    ).toEqual([
      { kind: 'text', text: 'Read this:' },
      { kind: 'code', text: 'a = 2\nprint(a + 2)' },
      { kind: 'text', text: 'What is printed?' },
    ]);
  });

  it('captures a language tag on the opening fence', () => {
    expect(splitCodeFences('```python\nx = 1\n```')).toEqual([
      { kind: 'code', text: 'x = 1', language: 'python' },
    ]);
  });

  it('normalizes a language tag to lowercase', () => {
    expect(splitCodeFences('``` Pascal\nx := 1;\n```')).toEqual([
      { kind: 'code', text: 'x := 1;', language: 'pascal' },
    ]);
  });

  it('captures a language tag with spaces before it on the opening fence', () => {
    expect(splitCodeFences('``` python\nx = 1\n```')).toEqual([
      { kind: 'code', text: 'x = 1', language: 'python' },
    ]);
  });

  it('omits language when the opening fence has no tag', () => {
    expect(splitCodeFences('```\nx = 1\n```')).toEqual([{ kind: 'code', text: 'x = 1' }]);
  });

  it('leaves an unclosed fence as plain text after earlier complete fences', () => {
    expect(splitCodeFences('before\n```\nok\n```\noops\n```\nstill going')).toEqual([
      { kind: 'text', text: 'before' },
      { kind: 'code', text: 'ok' },
      { kind: 'text', text: 'oops\n```\nstill going' },
    ]);
  });

  it('splits an inline span in a sentence', () => {
    expect(splitCodeFences('Run `print(a + 2)` now.')).toEqual([
      { kind: 'text', text: 'Run ' },
      { kind: 'inline', text: 'print(a + 2)' },
      { kind: 'text', text: ' now.' },
    ]);
  });

  it('leaves an unmatched backtick as plain text', () => {
    expect(splitCodeFences('Run `print now.')).toEqual([{ kind: 'text', text: 'Run `print now.' }]);
  });

  it('does not let an inline span cross a newline', () => {
    expect(splitCodeFences('Run `print\nme` now.')).toEqual([
      { kind: 'text', text: 'Run `print\nme` now.' },
    ]);
  });

  it('leaves backticks inside a fence as code text', () => {
    expect(splitCodeFences('before\n```\nprint(`x`)\n```\nafter')).toEqual([
      { kind: 'text', text: 'before' },
      { kind: 'code', text: 'print(`x`)' },
      { kind: 'text', text: 'after' },
    ]);
  });

  it('leaves pipe rows as text when tables are disabled', () => {
    expect(splitCodeFences('| A | B |\n| --- | --- |\n| 1 | 0 |')).toEqual([
      { kind: 'text', text: '| A | B |\n| --- | --- |\n| 1 | 0 |' },
    ]);
  });

  it('parses a wrapped pipe table when tables are enabled', () => {
    expect(splitCodeFences('| A | B |\n| --- | --- |\n| 1 | 0 |', { tables: true })).toEqual([
      {
        kind: 'table',
        alignments: ['left', 'left'],
        headers: [[{ kind: 'text', text: 'A' }], [{ kind: 'text', text: 'B' }]],
        rows: [[[{ kind: 'text', text: '1' }], [{ kind: 'text', text: '0' }]]],
      },
    ]);
  });

  it('parses a wrapped 2D grid with an empty top-left header', () => {
    expect(
      splitCodeFences('| | A | B |\n| :---: | ---: | ---: |\n| 1 | 2 | 5 |', { tables: true }),
    ).toEqual([
      {
        kind: 'table',
        alignments: ['center', 'right', 'right'],
        headers: [
          [{ kind: 'text', text: '' }],
          [{ kind: 'text', text: 'A' }],
          [{ kind: 'text', text: 'B' }],
        ],
        rows: [
          [
            [{ kind: 'text', text: '1' }],
            [{ kind: 'text', text: '2' }],
            [{ kind: 'text', text: '5' }],
          ],
        ],
      },
    ]);
  });

  it('parses a single-data-column grid with an empty top-left header', () => {
    expect(splitCodeFences('| | A |\n| :---: | ---: |\n| 1 | 2 |', { tables: true })).toEqual([
      {
        kind: 'table',
        alignments: ['center', 'right'],
        headers: [[{ kind: 'text', text: '' }], [{ kind: 'text', text: 'A' }]],
        rows: [[[{ kind: 'text', text: '1' }], [{ kind: 'text', text: '2' }]]],
      },
    ]);
  });

  it('parses a pasted sheet whose empty corner is a space between pipes', () => {
    expect(
      splitCodeFences('|  | A | B |\n| --- | --- | --- |\n| 1 | 10 | 20 |', { tables: true }),
    ).toEqual([
      {
        kind: 'table',
        alignments: ['left', 'left', 'left'],
        headers: [
          [{ kind: 'text', text: '' }],
          [{ kind: 'text', text: 'A' }],
          [{ kind: 'text', text: 'B' }],
        ],
        rows: [
          [
            [{ kind: 'text', text: '1' }],
            [{ kind: 'text', text: '10' }],
            [{ kind: 'text', text: '20' }],
          ],
        ],
      },
    ]);
  });

  it('parses a table without wrapping pipes and column alignments', () => {
    expect(
      splitCodeFences('A | B | C\n:--- | :---: | ---:\nleft | mid | right', { tables: true }),
    ).toEqual([
      {
        kind: 'table',
        alignments: ['left', 'center', 'right'],
        headers: [
          [{ kind: 'text', text: 'A' }],
          [{ kind: 'text', text: 'B' }],
          [{ kind: 'text', text: 'C' }],
        ],
        rows: [
          [
            [{ kind: 'text', text: 'left' }],
            [{ kind: 'text', text: 'mid' }],
            [{ kind: 'text', text: 'right' }],
          ],
        ],
      },
    ]);
  });

  it('parses inline code and unescapes pipes in table cells', () => {
    expect(
      splitCodeFences('| Col | Formula |\n| --- | --- |\n| A1 | `=A1+B1` |\n| a\\|b | x |', {
        tables: true,
      }),
    ).toEqual([
      {
        kind: 'table',
        alignments: ['left', 'left'],
        headers: [[{ kind: 'text', text: 'Col' }], [{ kind: 'text', text: 'Formula' }]],
        rows: [
          [[{ kind: 'text', text: 'A1' }], [{ kind: 'inline', text: '=A1+B1' }]],
          [[{ kind: 'text', text: 'a|b' }], [{ kind: 'text', text: 'x' }]],
        ],
      },
    ]);
  });

  it('does not split a cell on a pipe inside inline backticks', () => {
    expect(
      splitCodeFences('| Op | Sample |\n| --- | --- |\n| or | `a | b` |', { tables: true }),
    ).toEqual([
      {
        kind: 'table',
        alignments: ['left', 'left'],
        headers: [[{ kind: 'text', text: 'Op' }], [{ kind: 'text', text: 'Sample' }]],
        rows: [[[{ kind: 'text', text: 'or' }], [{ kind: 'inline', text: 'a | b' }]]],
      },
    ]);
  });

  it('pads missing cells and drops extra cells to the header width', () => {
    expect(
      splitCodeFences('| A | B | C |\n| --- | --- | --- |\n| 1 | 2 |\n| 3 | 4 | 5 | 6 |', {
        tables: true,
      }),
    ).toEqual([
      {
        kind: 'table',
        alignments: ['left', 'left', 'left'],
        headers: [
          [{ kind: 'text', text: 'A' }],
          [{ kind: 'text', text: 'B' }],
          [{ kind: 'text', text: 'C' }],
        ],
        rows: [
          [
            [{ kind: 'text', text: '1' }],
            [{ kind: 'text', text: '2' }],
            [{ kind: 'text', text: '' }],
          ],
          [
            [{ kind: 'text', text: '3' }],
            [{ kind: 'text', text: '4' }],
            [{ kind: 'text', text: '5' }],
          ],
        ],
      },
    ]);
  });

  it('leaves a header without a valid body as ordinary text', () => {
    expect(splitCodeFences('| A | B |\n| --- | --- |', { tables: true })).toEqual([
      { kind: 'text', text: '| A | B |\n| --- | --- |' },
    ]);
  });

  it('leaves a one-column pipe row as ordinary text', () => {
    expect(splitCodeFences('| A |\n| --- |\n| 1 |', { tables: true })).toEqual([
      { kind: 'text', text: '| A |\n| --- |\n| 1 |' },
    ]);
  });

  it('leaves a mismatched header and separator as ordinary text', () => {
    expect(
      splitCodeFences('| A | B | C |\n| --- | --- |\n| 1 | 2 | 3 |', { tables: true }),
    ).toEqual([{ kind: 'text', text: '| A | B | C |\n| --- | --- |\n| 1 | 2 | 3 |' }]);
  });

  it('keeps pipes inside a fenced program as code text', () => {
    expect(
      splitCodeFences('before\n```\n| A | B |\n| --- | --- |\n| 1 | 0 |\n```\nafter', {
        tables: true,
      }),
    ).toEqual([
      { kind: 'text', text: 'before' },
      { kind: 'code', text: '| A | B |\n| --- | --- |\n| 1 | 0 |' },
      { kind: 'text', text: 'after' },
    ]);
  });

  it('parses a table around a fenced program with CRLF newlines', () => {
    expect(
      splitCodeFences('Look:\r\n| A | B |\r\n| --- | --- |\r\n| 1 | 0 |\r\nWhat is A?', {
        tables: true,
      }),
    ).toEqual([
      { kind: 'text', text: 'Look:' },
      {
        kind: 'table',
        alignments: ['left', 'left'],
        headers: [[{ kind: 'text', text: 'A' }], [{ kind: 'text', text: 'B' }]],
        rows: [[[{ kind: 'text', text: '1' }], [{ kind: 'text', text: '0' }]]],
      },
      { kind: 'text', text: 'What is A?' },
    ]);
  });

  it('stops the table body at a blank line', () => {
    expect(
      splitCodeFences('| A | B |\n| --- | --- |\n| 1 | 0 |\n\nNot a table', { tables: true }),
    ).toEqual([
      {
        kind: 'table',
        alignments: ['left', 'left'],
        headers: [[{ kind: 'text', text: 'A' }], [{ kind: 'text', text: 'B' }]],
        rows: [[[{ kind: 'text', text: '1' }], [{ kind: 'text', text: '0' }]]],
      },
      { kind: 'text', text: '\nNot a table' },
    ]);
  });

  it('keeps leftover fence markers inside table cells', () => {
    expect(
      splitCodeFences('| ticks | x |\n| --- | --- |\n| ``` | keep |', { tables: true }),
    ).toEqual([
      {
        kind: 'table',
        alignments: ['left', 'left'],
        headers: [[{ kind: 'text', text: 'ticks' }], [{ kind: 'text', text: 'x' }]],
        rows: [[[{ kind: 'text', text: '```' }], [{ kind: 'text', text: 'keep' }]]],
      },
    ]);
  });

  it('eats the next sentence with an unmarked pipe when there is no blank line', () => {
    expect(
      splitCodeFences('| A | B |\n| --- | --- |\n| 0 | 0 |\nКакое значение у A | B при A=1?', {
        tables: true,
      }),
    ).toEqual([
      {
        kind: 'table',
        alignments: ['left', 'left'],
        headers: [[{ kind: 'text', text: 'A' }], [{ kind: 'text', text: 'B' }]],
        rows: [
          [[{ kind: 'text', text: '0' }], [{ kind: 'text', text: '0' }]],
          [[{ kind: 'text', text: 'Какое значение у A' }], [{ kind: 'text', text: 'B при A=1?' }]],
        ],
      },
    ]);
  });

  it('keeps the next sentence after a blank line even when it contains a pipe', () => {
    expect(
      splitCodeFences('| A | B |\n| --- | --- |\n| 0 | 0 |\n\nКакое значение у A | B при A=1?', {
        tables: true,
      }),
    ).toEqual([
      {
        kind: 'table',
        alignments: ['left', 'left'],
        headers: [[{ kind: 'text', text: 'A' }], [{ kind: 'text', text: 'B' }]],
        rows: [[[{ kind: 'text', text: '0' }], [{ kind: 'text', text: '0' }]]],
      },
      { kind: 'text', text: '\nКакое значение у A | B при A=1?' },
    ]);
  });
});
