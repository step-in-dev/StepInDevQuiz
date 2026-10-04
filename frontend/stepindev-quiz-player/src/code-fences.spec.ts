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

  it('ignores a language tag on the opening fence', () => {
    expect(splitCodeFences('```python\nx = 1\n```')).toEqual([{ kind: 'code', text: 'x = 1' }]);
  });

  it('leaves an unclosed fence as plain text after earlier complete fences', () => {
    expect(splitCodeFences('before\n```\nok\n```\noops\n```\nstill going')).toEqual([
      { kind: 'text', text: 'before' },
      { kind: 'code', text: 'ok' },
      { kind: 'text', text: 'oops\n```\nstill going' },
    ]);
  });
});
