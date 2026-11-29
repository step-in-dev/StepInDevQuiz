export type TableAlignment = 'left' | 'center' | 'right';

export type PromptInlineSegment = { kind: 'text'; text: string } | { kind: 'inline'; text: string };

export type PromptSegment =
  | PromptInlineSegment
  | { kind: 'code'; text: string; language?: string }
  | {
      kind: 'table';
      alignments: TableAlignment[];
      headers: PromptInlineSegment[][];
      rows: PromptInlineSegment[][][];
    };

const FENCE_LINE = /^[ \t]*```(?:[ \t]*([A-Za-z0-9_+-]+))?[ \t]*$/;
const TABLE_SEPARATOR_CELL = /^:?-{3,}:?$/;

export function splitCodeFences(source: string, options?: { tables?: boolean }): PromptSegment[] {
  const withTables = splitFences(source).flatMap((segment) => {
    if (segment.kind !== 'text') {
      return [segment];
    }

    return options?.tables === true ? splitTables(segment.text) : [segment];
  });

  const segments: PromptSegment[] = [];
  for (const segment of withTables) {
    if (segment.kind === 'text') {
      segments.push(...splitInline(segment.text));
      continue;
    }

    segments.push(segment);
  }

  return segments;
}

function splitFences(source: string): PromptSegment[] {
  const lines = source.replaceAll('\r\n', '\n').replaceAll('\r', '\n').split('\n');
  const segments: PromptSegment[] = [];
  let from = 0;
  let index = 0;

  while (index < lines.length) {
    const open = FENCE_LINE.exec(lines[index]!);
    if (open === null) {
      index += 1;
      continue;
    }

    const close = findClosingFence(lines, index + 1);
    if (close === -1) {
      break;
    }

    pushText(segments, lines, from, index);
    const language = open[1] === undefined ? undefined : open[1].toLowerCase();
    const text = lines.slice(index + 1, close).join('\n');
    segments.push(
      language === undefined ? { kind: 'code', text } : { kind: 'code', text, language },
    );
    from = close + 1;
    index = close + 1;
  }

  pushText(segments, lines, from, lines.length);
  return segments.length > 0 ? segments : [{ kind: 'text', text: source }];
}

function splitTables(source: string): PromptSegment[] {
  const lines = source.split('\n');
  const segments: PromptSegment[] = [];
  let from = 0;
  let index = 0;

  while (index < lines.length) {
    const parsed = tryParseTable(lines, index);
    if (parsed === null) {
      index += 1;
      continue;
    }

    pushText(segments, lines, from, index);
    segments.push(parsed.table);
    from = parsed.end;
    index = parsed.end;
  }

  pushText(segments, lines, from, lines.length);
  return segments.length > 0 ? segments : [{ kind: 'text', text: source }];
}

function tryParseTable(
  lines: string[],
  start: number,
): { table: Extract<PromptSegment, { kind: 'table' }>; end: number } | null {
  const headerCells = splitTableCells(lines[start]!);
  if (headerCells === null || headerCells.length < 2) {
    return null;
  }

  if (start + 1 >= lines.length) {
    return null;
  }

  const separatorCells = splitTableCells(lines[start + 1]!);
  if (separatorCells === null || separatorCells.length !== headerCells.length) {
    return null;
  }

  const alignments: TableAlignment[] = [];
  for (const cell of separatorCells) {
    const alignment = parseAlignment(cell);
    if (alignment === null) {
      return null;
    }

    alignments.push(alignment);
  }

  const body: string[][] = [];
  let index = start + 2;
  while (index < lines.length) {
    const line = lines[index]!;
    if (line.trim().length === 0 || isFenceLine(line) || !hasUnescapedPipeOutsideBackticks(line)) {
      break;
    }

    const cells = splitTableCells(line);
    if (cells === null) {
      break;
    }

    body.push(normalizeCellCount(cells, headerCells.length));
    index += 1;
  }

  if (body.length === 0) {
    return null;
  }

  return {
    table: {
      kind: 'table',
      alignments,
      headers: headerCells.map(parseTableCell),
      rows: body.map((row) => row.map(parseTableCell)),
    },
    end: index,
  };
}

function parseAlignment(cell: string): TableAlignment | null {
  if (!TABLE_SEPARATOR_CELL.test(cell)) {
    return null;
  }

  const left = cell.startsWith(':');
  const right = cell.endsWith(':');
  if (left && right) {
    return 'center';
  }

  if (right) {
    return 'right';
  }

  return 'left';
}

function splitTableCells(line: string): string[] | null {
  if (!hasUnescapedPipeOutsideBackticks(line)) {
    return null;
  }

  const raw: string[] = [];
  let current = '';
  let index = 0;

  while (index < line.length) {
    const character = line[index]!;
    if (character === '`') {
      const close = nextBacktickOnLine(line, index + 1);
      if (close === -1) {
        current += character;
        index += 1;
        continue;
      }

      current += line.slice(index, close + 1);
      index = close + 1;
      continue;
    }

    if (character === '\\' && line[index + 1] === '|') {
      current += '\\|';
      index += 2;
      continue;
    }

    if (character === '|') {
      raw.push(current);
      current = '';
      index += 1;
      continue;
    }

    current += character;
    index += 1;
  }

  raw.push(current);

  if (raw.length > 0 && raw[0]!.trim().length === 0) {
    raw.shift();
  }

  if (raw.length > 0 && raw[raw.length - 1]!.trim().length === 0) {
    raw.pop();
  }

  return raw.map((cell) => cell.trim());
}

function hasUnescapedPipeOutsideBackticks(line: string): boolean {
  let index = 0;
  while (index < line.length) {
    const character = line[index]!;
    if (character === '`') {
      const close = nextBacktickOnLine(line, index + 1);
      if (close === -1) {
        index += 1;
        continue;
      }

      index = close + 1;
      continue;
    }

    if (character === '\\' && line[index + 1] === '|') {
      index += 2;
      continue;
    }

    if (character === '|') {
      return true;
    }

    index += 1;
  }

  return false;
}

function normalizeCellCount(cells: string[], count: number): string[] {
  if (cells.length === count) {
    return cells;
  }

  if (cells.length > count) {
    return cells.slice(0, count);
  }

  return [...cells, ...Array<string>(count - cells.length).fill('')];
}

function parseTableCell(text: string): PromptInlineSegment[] {
  return splitInline(text).map((segment) => {
    if (segment.kind === 'inline') {
      return segment;
    }

    return { kind: 'text', text: segment.text.replaceAll('\\|', '|') };
  });
}

function splitInline(source: string): PromptInlineSegment[] {
  const segments: PromptInlineSegment[] = [];
  let index = 0;
  let textStart = 0;

  while (index < source.length) {
    if (source[index] !== '`') {
      index += 1;
      continue;
    }

    const close = nextBacktickOnLine(source, index + 1);
    if (close === -1 || close === index + 1) {
      index += 1;
      continue;
    }

    if (index > textStart) {
      segments.push({ kind: 'text', text: source.slice(textStart, index) });
    }

    segments.push({ kind: 'inline', text: source.slice(index + 1, close) });
    index = close + 1;
    textStart = index;
  }

  if (textStart < source.length) {
    segments.push({ kind: 'text', text: source.slice(textStart) });
  }

  return segments.length > 0 ? segments : [{ kind: 'text', text: source }];
}

function nextBacktickOnLine(source: string, start: number): number {
  for (let index = start; index < source.length; index += 1) {
    const character = source[index]!;
    if (character === '\n') {
      return -1;
    }

    if (character === '`') {
      return index;
    }
  }

  return -1;
}

function isFenceLine(line: string): boolean {
  return FENCE_LINE.test(line);
}

function findClosingFence(lines: string[], start: number): number {
  for (let index = start; index < lines.length; index += 1) {
    if (isFenceLine(lines[index]!)) {
      return index;
    }
  }

  return -1;
}

function pushText(segments: PromptSegment[], lines: string[], start: number, end: number): void {
  if (start >= end) {
    return;
  }

  const text = lines.slice(start, end).join('\n');
  if (text.length === 0) {
    return;
  }

  segments.push({ kind: 'text', text });
}
