import {
  type PromptInlineSegment,
  type PromptSegment,
  splitCodeFences,
  type TableAlignment,
} from './code-fences';
import {
  type CodeToken,
  resolveCodeLanguage,
  tokenizeCode,
  tokenizeCodeByLine,
} from './code-highlight';

export function createPrompt(
  ownerDocument: globalThis.Document,
  prompt: string,
  options?: { lineNumbers?: boolean; tables?: boolean },
): HTMLElement {
  const segments = splitCodeFences(prompt, { tables: options?.tables !== false });
  if (!hasBlockSegment(segments) && !hasInlineCode(segments)) {
    const element = ownerDocument.createElement('p');
    element.className = 'prompt';
    element.textContent = prompt;
    return element;
  }

  if (!hasBlockSegment(segments)) {
    const element = ownerDocument.createElement('p');
    element.className = 'prompt';
    appendInlineInto(ownerDocument, element, segments);
    return element;
  }

  const element = ownerDocument.createElement('div');
  element.className = 'prompt';
  appendSegments(ownerDocument, element, segments, 'p', options);
  markTrailingAsk(element);
  return element;
}

function markTrailingAsk(prompt: HTMLElement): void {
  const last = prompt.lastElementChild;
  if (!(last instanceof HTMLParagraphElement)) {
    return;
  }

  const previous = last.previousElementSibling;
  if (previous instanceof HTMLPreElement || isPromptTableWrap(previous)) {
    last.className = 'prompt-ask';
  }
}

function isPromptTableWrap(element: Element | null): boolean {
  return element instanceof HTMLElement && element.classList.contains('prompt-table-wrap');
}

export function appendChoiceText(
  ownerDocument: globalThis.Document,
  parent: HTMLElement,
  text: string,
): HTMLSpanElement {
  const wrapper = createFormattedSpan(ownerDocument, 'choice-text', text, true);
  parent.append(wrapper);
  return wrapper;
}

export function createFormattedSpan(
  ownerDocument: globalThis.Document,
  className: string,
  text: string,
  stripStandalonePill = false,
): HTMLSpanElement {
  const span = ownerDocument.createElement('span');
  if (className.length > 0) {
    span.className = className;
  }

  populateFormattedSpan(ownerDocument, span, text, stripStandalonePill);
  return span;
}

function populateFormattedSpan(
  ownerDocument: globalThis.Document,
  target: HTMLSpanElement,
  text: string,
  stripStandalonePill: boolean,
): void {
  const segments = splitCodeFences(text);
  const standalone = singleInlineCode(segments);
  if (standalone !== null) {
    if (stripStandalonePill) {
      target.classList.add('is-code-only');
    }

    appendInlineCode(ownerDocument, target, standalone.text);
    return;
  }

  if (hasBlockSegment(segments)) {
    appendSegments(ownerDocument, target, segments, 'span');
  } else if (hasInlineCode(segments)) {
    appendInlineInto(ownerDocument, target, segments);
  } else {
    target.textContent = text;
  }
}

function singleInlineCode(
  segments: PromptSegment[],
): Extract<PromptSegment, { kind: 'inline' }> | null {
  let found: Extract<PromptSegment, { kind: 'inline' }> | null = null;
  for (const segment of segments) {
    if (segment.kind === 'inline') {
      if (found !== null) {
        return null;
      }
      found = segment;
      continue;
    }

    if (segment.kind !== 'text' || segment.text.includes('\n') || segment.text.trim().length > 0) {
      return null;
    }
  }

  return found;
}

function appendInlineCode(
  ownerDocument: globalThis.Document,
  parent: ParentNode,
  text: string,
): void {
  const code = ownerDocument.createElement('code');
  code.className = 'inline';
  code.textContent = text;
  parent.append(code);
}

function appendSegments(
  ownerDocument: globalThis.Document,
  parent: ParentNode,
  segments: PromptSegment[],
  textTag: 'p' | 'span',
  options?: { lineNumbers?: boolean },
): void {
  let index = 0;
  while (index < segments.length) {
    const segment = segments[index]!;
    if (segment.kind === 'code') {
      appendCodeBlock(ownerDocument, parent, segment, options);
      index += 1;
      continue;
    }

    if (segment.kind === 'table') {
      appendTable(ownerDocument, parent, segment);
      index += 1;
      continue;
    }

    const run: PromptSegment[] = [];
    while (
      index < segments.length &&
      segments[index]!.kind !== 'code' &&
      segments[index]!.kind !== 'table'
    ) {
      run.push(segments[index]!);
      index += 1;
    }

    const text = ownerDocument.createElement(textTag);
    appendInlineInto(ownerDocument, text, run);
    parent.append(text);
  }
}

function appendCodeBlock(
  ownerDocument: globalThis.Document,
  parent: ParentNode,
  segment: Extract<PromptSegment, { kind: 'code' }>,
  options?: { lineNumbers?: boolean },
): void {
  const pre = ownerDocument.createElement('pre');
  const code = ownerDocument.createElement('code');
  const language = resolveCodeLanguage(segment.language);
  const lines = segment.text.split('\n');
  const showLineNumbers = options?.lineNumbers === true && lines.length >= 2;

  if (showLineNumbers) {
    pre.className = 'has-line-numbers';
    const lineTokens =
      language === null ? plainLineTokens(lines) : tokenizeCodeByLine(segment.text, language);
    appendNumberedLines(ownerDocument, code, lineTokens);
  } else if (language !== null) {
    appendTokens(ownerDocument, code, tokenizeCode(segment.text, language));
  } else {
    code.textContent = segment.text;
  }

  pre.append(code);
  parent.append(pre);
}

function plainLineTokens(lines: string[]): CodeToken[][] {
  return lines.map((line) => (line.length > 0 ? [{ kind: 'text', text: line }] : []));
}

function appendNumberedLines(
  ownerDocument: globalThis.Document,
  parent: ParentNode,
  lines: CodeToken[][],
): void {
  lines.forEach((tokens, index) => {
    const lineNumber = ownerDocument.createElement('span');
    lineNumber.className = 'code-ln';
    lineNumber.setAttribute('aria-hidden', 'true');
    lineNumber.textContent = String(index + 1);
    const lineText = ownerDocument.createElement('span');
    lineText.className = 'code-line-text';
    appendTokens(ownerDocument, lineText, tokens);
    parent.append(lineNumber, lineText);
  });
}

function appendTokens(
  ownerDocument: globalThis.Document,
  parent: ParentNode,
  tokens: CodeToken[],
): void {
  for (const token of tokens) {
    if (token.kind === 'text') {
      if (token.text.length > 0) {
        parent.append(ownerDocument.createTextNode(token.text));
      }

      continue;
    }

    const span = ownerDocument.createElement('span');
    span.className = tokenClassName(token.kind);
    span.textContent = token.text;
    parent.append(span);
  }
}

function tokenClassName(kind: Exclude<CodeToken['kind'], 'text'>): string {
  return `tok-${kind}`;
}

function appendTable(
  ownerDocument: globalThis.Document,
  parent: ParentNode,
  segment: Extract<PromptSegment, { kind: 'table' }>,
): void {
  const wrap = ownerDocument.createElement('div');
  wrap.className = 'prompt-table-wrap';
  const table = ownerDocument.createElement('table');
  table.className = 'prompt-table';
  const hasRowHeaders = segment.headers.length > 0 && !cellHasVisibleContent(segment.headers[0]);

  const thead = ownerDocument.createElement('thead');
  const headerRow = ownerDocument.createElement('tr');
  for (const [column, cell] of segment.headers.entries()) {
    const isCorner = hasRowHeaders && column === 0;
    headerRow.append(
      createTableCell(
        ownerDocument,
        isCorner ? 'td' : 'th',
        cell,
        segment.alignments[column]!,
        isCorner ? undefined : 'col',
      ),
    );
  }

  thead.append(headerRow);
  table.append(thead);

  const tbody = ownerDocument.createElement('tbody');
  for (const row of segment.rows) {
    const tr = ownerDocument.createElement('tr');
    for (const [column, cell] of row.entries()) {
      const isRowHeader = hasRowHeaders && column === 0;
      tr.append(
        createTableCell(
          ownerDocument,
          isRowHeader ? 'th' : 'td',
          cell,
          segment.alignments[column]!,
          isRowHeader ? 'row' : undefined,
        ),
      );
    }

    tbody.append(tr);
  }

  table.append(tbody);
  wrap.append(table);
  parent.append(wrap);
}

function cellHasVisibleContent(segments: PromptInlineSegment[] | undefined): boolean {
  return (segments ?? []).some((segment) => segment.text.trim().length > 0);
}

function createTableCell(
  ownerDocument: globalThis.Document,
  tag: 'th' | 'td',
  segments: PromptInlineSegment[],
  alignment: TableAlignment,
  scope?: 'row' | 'col',
): HTMLTableCellElement {
  const cell = ownerDocument.createElement(tag);
  if (scope !== undefined) {
    cell.scope = scope;
  }

  if (alignment === 'center' || alignment === 'right') {
    cell.dataset.align = alignment;
  }

  appendInlineInto(ownerDocument, cell, segments);
  return cell;
}

function appendInlineInto(
  ownerDocument: globalThis.Document,
  parent: ParentNode,
  segments: PromptSegment[],
): void {
  for (const segment of segments) {
    if (segment.kind === 'inline') {
      appendInlineCode(ownerDocument, parent, segment.text);
      continue;
    }

    if (segment.kind === 'text' && segment.text.length > 0) {
      parent.append(ownerDocument.createTextNode(segment.text));
    }
  }
}

function hasBlockSegment(segments: PromptSegment[]): boolean {
  return segments.some((segment) => segment.kind === 'code' || segment.kind === 'table');
}

function hasInlineCode(segments: PromptSegment[]): boolean {
  return segments.some((segment) => segment.kind === 'inline');
}
