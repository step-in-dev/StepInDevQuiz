export function submittedAttemptsSample(count: number): string {
  return isDativeSingular(count)
    ? `По ${count} завершённой попытке`
    : `По ${count} завершённым попыткам`;
}

export function isDativeSingular(count: number): boolean {
  return count % 10 === 1 && count % 100 !== 11;
}
