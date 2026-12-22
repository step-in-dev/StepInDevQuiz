import themeStyles from '../theme.css';
import handsStyles from './hands.css';
import { renderHands } from './hands-render';
import keyboardStyles from './keyboard.css';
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
import { createHandsIcon, createKeyboardIcon } from './typing-icons';
import { recordTypingCompletion } from './typing-progress';
import { showTypingSummary } from './typing-summary';

const KEYBOARD_STORAGE_KEY = 'stepindev-typing-keyboard';
const HANDS_STORAGE_KEY = 'stepindev-typing-hands';
const sheet = themeStyles + typingStyles + keyboardStyles + handsStyles;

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
  let keyboardOn = readBoolPref(KEYBOARD_STORAGE_KEY);
  let handsOn = readBoolPref(HANDS_STORAGE_KEY);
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
  const caret = ownerDocument.createElement('div');
  caret.className = 'typing-caret';
  caret.setAttribute('aria-hidden', 'true');
  const viewport = ownerDocument.createElement('div');
  viewport.className = 'typing-viewport';
  const text = ownerDocument.createElement('div');
  text.className = 'typing-text is-instant';
  for (const char of documentModel.body) {
    const span = ownerDocument.createElement('span');
    span.className = 'ch';
    span.textContent = char === ' ' ? '\u00a0' : char;
    chars.push(span);
    text.append(span);
  }
  viewport.append(text);
  box.append(input, caret, viewport);

  const stage = ownerDocument.createElement('div');
  stage.className = 'typing-stage';
  const leftHand = ownerDocument.createElement('div');
  leftHand.className = 'hand-wrap hand-left';
  leftHand.setAttribute('aria-hidden', 'true');
  const keyboard = ownerDocument.createElement('div');
  keyboard.className = 'keyboard-wrap';
  const rightHand = ownerDocument.createElement('div');
  rightHand.className = 'hand-wrap hand-right';
  rightHand.setAttribute('aria-hidden', 'true');
  stage.append(leftHand, keyboard, rightHand);

  const summary = ownerDocument.createElement('div');
  summary.className = 'summary';
  summary.hidden = true;
  wrap.append(header.root, hud.root, banner, box, stage, summary);

  const syncToggleButtons = (): void => {
    setToggleState(hud.keyboardBtn, keyboardOn);
    setToggleState(hud.handsBtn, handsOn);
  };

  const toggleKeyboard = (): void => {
    keyboardOn = !keyboardOn;
    writeBoolPref(KEYBOARD_STORAGE_KEY, keyboardOn);
    syncToggleButtons();
    sync();
  };

  const toggleHands = (): void => {
    handsOn = !handsOn;
    writeBoolPref(HANDS_STORAGE_KEY, handsOn);
    syncToggleButtons();
    sync();
  };

  const sync = (): void => {
    paintChars(chars, state);
    box.classList.toggle('has-error', state.lastErrorKey !== null);
    paintHud(hud, state, documentModel.language);
    banner.hidden = state.suspectedLayout === null;
    if (state.suspectedLayout) {
      banner.textContent = layoutBannerText(state.suspectedLayout, documentModel.language);
    }
    const isActive = state.finishedAtMs === null;
    const showKeyboard = keyboardOn && isActive;
    const showHands = handsOn && isActive;
    stage.hidden = !showKeyboard && !showHands;
    stage.classList.toggle('has-keyboard', showKeyboard);
    stage.classList.toggle('has-hands', showHands);
    keyboard.hidden = !showKeyboard;
    leftHand.hidden = !showHands;
    rightHand.hidden = !showHands;
    if (showKeyboard) {
      renderKeyboard(keyboard, documentModel.language, state);
    }
    if (showHands) {
      renderHands(leftHand, rightHand, documentModel.language, state);
    }
    if (state.finishedAtMs !== null) {
      if (!completionRecorded) {
        completionRecorded = true;
        const metrics = computeMetrics(state, state.finishedAtMs);
        recordTypingCompletion(documentModel.id, metrics.cpm, metrics.accuracy);
      }
      showTypingSummary(summary, state, nav, restart);
      stopTimer();
    }
    positionTape(text, chars, state.index);
  };

  const restart = (): void => {
    state = createTypingState(documentModel);
    completionRecorded = false;
    summary.hidden = true;
    box.hidden = false;
    hud.root.hidden = false;
    text.classList.add('is-instant');
    startTimer();
    sync();
    void text.offsetWidth;
    text.classList.remove('is-instant');
    focusInput();
  };

  const onKeyDown = (event: KeyboardEvent): boolean => {
    if (event.ctrlKey || event.metaKey || event.altKey) {
      return false;
    }
    if (event.repeat) {
      if (event.key.length === 1) {
        event.preventDefault();
        return true;
      }
      return false;
    }
    if (event.key.length !== 1) {
      return false;
    }
    event.preventDefault();
    const previousSeq = state.errorSeq;
    state = applyKeyInput(state, { key: event.key, code: event.code, nowMs: Date.now() });
    const hadNewError = state.errorSeq !== previousSeq;
    if (hadNewError) {
      box.classList.remove('is-shake');
      void box.offsetWidth;
      box.classList.add('is-shake');
    }
    sync();
    if (hadNewError && !keyboard.hidden) {
      flashWrongKey(keyboard, state.lastErrorCode);
    }
    return true;
  };

  const blockPaste = (event: Event): void => {
    event.preventDefault();
  };

  let disposed = false;
  let focusRafId: number | null = null;

  const focusInput = (): void => {
    if (!disposed && state.finishedAtMs === null && input.isConnected) {
      input.focus();
    }
  };

  const onDocumentKeyDown = (event: KeyboardEvent): void => {
    if (event.composedPath().includes(input) || shouldLeaveKeyToControl(event, state)) {
      return;
    }
    if (onKeyDown(event)) {
      focusInput();
    }
  };

  const onWrapClick = (event: MouseEvent): void => {
    if (hasInteractiveControl(event)) {
      return;
    }
    if (hasExpandedSelection(root, ownerDocument)) {
      return;
    }
    focusInput();
  };

  input.addEventListener('keydown', onKeyDown);
  input.addEventListener('paste', blockPaste);
  input.addEventListener('drop', blockPaste);
  ownerDocument.addEventListener('keydown', onDocumentKeyDown, true);
  ownerDocument.addEventListener('paste', blockPaste, true);
  ownerDocument.addEventListener('drop', blockPaste, true);
  wrap.addEventListener('click', onWrapClick);
  hud.keyboardBtn.addEventListener('click', () => {
    toggleKeyboard();
    focusInput();
  });
  hud.handsBtn.addEventListener('click', () => {
    toggleHands();
    focusInput();
  });
  syncToggleButtons();
  queueMicrotask(focusInput);
  focusRafId = ownerDocument.defaultView?.requestAnimationFrame(focusInput) ?? null;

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
  void text.offsetWidth;
  text.classList.remove('is-instant');

  return {
    dispose: () => {
      disposed = true;
      stopTimer();
      if (focusRafId !== null) {
        ownerDocument.defaultView?.cancelAnimationFrame(focusRafId);
        focusRafId = null;
      }
      input.removeEventListener('keydown', onKeyDown);
      ownerDocument.removeEventListener('keydown', onDocumentKeyDown, true);
      ownerDocument.removeEventListener('paste', blockPaste, true);
      ownerDocument.removeEventListener('drop', blockPaste, true);
      wrap.removeEventListener('click', onWrapClick);
    },
    focus: focusInput,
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
  handsBtn: HTMLButtonElement;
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
  const metrics = ownerDocument.createElement('div');
  metrics.className = 'hud-metrics';
  const speed = ownerDocument.createElement('span');
  speed.className = 'hud-stat';
  const accuracy = ownerDocument.createElement('span');
  accuracy.className = 'hud-stat';
  const errors = ownerDocument.createElement('span');
  errors.className = 'hud-stat';
  metrics.append(speed, accuracy, errors);

  const progress = ownerDocument.createElement('div');
  progress.className = 'progress';
  const bar = ownerDocument.createElement('div');
  bar.className = 'progress-bar';
  progress.append(bar);

  const toggles = ownerDocument.createElement('div');
  toggles.className = 'hud-toggles';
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

  root.append(metrics, progress, toggles);
  return { root, speed, accuracy, errors, progress: bar, keyboardBtn, handsBtn };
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

function setToggleState(button: HTMLButtonElement, on: boolean): void {
  button.classList.toggle('is-on', on);
  button.setAttribute('aria-pressed', String(on));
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

function positionTape(text: HTMLElement, chars: readonly HTMLSpanElement[], index: number): void {
  const current = chars[index];
  const offset = current ? current.offsetLeft : text.scrollWidth;
  text.style.transform = `translate3d(${-offset}px, 0, 0)`;
}

function shouldLeaveKeyToControl(event: KeyboardEvent, state: TypingState): boolean {
  if (state.finishedAtMs !== null) {
    return true;
  }
  if (hasEditableControl(event)) {
    return true;
  }
  if (event.key !== ' ' && event.key !== 'Enter') {
    return false;
  }
  return hasInteractiveControl(event);
}

function hasInteractiveControl(event: Event): boolean {
  return event.composedPath().some(isInteractiveControl);
}

function hasExpandedSelection(root: ShadowRoot, ownerDocument: Document): boolean {
  const shadowSelection = readShadowSelection(root);
  if (shadowSelection && !shadowSelection.isCollapsed) {
    return true;
  }
  const documentSelection = ownerDocument.defaultView?.getSelection();
  return Boolean(documentSelection && !documentSelection.isCollapsed);
}

function readShadowSelection(root: ShadowRoot): Selection | null {
  const shadowRoot = root as ShadowRoot & { getSelection?: () => Selection | null };
  return shadowRoot.getSelection?.() ?? null;
}

function hasEditableControl(event: Event): boolean {
  return event.composedPath().some(isEditableControl);
}

function isInteractiveControl(node: EventTarget): boolean {
  return (
    node instanceof HTMLButtonElement ||
    node instanceof HTMLAnchorElement ||
    isEditableControl(node)
  );
}

function isEditableControl(node: EventTarget): boolean {
  return (
    node instanceof HTMLInputElement ||
    node instanceof HTMLTextAreaElement ||
    node instanceof HTMLSelectElement ||
    (node instanceof HTMLElement && node.isContentEditable)
  );
}

function readBoolPref(key: string): boolean {
  try {
    return localStorage.getItem(key) !== '0';
  } catch {
    return true;
  }
}

function writeBoolPref(key: string, on: boolean): void {
  try {
    localStorage.setItem(key, on ? '1' : '0');
  } catch {
    // Ignore quota / private-mode failures.
  }
}
