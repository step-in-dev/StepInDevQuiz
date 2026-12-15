export const TAB_WIDTH = 4;
export const MAX_STEP_INDENT_SPACES = 16;

interface StepIndent {
  indent: number;
  body: string;
}

/**
 * Splits a one-line order step into its leading indentation (in spaces) and the
 * remaining body. Mirrors `OrderStepIndentation.Split` in the .NET application:
 * canonical storage keeps spaces before the opening backtick, but spaces inside
 * a full-line inline-code span and leading tabs are folded out as well.
 */
export function splitStepIndent(raw: string): StepIndent {
  const value = raw.replace(/[ \t\r\n]+$/, '').replace(/^[\r\n]+/, '');
  if (value.includes('\n') || value.includes('\r')) {
    return { indent: 0, body: value };
  }

  const outer = countLeadingIndent(value, 0);
  const rest = value.slice(outer.index);
  if (!isFullLineCodeSpan(rest)) {
    return { indent: Math.min(outer.indent, MAX_STEP_INDENT_SPACES), body: rest };
  }

  const inner = rest.slice(1, -1);
  const innerIndent = countLeadingIndent(inner, 0);
  const trimmedInner = inner.slice(innerIndent.index);
  if (trimmedInner.length === 0) {
    return { indent: 0, body: '' };
  }

  const folded = innerIndent.indent > 0;
  return {
    indent: Math.min(outer.indent + (folded ? innerIndent.indent : 0), MAX_STEP_INDENT_SPACES),
    body: folded ? `\`${trimmedInner}\`` : rest,
  };
}

function countLeadingIndent(value: string, start: number): { indent: number; index: number } {
  let indent = 0;
  let index = start;
  while (index < value.length && (value[index] === ' ' || value[index] === '\t')) {
    indent += value[index] === '\t' ? TAB_WIDTH : 1;
    index += 1;
  }
  return { indent, index };
}

function isFullLineCodeSpan(rest: string): boolean {
  return (
    rest.length >= 3 &&
    rest.startsWith('`') &&
    rest.endsWith('`') &&
    rest.indexOf('`', 1) === rest.length - 1
  );
}
