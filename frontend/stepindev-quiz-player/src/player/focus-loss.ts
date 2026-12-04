import { sessionStore, storageGet, storageRemove, storageSet } from '../storage';

/** Ignore transient blur/visibility churn while the player mounts. */
export const FOCUS_LOSS_GRACE_MS = 300;

export function focusLossStorageKey(attemptId: string | null): string {
  return attemptId
    ? `stepindev.player.focusLoss:${attemptId}`
    : 'stepindev.player.focusLoss:anonymous';
}

export function focusLossSettledStorageKey(attemptId: string | null): string {
  return `${focusLossStorageKey(attemptId)}:settled`;
}

export interface FocusLossTracker {
  getCount: () => number;
  dispose: () => void;
}

export interface FocusLossTrackerOptions {
  attemptId?: string | null;
  storage?: Storage | null;
  doc?: Document;
  win?: Window;
  graceMs?: number;
  /** Injected for tests; defaults to window.setTimeout. */
  schedule?: (callback: () => void, ms: number) => { clear: () => void };
  onIncrement?: (count: number) => void;
}

export function createFocusLossTracker(options: FocusLossTrackerOptions = {}): FocusLossTracker {
  const {
    attemptId = null,
    storage = sessionStore(),
    doc = document,
    win = window,
    graceMs = FOCUS_LOSS_GRACE_MS,
    schedule = defaultSchedule(win),
    onIncrement,
  } = options;

  const key = focusLossStorageKey(attemptId);
  const settledKey = focusLossSettledStorageKey(attemptId);
  let count = readStoredCount(storage, key);
  let away = isAway(doc);
  let armed = false;
  let disposed = false;

  const sync = (): void => {
    if (disposed) {
      return;
    }

    const nextAway = isAway(doc);
    if (!armed) {
      // Track state through mount noise without incrementing.
      away = nextAway;
      return;
    }

    if (nextAway && !away) {
      count += 1;
      writeStoredCount(storage, key, count);
      onIncrement?.(count);
    }

    away = nextAway;
  };

  doc.addEventListener('visibilitychange', sync);
  win.addEventListener('blur', sync);
  win.addEventListener('focus', sync);

  const armHandle = schedule(() => {
    if (disposed) {
      return;
    }

    armed = true;
    away = isAway(doc);

    // Background-tab open (or still away after settle): count once per attempt.
    if (away && !readSettled(storage, settledKey)) {
      count += 1;
      writeStoredCount(storage, key, count);
      onIncrement?.(count);
    }

    writeSettled(storage, settledKey);
  }, graceMs);

  return {
    getCount: () => count,
    dispose: () => {
      if (disposed) {
        return;
      }

      disposed = true;
      armHandle.clear();
      doc.removeEventListener('visibilitychange', sync);
      win.removeEventListener('blur', sync);
      win.removeEventListener('focus', sync);
    },
  };
}

export function clearFocusLossStorage(
  attemptId: string | null,
  storage: Storage | null = sessionStore(),
): void {
  storageRemove(focusLossStorageKey(attemptId), storage);
  storageRemove(focusLossSettledStorageKey(attemptId), storage);
}

function isAway(doc: Document): boolean {
  return doc.hidden || !doc.hasFocus();
}

function readStoredCount(storage: Storage | null, key: string): number {
  const raw = storageGet(key, storage);
  if (!raw) {
    return 0;
  }

  const parsed = Number(raw);
  return Number.isFinite(parsed) && parsed >= 0 ? Math.floor(parsed) : 0;
}

function writeStoredCount(storage: Storage | null, key: string, count: number): void {
  storageSet(key, String(count), storage);
}

function readSettled(storage: Storage | null, key: string): boolean {
  return storageGet(key, storage) === '1';
}

function writeSettled(storage: Storage | null, key: string): void {
  storageSet(key, '1', storage);
}

function defaultSchedule(win: Window): (callback: () => void, ms: number) => { clear: () => void } {
  return (callback, ms) => {
    const id = win.setTimeout(callback, ms);
    return {
      clear: () => {
        win.clearTimeout(id);
      },
    };
  };
}
