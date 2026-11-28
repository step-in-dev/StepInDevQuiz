import { type PromptSegment, splitCodeFences } from './code-fences';
import {
  type CodeToken,
  resolveCodeLanguage,
  tokenizeCode,
  tokenizeCodeByLine,
} from './code-highlight';

export function createPrompt(
  ownerDocument: globalThis.Document,
  prompt: string,
  options?: { lineNumbers?: boolean },
): HTMLElement {
  const segments = splitCodeFences(prompt);
  if (!hasBlockCode(segments) && !hasInlineCode(segments)) {
    const element = ownerDocument.createElement('p');
    element.className = 'prompt';
    element.textContent = prompt;
    return element;
  }

  if (!hasBlockCode(segments)) {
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

  if (!(last.previousElementSibling instanceof HTMLPreElement)) {
    return;
  }

  last.className = 'prompt-ask';
}

export function appendChoiceText(
  ownerDocument: globalThis.Document,
  parent: HTMLElement,
  text: string,
): void {
  const wrapper = ownerDocument.createElement('span');
  wrapper.className = 'choice-text';
  const segments = splitCodeFences(text);
  if (!hasBlockCode(segments) && !hasInlineCode(segments)) {
    wrapper.textContent = text;
  } else if (!hasBlockCode(segments)) {
    appendInlineInto(ownerDocument, wrapper, segments);
  } else {
    appendSegments(ownerDocument, wrapper, segments, 'span');
  }

  parent.append(wrapper);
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

    const run: PromptSegment[] = [];
    while (index < segments.length && segments[index]!.kind !== 'code') {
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

function appendInlineInto(
  ownerDocument: globalThis.Document,
  parent: ParentNode,
  segments: PromptSegment[],
): void {
  for (const segment of segments) {
    if (segment.kind === 'inline') {
      const code = ownerDocument.createElement('code');
      code.className = 'inline';
      code.textContent = segment.text;
      parent.append(code);
      continue;
    }

    if (segment.kind === 'text' && segment.text.length > 0) {
      parent.append(ownerDocument.createTextNode(segment.text));
    }
  }
}

function hasBlockCode(segments: PromptSegment[]): boolean {
  return segments.some((segment) => segment.kind === 'code');
}

function hasInlineCode(segments: PromptSegment[]): boolean {
  return segments.some((segment) => segment.kind === 'inline');
}
