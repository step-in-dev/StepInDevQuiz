export type CodeLanguage = 'python' | 'pascal';

export type CodeTokenKind = 'keyword' | 'string' | 'comment' | 'text';

export type CodeToken = {
  kind: CodeTokenKind;
  text: string;
};

const PYTHON_KEYWORDS = new Set([
  'False',
  'None',
  'True',
  'and',
  'as',
  'assert',
  'async',
  'await',
  'break',
  'class',
  'continue',
  'def',
  'del',
  'elif',
  'else',
  'except',
  'finally',
  'for',
  'from',
  'global',
  'if',
  'import',
  'in',
  'is',
  'lambda',
  'nonlocal',
  'not',
  'or',
  'pass',
  'raise',
  'return',
  'try',
  'while',
  'with',
  'yield',
]);

const PASCAL_KEYWORDS = new Set([
  'and',
  'array',
  'as',
  'auto',
  'begin',
  'boolean',
  'break',
  'case',
  'char',
  'class',
  'const',
  'continue',
  'div',
  'do',
  'downto',
  'else',
  'end',
  'exit',
  'false',
  'file',
  'for',
  'foreach',
  'function',
  'goto',
  'if',
  'in',
  'integer',
  'is',
  'loop',
  'mod',
  'nil',
  'not',
  'of',
  'or',
  'procedure',
  'program',
  'real',
  'record',
  'repeat',
  'set',
  'shl',
  'shr',
  'string',
  'then',
  'to',
  'true',
  'type',
  'unit',
  'until',
  'uses',
  'var',
  'while',
  'with',
  'xor',
]);

const PYTHON_TWO_CHAR_PREFIXES = new Set(['fr', 'rf', 'br', 'rb']);
const PYTHON_ONE_CHAR_PREFIXES = new Set(['f', 'r', 'b', 'u']);

export function resolveCodeLanguage(tag?: string): CodeLanguage | null {
  if (tag === undefined) {
    return null;
  }

  const normalized = tag.toLowerCase();
  if (normalized === 'python' || normalized === 'py') {
    return 'python';
  }

  if (normalized === 'pascal' || normalized === 'pas' || normalized === 'pascalabc') {
    return 'pascal';
  }

  return null;
}

export function tokenizeCode(source: string, language: CodeLanguage): CodeToken[] {
  const tokens: CodeToken[] = [];
  let index = 0;
  let textStart = -1;

  const flushText = (end: number): void => {
    if (textStart >= 0 && end > textStart) {
      tokens.push({ kind: 'text', text: source.slice(textStart, end) });
    }

    textStart = -1;
  };

  const startText = (at: number): void => {
    if (textStart < 0) {
      textStart = at;
    }
  };

  const emit = (kind: Exclude<CodeTokenKind, 'text'>, start: number, end: number): void => {
    if (end <= start) {
      return;
    }

    flushText(start);
    tokens.push({ kind, text: source.slice(start, end) });
  };

  while (index < source.length) {
    const special =
      language === 'python' ? scanPythonSpecial(source, index) : scanPascalSpecial(source, index);
    if (special !== null) {
      emit(special.kind, index, special.end);
      index = special.end;
      continue;
    }

    const identEnd = scanIdentifier(source, index);
    if (identEnd !== null) {
      const word = source.slice(index, identEnd);
      if (isKeyword(word, language)) {
        emit('keyword', index, identEnd);
      } else {
        startText(index);
      }

      index = identEnd;
      continue;
    }

    const numberEnd = scanNumber(source, index);
    if (numberEnd !== null) {
      startText(index);
      index = numberEnd;
      continue;
    }

    startText(index);
    index += 1;
  }

  flushText(source.length);
  return tokens;
}

export function tokenizeCodeByLine(source: string, language: CodeLanguage): CodeToken[][] {
  const tokens = tokenizeCode(source, language);
  const lines: CodeToken[][] = [[]];
  for (const token of tokens) {
    const parts = token.text.split('\n');
    for (let partIndex = 0; partIndex < parts.length; partIndex += 1) {
      if (partIndex > 0) {
        lines.push([]);
      }

      const part = parts[partIndex]!;
      if (part.length > 0) {
        lines[lines.length - 1]!.push({ kind: token.kind, text: part });
      }
    }
  }

  return lines;
}

function isKeyword(word: string, language: CodeLanguage): boolean {
  return language === 'python'
    ? PYTHON_KEYWORDS.has(word)
    : PASCAL_KEYWORDS.has(word.toLowerCase());
}

function scanPythonSpecial(
  source: string,
  index: number,
): { kind: 'string' | 'comment'; end: number } | null {
  if (source[index] === '#') {
    return { kind: 'comment', end: scanToLineEnd(source, index + 1) };
  }

  const stringEnd = scanPythonString(source, index);
  return stringEnd === null ? null : { kind: 'string', end: stringEnd };
}

function scanPascalSpecial(
  source: string,
  index: number,
): { kind: 'string' | 'comment'; end: number } | null {
  if (source.startsWith('//', index)) {
    return { kind: 'comment', end: scanToLineEnd(source, index + 2) };
  }

  if (source[index] === '{') {
    const close = source.indexOf('}', index + 1);
    return { kind: 'comment', end: close === -1 ? source.length : close + 1 };
  }

  if (source.startsWith('(*', index)) {
    const close = source.indexOf('*)', index + 2);
    return { kind: 'comment', end: close === -1 ? source.length : close + 2 };
  }

  if (source[index] === "'") {
    return { kind: 'string', end: scanPascalString(source, index) };
  }

  return null;
}

function scanPythonString(source: string, index: number): number | null {
  let prefixLength = 0;
  if (!(index > 0 && isIdentPart(source.charCodeAt(index - 1)))) {
    const two = source.slice(index, index + 2).toLowerCase();
    const one = source[index]?.toLowerCase();
    if (PYTHON_TWO_CHAR_PREFIXES.has(two) && isQuote(source[index + 2])) {
      prefixLength = 2;
    } else if (
      one !== undefined &&
      PYTHON_ONE_CHAR_PREFIXES.has(one) &&
      isQuote(source[index + 1])
    ) {
      prefixLength = 1;
    }
  }

  const quoteIndex = index + prefixLength;
  const quote = source[quoteIndex];
  if (!isQuote(quote)) {
    return null;
  }

  const triple = source.startsWith(quote + quote + quote, quoteIndex);
  const delimiterLength = triple ? 3 : 1;
  let cursor = quoteIndex + delimiterLength;
  while (cursor < source.length) {
    const character = source[cursor]!;
    if (character === '\\') {
      cursor += 2;
      continue;
    }

    if (!triple && character === '\n') {
      return cursor;
    }

    if (triple ? source.startsWith(quote + quote + quote, cursor) : character === quote) {
      return cursor + delimiterLength;
    }

    cursor += 1;
  }

  return source.length;
}

function scanPascalString(source: string, index: number): number {
  let cursor = index + 1;
  while (cursor < source.length) {
    const character = source[cursor]!;
    if (character === '\n') {
      return cursor;
    }

    if (character === "'") {
      if (source[cursor + 1] === "'") {
        cursor += 2;
        continue;
      }

      return cursor + 1;
    }

    cursor += 1;
  }

  return source.length;
}

function scanToLineEnd(source: string, start: number): number {
  const newline = source.indexOf('\n', start);
  return newline === -1 ? source.length : newline;
}

function scanIdentifier(source: string, index: number): number | null {
  if (!isIdentStart(source.charCodeAt(index))) {
    return null;
  }

  let cursor = index + 1;
  while (cursor < source.length && isIdentPart(source.charCodeAt(cursor))) {
    cursor += 1;
  }

  return cursor;
}

function scanNumber(source: string, index: number): number | null {
  if (!isDigit(source.charCodeAt(index))) {
    return null;
  }

  let cursor = index + 1;
  while (cursor < source.length && isIdentPart(source.charCodeAt(cursor))) {
    cursor += 1;
  }

  return cursor;
}

function isQuote(character: string | undefined): character is '"' | "'" {
  return character === '"' || character === "'";
}

function isIdentStart(code: number): boolean {
  return (code >= 65 && code <= 90) || (code >= 97 && code <= 122) || code === 95;
}

function isDigit(code: number): boolean {
  return code >= 48 && code <= 57;
}

function isIdentPart(code: number): boolean {
  return isIdentStart(code) || isDigit(code);
}
