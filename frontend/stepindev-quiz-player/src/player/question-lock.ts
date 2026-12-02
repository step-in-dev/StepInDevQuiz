export function isQuestionLocked(node: Element): boolean {
  return node.closest('.question.is-locked, .question.is-read-only') != null;
}
