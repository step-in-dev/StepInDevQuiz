import themeStyles from '../theme.css';
import { flashWrongKey, renderKeyboard } from './keyboard-render';
import { layoutBannerText } from './layout-detect';
import typingStyles from './typing.css';
import { languageBadge, type StudentTypingTextDocument } from './typing-document';
import {
  applyKeyInput,
  computeMetrics,
  createTypingState,
  type TypingState,
} from './typing-engine';
import { recordTypingCompletion } from './typing-progress';

const KEYBOARD_STORAGE_KEY = 'stepindev-typing-keyboard';
const sheet = themeStyles + typingStyles;

export interface TypingCatalogNav {
  onBack?: () => void;
  onNext?: () => void;
}

export interface RenderTypingHandle {
  dispose: () => void;
  focus: () => void;
}

export function renderTyping(
  root: ShadowRoot,
  documentModel: StudentTypingTextDocument,
  nav: TypingCatalogNav = {},
): RenderTypingHandle {
  root.innerHTML = '';
  const ownerDocument = root.ownerDocument;
  const style = ownerDocument.createElement('style');
  style.textContent = sheet;
  root.append(style);

  const wrap = ownerDocument.createElement('div');
  wrap.className = 'typing';
  root.append(wrap);

  let state = createTypingState(documentModel);
  let keyboardOn = readKeyboardPref();
  let timer: number | null = null;
  let completionRecorded = false;
  const chars: HTMLSpanElement[] = [];

  const header = buildHeader(ownerDocument, documentModel, nav);
  const hud = buildHud(ownerDocument);
  const banner = ownerDocument.createElement('div');
  banner.className = 'layout-banner';
  banner.hidden = true;
  const box = ownerDocument.createElement('div');
  box.className = 'typing-box';
  const input = ownerDocument.createElement('input');
  input.className = 'typing-input';
  input.setAttribute('aria-label', 'Поле печати');
  input.autocomplete = 'off';
  input.spellcheck = false;
  const text = ownerDocument.createElement('div');
  text.className = 'typing-text';
  for (const char of documentModel.body) {
    const span = ownerDocument.createElement('span');
    span.className = 'ch';
    span.textContent = char === ' ' ? '\u00a0' : char;
    chars.push(span);
    text.append(span);
  }
  box.append(input, text);
  const keyboard = ownerDocument.createElement('div');
  keyboard.className = 'keyboard-wrap';
  const summary = ownerDocument.createElement('div');
  summary.className = 'summary';
  summary.hidden = true;
  wrap.append(header.root, hud.root, banner, box, keyboard, summary);

  const sync = (): void => {
    paintChars(chars, state);
    paintHud(hud, state, documentModel.language);
    banner.hidden = state.suspectedLayout === null;
    if (state.suspectedLayout) {
      banner.textContent = layoutBannerText(state.suspectedLayout, documentModel.language);
    }
    keyboard.hidden = !keyboardOn || state.finishedAtMs !== null;
    if (!keyboard.hidden) {
      renderKeyboard(keyboard, documentModel.language, state);
      flashWrongKey(keyboard, state.lastErrorCode);
    }
    if (state.finishedAtMs !== null) {
      if (!completionRecorded) {
        completionRecorded = true;
        const metrics = computeMetrics(state, state.finishedAtMs);
        recordTypingCompletion(documentModel.id, metrics.cpm, metrics.accuracy);
      }
      showSummary(summary, state, nav, restart);
      stopTimer();
    }
    scrollActive(box, chars[state.index] ?? chars[chars.length - 1]);
  };

  const restart = (): void => {
    state = createTypingState(documentModel);
    completionRecorded = false;
    summary.hidden = true;
    box.hidden = false;
    hud.root.hidden = false;
    startTimer();
    sync();
    input.focus();
  };

  const onKeyDown = (event: KeyboardEvent): void => {
    if (event.repeat) {
      if (event.key === 'F2' || event.key.length === 1) {
        event.preventDefault();
      }
      return;
    }
    if (event.key === 'F2') {
      event.preventDefault();
      keyboardOn = !keyboardOn;
      writeKeyboardPref(keyboardOn);
      hud.keyboardBtn.classList.toggle('is-on', keyboardOn);
      sync();
      return;
    }
    if (event.ctrlKey || event.metaKey || event.altKey) {
      return;
    }
    if (event.key.length !== 1) {
      return;
    }
    event.preventDefault();
    const previousSeq = state.errorSeq;
    state = applyKeyInput(state, { key: event.key, code: event.code, nowMs: Date.now() });
    if (state.errorSeq !== previousSeq) {
      box.classList.remove('is-shake');
      void box.offsetWidth;
      box.classList.add('is-shake');
    }
    sync();
  };

  const blockPaste = (event: Event): void => {
    event.preventDefault();
  };

  input.addEventListener('keydown', onKeyDown);
  input.addEventListener('paste', blockPaste);
  input.addEventListener('drop', blockPaste);
  box.addEventListener('click', () => input.focus());
  hud.keyboardBtn.addEventListener('click', () => {
    keyboardOn = !keyboardOn;
    writeKeyboardPref(keyboardOn);
    hud.keyboardBtn.classList.toggle('is-on', keyboardOn);
    sync();
    input.focus();
  });
  hud.keyboardBtn.classList.toggle('is-on', keyboardOn);

  const startTimer = (): void => {
    stopTimer();
    timer = window.setInterval(() => {
      if (state.finishedAtMs === null && state.startedAtMs !== null) {
        paintHud(hud, state, documentModel.language);
      }
    }, 500);
  };
  const stopTimer = (): void => {
    if (timer !== null) {
      window.clearInterval(timer);
      timer = null;
    }
  };

  startTimer();
  sync();

  return {
    dispose: () => {
      stopTimer();
      input.removeEventListener('keydown', onKeyDown);
    },
    focus: () => input.focus(),
  };
}

export function renderTypingError(root: ShadowRoot, message: string): void {
  root.innerHTML = '';
  const style = root.ownerDocument.createElement('style');
  style.textContent = sheet;
  const error = root.ownerDocument.createElement('p');
  error.className = 'typing-error';
  error.textContent = message;
  root.append(style, error);
}

interface HudNodes {
  root: HTMLElement;
  speed: HTMLElement;
  accuracy: HTMLElement;
  errors: HTMLElement;
  progress: HTMLElement;
  keyboardBtn: HTMLButtonElement;
}

function buildHeader(
  ownerDocument: Document,
  documentModel: StudentTypingTextDocument,
  nav: TypingCatalogNav,
): { root: HTMLElement } {
  const root = ownerDocument.createElement('header');
  root.className = 'typing-header';
  if (nav.onBack) {
    const back = ownerDocument.createElement('button');
    back.type = 'button';
    back.className = 'linkish';
    back.textContent = '← К списку текстов';
    back.addEventListener('click', nav.onBack);
    root.append(back);
  }
  const title = ownerDocument.createElement('h1');
  title.textContent = documentModel.title;
  const badge = ownerDocument.createElement('span');
  badge.className = 'lang-badge';
  badge.textContent = languageBadge(documentModel.language);
  root.append(title, badge);
  return { root };
}

function buildHud(ownerDocument: Document): HudNodes {
  const root = ownerDocument.createElement('div');
  root.className = 'hud';
  const speed = ownerDocument.createElement('span');
  const accuracy = ownerDocument.createElement('span');
  const errors = ownerDocument.createElement('span');
  const progress = ownerDocument.createElement('div');
  progress.className = 'progress';
  const bar = ownerDocument.createElement('div');
  bar.className = 'progress-bar';
  progress.append(bar);
  const keyboardBtn = ownerDocument.createElement('button');
  keyboardBtn.type = 'button';
  keyboardBtn.className = 'keyboard-toggle';
  keyboardBtn.textContent = 'Клавиатура';
  root.append(speed, accuracy, errors, progress, keyboardBtn);
  return { root, speed, accuracy, errors, progress: bar, keyboardBtn };
}

function paintHud(
  hud: HudNodes,
  state: TypingState,
  language: StudentTypingTextDocument['language'],
): void {
  const metrics = computeMetrics(state, Date.now());
  hud.speed.textContent =
    language === 'en'
      ? `Скорость: ${metrics.cpm} зн/мин · ${metrics.wpm} WPM`
      : `Скорость: ${metrics.cpm} зн/мин`;
  hud.accuracy.textContent = `Точность: ${metrics.accuracy}%`;
  hud.errors.textContent = `Ошибки: ${state.errorCount}`;
  hud.progress.style.width = `${metrics.progress}%`;
}

function paintChars(chars: HTMLSpanElement[], state: TypingState): void {
  for (let i = 0; i < chars.length; i++) {
    const span = chars[i]!;
    span.className = 'ch';
    if (i < state.index) {
      span.classList.add('is-done');
    } else if (i === state.index) {
      span.classList.add('is-current');
      if (state.lastErrorKey) {
        span.classList.add('is-wrong');
      }
    }
  }
}

function showSummary(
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
  actions.append(actionButton(summary.ownerDocument, 'Повторить', restart));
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
): HTMLButtonElement {
  const button = ownerDocument.createElement('button');
  button.type = 'button';
  button.textContent = label;
  button.addEventListener('click', onClick);
  return button;
}

function formatElapsed(elapsedMs: number): string {
  const total = Math.max(0, Math.round(elapsedMs / 1000));
  const minutes = Math.floor(total / 60);
  const seconds = total % 60;
  return `${minutes}:${seconds.toString().padStart(2, '0')}`;
}

function scrollActive(box: HTMLElement, current: HTMLElement | undefined): void {
  if (current && typeof current.scrollIntoView === 'function') {
    current.scrollIntoView({ block: 'nearest', inline: 'nearest' });
  }
  box.scrollTop = Math.max(0, (current?.offsetTop ?? 0) - 24);
}

function readKeyboardPref(): boolean {
  try {
    return localStorage.getItem(KEYBOARD_STORAGE_KEY) === '1';
  } catch {
    return false;
  }
}

function writeKeyboardPref(on: boolean): void {
  try {
    localStorage.setItem(KEYBOARD_STORAGE_KEY, on ? '1' : '0');
  } catch {
    // Ignore quota / private-mode failures.
  }
}
