import { computeMetrics, type TypingState } from './typing-engine';
import type { TypingCatalogNav } from './typing-render';

export function showTypingSummary(
  summary: HTMLElement,
  state: TypingState,
  nav: TypingCatalogNav,
  restart: () => void,
): void {
  const metrics = computeMetrics(state, Date.now());
  summary.hidden = false;
  summary.replaceChildren();
  const title = summary.ownerDocument.createElement('h2');
  title.textContent = 'Текст завершён';
  const stats = summary.ownerDocument.createElement('p');
  stats.textContent = `Скорость: ${metrics.cpm} зн/мин · Точность: ${metrics.accuracy}% · Ошибки: ${state.errorCount} · Время: ${formatElapsed(metrics.elapsedMs)}`;
  summary.append(title, stats);
  if (metrics.weakChars.length > 0) {
    const weak = summary.ownerDocument.createElement('p');
    weak.className = 'weak-chars';
    weak.textContent = `Чаще ошибались: ${metrics.weakChars.join(' ')}`;
    summary.append(weak);
  }
  const actions = summary.ownerDocument.createElement('div');
  actions.className = 'summary-actions';
  actions.append(actionButton(summary.ownerDocument, 'Повторить', restart, true));
  if (nav.onNext) {
    actions.append(actionButton(summary.ownerDocument, 'Следующий текст', nav.onNext));
  }
  if (nav.onBack) {
    actions.append(actionButton(summary.ownerDocument, 'К списку текстов', nav.onBack));
  }
  summary.append(actions);
}

function actionButton(
  ownerDocument: Document,
  label: string,
  onClick: () => void,
  primary = false,
): HTMLButtonElement {
  const button = ownerDocument.createElement('button');
  button.type = 'button';
  button.textContent = label;
  if (primary) {
    button.className = 'is-primary';
  }
  button.addEventListener('click', onClick);
  return button;
}

function formatElapsed(elapsedMs: number): string {
  const total = Math.max(0, Math.round(elapsedMs / 1000));
  const minutes = Math.floor(total / 60);
  const seconds = total % 60;
  return `${minutes}:${seconds.toString().padStart(2, '0')}`;
}
