export type PromptSegment =
  | { kind: 'text'; text: string }
  | { kind: 'code'; text: string; language?: string }
  | { kind: 'inline'; text: string };

const FENCE_LINE = /^[ \t]*```(?:[ \t]*([A-Za-z0-9_+-]+))?[ \t]*$/;

export function splitCodeFences(source: string): PromptSegment[] {
  return splitFences(source).flatMap((segment) =>
    segment.kind === 'text' ? splitInline(segment.text) : [segment],
  );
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

function splitInline(source: string): PromptSegment[] {
  const segments: PromptSegment[] = [];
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
