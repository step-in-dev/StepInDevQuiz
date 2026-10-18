import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  clearFocusLossStorage,
  createFocusLossTracker,
  FOCUS_LOSS_GRACE_MS,
  focusLossSettledStorageKey,
  focusLossStorageKey,
} from './focus-loss';

afterEach(() => {
  sessionStorage.clear();
  vi.useRealTimers();
});

describe('createFocusLossTracker', () => {
  it('increments once for a continuous absence and not again for hide after blur', () => {
    vi.useFakeTimers();
    const env = createFocusEnv({ hidden: false, focused: true });
    const tracker = createFocusLossTracker({
      attemptId: 'attempt-1',
      storage: sessionStorage,
      doc: env.doc,
      win: env.win,
    });

    vi.advanceTimersByTime(FOCUS_LOSS_GRACE_MS);
    expect(tracker.getCount()).toBe(0);

    env.setFocused(false);
    env.emitBlur();
    expect(tracker.getCount()).toBe(1);

    env.setHidden(true);
    env.emitVisibility();
    expect(tracker.getCount()).toBe(1);

    env.setFocused(true);
    env.setHidden(false);
    env.emitFocus();
    env.emitVisibility();
    expect(tracker.getCount()).toBe(1);

    env.setHidden(true);
    env.emitVisibility();
    expect(tracker.getCount()).toBe(2);

    tracker.dispose();
  });

  it('ignores blur during the grace period when focus returns before settle', () => {
    vi.useFakeTimers();
    const env = createFocusEnv({ hidden: false, focused: true });
    const tracker = createFocusLossTracker({
      attemptId: 'attempt-grace',
      storage: sessionStorage,
      doc: env.doc,
      win: env.win,
    });

    env.setFocused(false);
    env.emitBlur();
    env.setFocused(true);
    env.emitFocus();
    vi.advanceTimersByTime(FOCUS_LOSS_GRACE_MS);

    expect(tracker.getCount()).toBe(0);
    tracker.dispose();
  });

  it('counts an initial absence when the page is still away after the grace period', () => {
    vi.useFakeTimers();
    const env = createFocusEnv({ hidden: true, focused: false });
    const tracker = createFocusLossTracker({
      attemptId: 'attempt-bg',
      storage: sessionStorage,
      doc: env.doc,
      win: env.win,
    });

    expect(tracker.getCount()).toBe(0);
    vi.advanceTimersByTime(FOCUS_LOSS_GRACE_MS);
    expect(tracker.getCount()).toBe(1);
    expect(sessionStorage.getItem(focusLossSettledStorageKey('attempt-bg'))).toBe('1');

    tracker.dispose();
  });

  it('does not re-count initial away after remount when settled flag is set', () => {
    vi.useFakeTimers();
    const env = createFocusEnv({ hidden: true, focused: false });
    const first = createFocusLossTracker({
      attemptId: 'attempt-remount',
      storage: sessionStorage,
      doc: env.doc,
      win: env.win,
    });
    vi.advanceTimersByTime(FOCUS_LOSS_GRACE_MS);
    expect(first.getCount()).toBe(1);
    first.dispose();

    const second = createFocusLossTracker({
      attemptId: 'attempt-remount',
      storage: sessionStorage,
      doc: env.doc,
      win: env.win,
    });
    vi.advanceTimersByTime(FOCUS_LOSS_GRACE_MS);
    expect(second.getCount()).toBe(1);
    second.dispose();
  });

  it('restores the count from sessionStorage for the same attempt', () => {
    vi.useFakeTimers();
    const key = focusLossStorageKey('attempt-2');
    sessionStorage.setItem(key, '3');
    sessionStorage.setItem(focusLossSettledStorageKey('attempt-2'), '1');

    const env = createFocusEnv({ hidden: false, focused: true });
    const tracker = createFocusLossTracker({
      attemptId: 'attempt-2',
      storage: sessionStorage,
      doc: env.doc,
      win: env.win,
    });

    vi.advanceTimersByTime(FOCUS_LOSS_GRACE_MS);
    expect(tracker.getCount()).toBe(3);

    env.setFocused(false);
    env.emitBlur();
    expect(tracker.getCount()).toBe(4);
    expect(sessionStorage.getItem(key)).toBe('4');

    tracker.dispose();
  });

  it('stops listening after dispose', () => {
    vi.useFakeTimers();
    const env = createFocusEnv({ hidden: false, focused: true });
    const tracker = createFocusLossTracker({
      attemptId: null,
      storage: sessionStorage,
      doc: env.doc,
      win: env.win,
    });

    vi.advanceTimersByTime(FOCUS_LOSS_GRACE_MS);
    tracker.dispose();
    env.setFocused(false);
    env.emitBlur();
    expect(tracker.getCount()).toBe(0);
  });

  it('clearFocusLossStorage removes count and settled flags', () => {
    const attemptId = 'attempt-clear';
    sessionStorage.setItem(focusLossStorageKey(attemptId), '2');
    sessionStorage.setItem(focusLossSettledStorageKey(attemptId), '1');

    clearFocusLossStorage(attemptId, sessionStorage);

    expect(sessionStorage.getItem(focusLossStorageKey(attemptId))).toBeNull();
    expect(sessionStorage.getItem(focusLossSettledStorageKey(attemptId))).toBeNull();
  });
});

function createFocusEnv(initial: { hidden: boolean; focused: boolean }): {
  doc: Document;
  win: Window;
  setHidden: (hidden: boolean) => void;
  setFocused: (focused: boolean) => void;
  emitVisibility: () => void;
  emitBlur: () => void;
  emitFocus: () => void;
} {
  let hidden = initial.hidden;
  let focused = initial.focused;
  const visibilityListeners = new Set<() => void>();
  const blurListeners = new Set<() => void>();
  const focusListeners = new Set<() => void>();

  const doc = {
    get hidden() {
      return hidden;
    },
    hasFocus: () => focused,
    addEventListener: (type: string, listener: EventListenerOrEventListenerObject) => {
      const fn =
        typeof listener === 'function' ? listener : () => listener.handleEvent(new Event(type));
      if (type === 'visibilitychange') {
        visibilityListeners.add(fn as () => void);
      }
    },
    removeEventListener: (type: string, listener: EventListenerOrEventListenerObject) => {
      const fn = typeof listener === 'function' ? listener : () => undefined;
      if (type === 'visibilitychange') {
        visibilityListeners.delete(fn as () => void);
      }
    },
  } as unknown as Document;

  const win = {
    addEventListener: (type: string, listener: EventListenerOrEventListenerObject) => {
      const fn =
        typeof listener === 'function' ? listener : () => listener.handleEvent(new Event(type));
      if (type === 'blur') {
        blurListeners.add(fn as () => void);
      } else if (type === 'focus') {
        focusListeners.add(fn as () => void);
      }
    },
    removeEventListener: (type: string, listener: EventListenerOrEventListenerObject) => {
      const fn = typeof listener === 'function' ? listener : () => undefined;
      if (type === 'blur') {
        blurListeners.delete(fn as () => void);
      } else if (type === 'focus') {
        focusListeners.delete(fn as () => void);
      }
    },
    setTimeout: (callback: () => void, ms: number) => {
      // Delegate so vitest fake timers can drive the grace period.
      return globalThis.setTimeout(callback, ms) as unknown as number;
    },
    clearTimeout: (id: number) => {
      globalThis.clearTimeout(id);
    },
  } as unknown as Window;

  return {
    doc,
    win,
    setHidden: (next) => {
      hidden = next;
    },
    setFocused: (next) => {
      focused = next;
    },
    emitVisibility: () => {
      for (const listener of visibilityListeners) {
        listener();
      }
    },
    emitBlur: () => {
      for (const listener of blurListeners) {
        listener();
      }
    },
    emitFocus: () => {
      for (const listener of focusListeners) {
        listener();
      }
    },
  };
}
