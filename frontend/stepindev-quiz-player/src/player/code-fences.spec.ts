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
});
