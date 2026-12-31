// @vitest-environment node
import { describe, expect, it } from 'vitest';
import {
  type CodeLanguage,
  type CodeToken,
  resolveCodeLanguage,
  tokenizeCode,
  tokenizeCodeByLine,
} from './code-highlight';

describe('resolveCodeLanguage', () => {
  it('maps python tags', () => {
    expect(resolveCodeLanguage('python')).toBe('python');
    expect(resolveCodeLanguage('py')).toBe('python');
    expect(resolveCodeLanguage('Python')).toBe('python');
  });

  it('maps pascal tags', () => {
    expect(resolveCodeLanguage('pascal')).toBe('pascal');
    expect(resolveCodeLanguage('pas')).toBe('pascal');
    expect(resolveCodeLanguage('pascalabc')).toBe('pascal');
    expect(resolveCodeLanguage('Pascal')).toBe('pascal');
  });

  it('returns null for missing and unknown tags', () => {
    expect(resolveCodeLanguage()).toBeNull();
    expect(resolveCodeLanguage('')).toBeNull();
    expect(resolveCodeLanguage('js')).toBeNull();
    expect(resolveCodeLanguage('text')).toBeNull();
  });
});

describe('tokenizeCode python', () => {
  it('highlights keywords and leaves identifier substrings alone', () => {
    expect(marked('for x in format', 'python')).toEqual(['keyword:for', 'keyword:in']);
    expect(marked('className', 'python')).toEqual([]);
    expect(marked('True true None', 'python')).toEqual(['keyword:True', 'keyword:None']);
  });

  it('highlights a hash comment to the end of the line', () => {
    expect(marked('x = 1  # ok\ny = 2', 'python')).toEqual(['comment:# ok']);
  });

  it('highlights quoted strings and prefixes', () => {
    expect(marked(`'a' "b" f"c" r'raw' B"""bytes""" FR'hi'`, 'python')).toEqual([
      `string:'a'`,
      `string:"b"`,
      `string:f"c"`,
      `string:r'raw'`,
      `string:B"""bytes"""`,
      `string:FR'hi'`,
    ]);
  });

  it('does not treat from as a string prefix', () => {
    expect(marked('from os import path', 'python')).toEqual(['keyword:from', 'keyword:import']);
  });

  it('keeps escaped quotes inside a string', () => {
    expect(marked(`"a\\"b" 'c\\'d'`, 'python')).toEqual([`string:"a\\"b"`, `string:'c\\'d'`]);
  });

  it('lets a backslash continue a single-quoted string onto the next line', () => {
    expect(marked("'hello\\\nworld'", 'python')).toEqual([`string:'hello\\\nworld'`]);
  });

  it('stops an unclosed single-quoted string at a newline', () => {
    expect(marked("'hello\nworld", 'python')).toEqual([`string:'hello`]);
  });

  it('treats an unclosed triple-quoted string as a string through the end', () => {
    expect(marked("'''hello\nworld", 'python')).toEqual([`string:'''hello\nworld`]);
  });

  it('does not highlight keywords inside identifiers or numeric prefixes', () => {
    expect(marked('format endif 123end', 'python')).toEqual([]);
  });

  it('keeps indentation and operators as text tokens', () => {
    expect(tokens('for i in range(2):\n    pass  # done', 'python')).toEqual([
      ['keyword', 'for'],
      ['text', ' i '],
      ['keyword', 'in'],
      ['text', ' range(2):\n    '],
      ['keyword', 'pass'],
      ['text', '  '],
      ['comment', '# done'],
    ]);
  });
});

describe('tokenizeCode pascal', () => {
  it('highlights keywords without regard to case', () => {
    expect(marked('Begin END If', 'pascal')).toEqual([
      'keyword:Begin',
      'keyword:END',
      'keyword:If',
    ]);
  });

  it('highlights line, brace, and star comments', () => {
    expect(marked('x := 1; // ok', 'pascal')).toEqual(['comment:// ok']);
    expect(marked('{ a\nb } code', 'pascal')).toEqual(['comment:{ a\nb }']);
    expect(marked('(* a\nb *) code', 'pascal')).toEqual(['comment:(* a\nb *)']);
  });

  it('highlights strings and doubled single quotes', () => {
    expect(marked("'it''s'", 'pascal')).toEqual([`string:'it''s'`]);
  });

  it('stops an unclosed string at a newline', () => {
    expect(marked("'hello\nworld", 'pascal')).toEqual([`string:'hello`]);
  });

  it('treats an unclosed brace comment as a comment through the end', () => {
    expect(marked('{ hello\nworld', 'pascal')).toEqual(['comment:{ hello\nworld']);
  });

  it('does not highlight keywords inside identifiers or numeric prefixes', () => {
    expect(marked('endif format 123end', 'pascal')).toEqual([]);
  });

  it('keeps indentation and operators as text tokens', () => {
    expect(tokens("begin\n  WriteLn('hi');\nend.", 'pascal')).toEqual([
      ['keyword', 'begin'],
      ['text', '\n  WriteLn('],
      ['string', "'hi'"],
      ['text', ');\n'],
      ['keyword', 'end'],
      ['text', '.'],
    ]);
  });
});

describe('tokenizeCodeByLine', () => {
  it('keeps multiline python strings highlighted on every visual line', () => {
    expect(tokenizeCodeByLine("'''a\nb'''", 'python')).toEqual([
      [{ kind: 'string', text: "'''a" }],
      [{ kind: 'string', text: "b'''" }],
    ]);
  });

  it('keeps multiline pascal comments highlighted on every visual line', () => {
    expect(tokenizeCodeByLine('{ a\nb }', 'pascal')).toEqual([
      [{ kind: 'comment', text: '{ a' }],
      [{ kind: 'comment', text: 'b }' }],
    ]);
  });

  it('matches split line count, including a trailing newline', () => {
    const source = 'begin\n\nend.\n';
    expect(tokenizeCodeByLine(source, 'pascal')).toHaveLength(source.split('\n').length);
  });

  it('round-trips source text, including line splits', () => {
    const samples: Array<[string, CodeLanguage]> = [
      ['for i in range(2):\n    pass  # done', 'python'],
      ["begin\n  WriteLn('hi');\nend.", 'pascal'],
      ["'''a\nb'''", 'python'],
      ['{ a\nb }', 'pascal'],
      ['a = 1\n\nb = 2', 'python'],
      ['begin\n\nend.\n', 'pascal'],
      ["'hello\nworld", 'python'],
      ['123end format endif', 'pascal'],
    ];

    for (const [source, language] of samples) {
      expect(joined(tokenizeCode(source, language))).toBe(source);
      expect(joinedLines(tokenizeCodeByLine(source, language))).toBe(source);
    }
  });
});

function marked(source: string, language: CodeLanguage): string[] {
  return tokenizeCode(source, language)
    .filter((token) => token.kind !== 'text')
    .map((token) => `${token.kind}:${token.text}`);
}

function tokens(source: string, language: CodeLanguage): Array<[CodeToken['kind'], string]> {
  return tokenizeCode(source, language).map((token) => [token.kind, token.text]);
}

function joined(value: CodeToken[]): string {
  return value.map((token) => token.text).join('');
}

function joinedLines(lines: CodeToken[][]): string {
  return lines.map((line) => joined(line)).join('\n');
}
