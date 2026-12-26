import type { SubmitOutcome } from './typing-control';
import { computeMetrics, type TypingState } from './typing-engine';
import type { TypingCatalogNav } from './typing-render';
import type { TypingControlSession } from './typing-session-element';

export function showTypingSummary(
  summary: HTMLElement,
  state: TypingState,
  nav: TypingCatalogNav,
  restart: () => void,
): void {
  const metrics = computeMetrics(state, state.finishedAtMs ?? Date.now());
  summary.hidden = false;
  summary.replaceChildren();
  const title = summary.ownerDocument.createElement('h2');
  title.textContent = 'Текст завершён';
  const stats = summary.ownerDocument.createElement('p');
  stats.textContent = `Скорость: ${metrics.cpm} зн/мин · Точность: ${metrics.accuracy}% · Ошибки: ${state.errorCount} · Время: ${formatElapsed(metrics.elapsedMs)}`;
  summary.append(title, stats);
  appendWeakChars(summary.ownerDocument, summary, metrics.weakChars);
  const actions = summary.ownerDocument.createElement('div');
  actions.className = 'summary-actions';
  actions.append(actionButton(summary.ownerDocument, 'Повторить', restart, true));
  if (nav.onBack) {
    actions.append(actionButton(summary.ownerDocument, 'К списку текстов', nav.onBack));
  }
  summary.append(actions);
}

export function showControlSendingSummary(
  summary: HTMLElement,
  session: TypingControlSession,
): void {
  summary.hidden = false;
  summary.replaceChildren();
  const doc = summary.ownerDocument;
  const title = doc.createElement('h2');
  title.textContent = 'Отправка результата…';
  summary.append(title);
  appendStudentName(doc, summary, session.fullName);
}

export function showControlSubmitOutcome(
  summary: HTMLElement,
  session: TypingControlSession,
  outcome: SubmitOutcome,
  onRetry: () => void,
): void {
  summary.hidden = false;
  summary.replaceChildren();
  const doc = summary.ownerDocument;

  if (outcome.kind === 'already-submitted') {
    const title = doc.createElement('h2');
    title.textContent = 'Результат уже отправлен';
    summary.append(title);
    appendStudentName(doc, summary, session.fullName);
    const note = doc.createElement('p');
    note.className = 'weak-chars';
    note.textContent = 'Чтобы пройти ещё раз, откройте текст в новой вкладке.';
    summary.append(note);
    return;
  }

  if (outcome.kind === 'error') {
    const title = doc.createElement('h2');
    title.textContent = 'Ошибка отправки';
    const message = doc.createElement('p');
    message.className = 'typing-error-inline';
    message.textContent = outcome.message;
    const actions = doc.createElement('div');
    actions.className = 'summary-actions';
    const retryButton = actionButton(doc, 'Отправить ещё раз', onRetry, true);
    actions.append(retryButton);
    summary.append(title, message, actions);
    retryButton.focus();
    return;
  }

  const { result } = outcome;
  const title = doc.createElement('h2');
  title.textContent = 'Результат отправлен';
  summary.append(title);
  appendStudentName(doc, summary, session.fullName);

  const cards = doc.createElement('div');
  cards.className = 'summary-metrics';
  cards.append(
    metricCard(doc, 'Скорость', `${result.cpm} зн/мин`),
    metricCard(doc, 'Точность', `${result.accuracy}%`),
  );
  const secondary = doc.createElement('p');
  secondary.className = 'summary-secondary';
  secondary.textContent = `Ошибки: ${result.errorCount} · Время: ${formatElapsed(result.elapsedMs)}`;
  summary.append(cards, secondary);
  appendWeakChars(doc, summary, result.weakChars);
}

function appendStudentName(doc: Document, summary: HTMLElement, fullName: string | null): void {
  if (!fullName) {
    return;
  }
  const student = doc.createElement('p');
  student.className = 'summary-student';
  student.textContent = fullName;
  summary.append(student);
}

function appendWeakChars(doc: Document, summary: HTMLElement, weakChars: string[]): void {
  if (weakChars.length === 0) {
    return;
  }
  const weak = doc.createElement('p');
  weak.className = 'weak-chars';
  weak.textContent = `Чаще ошибались: ${weakChars.join(' ')}`;
  summary.append(weak);
}

function metricCard(doc: Document, label: string, value: string): HTMLElement {
  const card = doc.createElement('div');
  card.className = 'summary-metric-card';
  const labelEl = doc.createElement('span');
  labelEl.className = 'summary-metric-label';
  labelEl.textContent = label;
  const valueEl = doc.createElement('strong');
  valueEl.className = 'summary-metric-value';
  valueEl.textContent = value;
  card.append(labelEl, valueEl);
  return card;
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
