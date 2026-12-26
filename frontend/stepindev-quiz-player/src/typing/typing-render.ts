import themeStyles from '../theme.css';
import handsStyles from './hands.css';
import { renderHands } from './hands-render';
import keyZoneStyles from './key-zones.css';
import keyboardStyles from './keyboard.css';
import { flashWrongKey, renderKeyboard } from './keyboard-render';
import { layoutBannerText } from './layout-detect';
import typingStyles from './typing.css';
import { createTypingControlController, type TypingControlController } from './typing-control';
import type { StudentTypingTextDocument } from './typing-document';
import {
  applyKeyInput,
  computeMetrics,
  createTypingState,
  type TypingState,
} from './typing-engine';
import { buildTypingHud, paintTypingHud, setHudToggleState } from './typing-hud';
import {
  readHandsVisible,
  readKeyboardVisible,
  recordTypingCompletion,
  writeHandsVisible,
  writeKeyboardVisible,
} from './typing-progress';
import type { TypingControlSession } from './typing-session-element';
import {
  showControlSendingSummary,
  showControlSubmitOutcome,
  showTypingSummary,
} from './typing-summary';

const sheet = themeStyles + typingStyles + keyZoneStyles + keyboardStyles + handsStyles;

export interface TypingCatalogNav {
  onBack?: () => void;
}

export interface RenderTypingHandle {
  dispose: () => void;
  focus: () => void;
}

export function renderTyping(
  root: ShadowRoot,
  documentModel: StudentTypingTextDocument,
  nav: TypingCatalogNav = {},
  control?: TypingControlSession,
): RenderTypingHandle {
  root.innerHTML = '';
  const ownerDocument = root.ownerDocument;
  const style = ownerDocument.createElement('style');
  style.textContent = sheet;
  root.append(style);

  const wrap = ownerDocument.createElement('div');
  wrap.className = 'typing';
  root.append(wrap);

  const hintsAllowed = documentModel.allowHints !== false;
  const controlController: TypingControlController | null = control
    ? createTypingControlController(control)
    : null;
  let state = createTypingState(documentModel);
  let keyboardOn = hintsAllowed && readKeyboardVisible();
  let handsOn = hintsAllowed && readHandsVisible();
  let timer: number | null = null;
  let completionRecorded = false;
  const chars: HTMLSpanElement[] = [];

  const hud = buildTypingHud(ownerDocument, documentModel, nav, control);
  const banner = ownerDocument.createElement('div');
  banner.className = 'layout-banner';
  banner.setAttribute('role', 'status');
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
  summary.setAttribute('aria-live', 'polite');
  summary.hidden = true;
  wrap.append(hud.root, banner, box, stage, summary);

  const syncToggleButtons = (): void => {
    setHudToggleState(hud.keyboardBtn, keyboardOn);
    setHudToggleState(hud.handsBtn, handsOn);
  };

  const toggleKeyboard = (): void => {
    if (!hintsAllowed) {
      return;
    }
    keyboardOn = !keyboardOn;
    writeKeyboardVisible(keyboardOn);
    syncToggleButtons();
    sync();
  };

  const toggleHands = (): void => {
    if (!hintsAllowed) {
      return;
    }
    handsOn = !handsOn;
    writeHandsVisible(handsOn);
    syncToggleButtons();
    sync();
  };

  const finishControlAttempt = (): void => {
    if (!control || !controlController || state.finishedAtMs === null) {
      return;
    }
    const metrics = computeMetrics(state, state.finishedAtMs);
    showControlSendingSummary(summary, control);
    let lastErrorOutcome: { kind: 'error'; message: string } | null = null;
    const retry = (): void => {
      showControlSendingSummary(summary, control);
      void controlController.retrySubmit().then((outcome) => {
        if (disposed) {
          return;
        }
        const resolved = outcome ?? lastErrorOutcome;
        if (resolved) {
          if (resolved.kind === 'error') {
            lastErrorOutcome = resolved;
          }
          showControlSubmitOutcome(summary, control, resolved, retry);
        }
      });
    };
    void controlController
      .submit(metrics, state.totalKeystrokes, state.correctKeystrokes, state.errorCount)
      .then((outcome) => {
        if (!disposed) {
          if (outcome.kind === 'error') {
            lastErrorOutcome = outcome;
          }
          showControlSubmitOutcome(summary, control, outcome, retry);
        }
      });
  };

  const sync = (): void => {
    paintChars(chars, state);
    box.classList.toggle('has-error', state.lastErrorKey !== null);
    paintTypingHud(hud, state);
    banner.hidden = !state.wrongLayout;
    const nextBannerText = state.wrongLayout ? layoutBannerText(documentModel.language) : '';
    if (banner.textContent !== nextBannerText) {
      banner.textContent = nextBannerText;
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
        if (controlController) {
          finishControlAttempt();
        } else {
          const metrics = computeMetrics(state, state.finishedAtMs);
          recordTypingCompletion(documentModel.id, metrics.cpm, metrics.accuracy);
          showTypingSummary(summary, state, nav, restart);
        }
      }
      stopTimer();
    } else if (controlController && state.index > 0) {
      controlController.notifyProgress(state.index, documentModel.body.length);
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
    if (state.finishedAtMs !== null) {
      return false;
    }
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
        paintTypingHud(hud, state);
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
      controlController?.dispose();
      if (focusRafId !== null) {
        ownerDocument.defaultView?.cancelAnimationFrame(focusRafId);
        focusRafId = null;
      }
      input.removeEventListener('keydown', onKeyDown);
      input.removeEventListener('paste', blockPaste);
      input.removeEventListener('drop', blockPaste);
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
