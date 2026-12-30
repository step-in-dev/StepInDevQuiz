import { languageBadge, type StudentTypingTextDocument } from './typing-document';
import { computeMetrics, type TypingState } from './typing-engine';
import { createHandsIcon, createKeyboardIcon } from './typing-icons';
import type { TypingCatalogNav } from './typing-render';
import type { TypingControlSession } from './typing-session-element';

export interface TypingHudNodes {
  root: HTMLElement;
  speed: HTMLElement;
  accuracy: HTMLElement;
  errors: HTMLElement;
  progress: HTMLElement;
  keyboardBtn: HTMLButtonElement;
  handsBtn: HTMLButtonElement;
}

const SPEED_RESERVE = formatSpeed('000');
const ACCURACY_RESERVE = formatAccuracy('99.9');
const ERRORS_RESERVE = formatErrors('000');

export function buildTypingHud(
  ownerDocument: Document,
  documentModel: StudentTypingTextDocument,
  nav: TypingCatalogNav,
  control?: TypingControlSession,
): TypingHudNodes {
  const root = ownerDocument.createElement('section');
  root.className = 'hud';
  root.setAttribute('aria-label', 'Сведения о тексте и статистика');

  const header = buildHeader(ownerDocument, documentModel, nav, control);
  const stats = buildStats(ownerDocument);
  root.append(header.root, stats.root);
  return {
    root,
    speed: stats.speed,
    accuracy: stats.accuracy,
    errors: stats.errors,
    progress: stats.progress,
    keyboardBtn: header.keyboardBtn,
    handsBtn: header.handsBtn,
  };
}

export function setHudToggleState(button: HTMLButtonElement, on: boolean): void {
  button.classList.toggle('is-on', on);
  button.setAttribute('aria-pressed', String(on));
}

export function paintTypingHud(hud: TypingHudNodes, state: TypingState): void {
  const metrics = computeMetrics(state, Date.now());
  hud.speed.textContent = formatSpeed(metrics.cpm);
  hud.accuracy.textContent = formatAccuracy(metrics.accuracy);
  hud.errors.textContent = formatErrors(state.errorCount);
  hud.progress.style.width = `${metrics.progress}%`;
}

function buildHeader(
  ownerDocument: Document,
  documentModel: StudentTypingTextDocument,
  nav: TypingCatalogNav,
  control?: TypingControlSession,
): { root: HTMLElement; keyboardBtn: HTMLButtonElement; handsBtn: HTMLButtonElement } {
  const root = ownerDocument.createElement('header');
  root.className = 'typing-header';
  if (nav.onBack) {
    const back = ownerDocument.createElement('button');
    back.type = 'button';
    back.className = 'typing-back';
    back.textContent = '← К списку';
    back.setAttribute('aria-label', 'К списку текстов');
    back.title = 'К списку текстов';
    back.addEventListener('click', nav.onBack);
    const sep = ownerDocument.createElement('span');
    sep.className = 'typing-header-sep';
    sep.setAttribute('aria-hidden', 'true');
    root.append(back, sep);
  }

  const heading = ownerDocument.createElement('div');
  heading.className = 'typing-heading';
  const title = ownerDocument.createElement('h1');
  title.textContent = documentModel.title;
  const badge = ownerDocument.createElement('span');
  badge.className = 'lang-badge';
  badge.textContent = languageBadge(documentModel.language);
  heading.append(title, badge);
  if (control) {
    const modePill = ownerDocument.createElement('span');
    modePill.className = 'control-badge';
    const badgeText = control.fullName ? `Контроль · ${control.fullName}` : 'Контроль';
    modePill.textContent = badgeText;
    modePill.title = badgeText;
    heading.append(modePill);
  }

  const hintsAllowed = documentModel.allowHints !== false;
  const toggles = ownerDocument.createElement('div');
  toggles.className = 'hud-toggles';
  toggles.hidden = !hintsAllowed;
  const keyboardBtn = createToggleButton(
    ownerDocument,
    'keyboard-toggle',
    'Показать или скрыть клавиатуру',
    createKeyboardIcon(ownerDocument),
  );
  const handsBtn = createToggleButton(
    ownerDocument,
    'hands-toggle',
    'Показать или скрыть подсказку пальцев',
    createHandsIcon(ownerDocument),
  );
  toggles.append(keyboardBtn, handsBtn);
  root.append(heading, toggles);
  return { root, keyboardBtn, handsBtn };
}

function buildStats(ownerDocument: Document): {
  root: HTMLElement;
  speed: HTMLElement;
  accuracy: HTMLElement;
  errors: HTMLElement;
  progress: HTMLElement;
} {
  const root = ownerDocument.createElement('div');
  root.className = 'hud-stats';
  const metrics = ownerDocument.createElement('div');
  metrics.className = 'hud-metrics';
  const speed = createHudStat(ownerDocument, SPEED_RESERVE);
  const accuracy = createHudStat(ownerDocument, ACCURACY_RESERVE);
  const errors = createHudStat(ownerDocument, ERRORS_RESERVE);
  metrics.append(speed, accuracy, errors);

  const progress = ownerDocument.createElement('div');
  progress.className = 'progress';
  const bar = ownerDocument.createElement('div');
  bar.className = 'progress-bar';
  progress.append(bar);
  root.append(metrics, progress);
  return { root, speed, accuracy, errors, progress: bar };
}

function createHudStat(ownerDocument: Document, reserve: string): HTMLSpanElement {
  const stat = ownerDocument.createElement('span');
  stat.className = 'hud-stat';
  stat.dataset.reserve = reserve;
  return stat;
}

function formatSpeed(value: number | string): string {
  return `Скорость: ${value} зн/мин`;
}

function formatAccuracy(value: number | string): string {
  return `Точность: ${value}%`;
}

function formatErrors(value: number | string): string {
  return `Ошибки: ${value}`;
}

function createToggleButton(
  ownerDocument: Document,
  className: string,
  label: string,
  icon: SVGSVGElement,
): HTMLButtonElement {
  const button = ownerDocument.createElement('button');
  button.type = 'button';
  button.className = `hud-icon-toggle ${className}`;
  button.title = label;
  button.setAttribute('aria-label', label);
  button.append(icon);
  return button;
}
