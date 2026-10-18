import { type PromptSegment, splitCodeFences } from '../code-fences';

export function createPrompt(ownerDocument: globalThis.Document, prompt: string): HTMLElement {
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
  appendSegments(ownerDocument, element, segments, 'p');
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
): void {
  let index = 0;
  while (index < segments.length) {
    const segment = segments[index]!;
    if (segment.kind === 'code') {
      const pre = ownerDocument.createElement('pre');
      const code = ownerDocument.createElement('code');
      code.textContent = segment.text;
      pre.append(code);
      parent.append(pre);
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
