import { storageSet } from '../storage';
import { readTypingResponseError } from './typing-document';
import type { TypingMetrics } from './typing-engine';
import type { TypingControlSession } from './typing-session-element';

const PROGRESS_INTERVAL_MS = 2500;

interface TypingSubmitResult {
  cpm: number;
  accuracy: number;
  errorCount: number;
  elapsedMs: number;
  weakChars: string[];
}

export interface TypingControlController {
  notifyProgress(typedChars: number, totalChars: number): void;
  submit(
    metrics: TypingMetrics,
    totalKeystrokes: number,
    correctKeystrokes: number,
    errorCount: number,
  ): Promise<SubmitOutcome>;
  retrySubmit(): Promise<SubmitOutcome | null>;
  dispose(): void;
}

export type SubmitOutcome =
  | { kind: 'submitted'; result: TypingSubmitResult }
  | { kind: 'already-submitted' }
  | { kind: 'error'; message: string };

interface PendingSubmitPayload {
  attemptId: string;
  elapsedMs: number;
  totalKeystrokes: number;
  correctKeystrokes: number;
  errorCount: number;
  weakChars: string[];
  fullName?: string;
}

export function createTypingControlController(
  session: TypingControlSession,
): TypingControlController {
  let lastProgressSentAt = 0;
  let lastProgressIndex = 0;
  let trailingTimer: number | null = null;
  let pendingProgress: { typedChars: number; totalChars: number } | null = null;
  let pendingPayload: PendingSubmitPayload | null = null;
  let progressAbort: AbortController | null = null;
  let stopped = false;
  let submitInFlight = false;
  let completed = false;

  const clearTrailingTimer = (): void => {
    if (trailingTimer !== null) {
      window.clearTimeout(trailingTimer);
      trailingTimer = null;
    }
  };

  const abortProgress = (): void => {
    if (progressAbort !== null) {
      progressAbort.abort();
      progressAbort = null;
    }
  };

  const sendProgress = (typedChars: number, totalChars: number): void => {
    if (stopped) {
      return;
    }
    abortProgress();
    const controller = new AbortController();
    progressAbort = controller;
    lastProgressSentAt = Date.now();
    lastProgressIndex = typedChars;
    pendingProgress = null;
    void fetch(`${session.baseSrc}/progress`, {
      method: 'POST',
      credentials: 'same-origin',
      headers: { 'Content-Type': 'application/json' },
      signal: controller.signal,
      body: JSON.stringify({
        attemptId: session.attemptId,
        typedChars: Math.min(typedChars, totalChars),
        totalChars,
      }),
    })
      .then((response) => {
        if (response.status === 409) {
          stopped = true;
          clearTrailingTimer();
          pendingProgress = null;
        }
      })
      .catch(() => {
        // Transient progress ping failures and aborts are safe to ignore.
      })
      .finally(() => {
        if (progressAbort === controller) {
          progressAbort = null;
        }
      });
  };

  const sendSubmit = async (payload: PendingSubmitPayload): Promise<SubmitOutcome> => {
    submitInFlight = true;
    try {
      const response = await fetch(`${session.baseSrc}/submit`, {
        method: 'POST',
        credentials: 'same-origin',
        headers: {
          Accept: 'application/json',
          'Content-Type': 'application/json',
        },
        body: JSON.stringify(payload),
      });
      if (response.status === 409) {
        stopped = true;
        completed = true;
        pendingPayload = null;
        storageSet(session.submittedStorageKey, '1');
        return { kind: 'already-submitted' };
      }

      if (!response.ok) {
        const message = await readTypingResponseError(
          response,
          `Не удалось отправить результат (${response.status}).`,
        );
        return { kind: 'error', message };
      }

      const result = parseTypingSubmitResult((await response.json()) as unknown, payload);
      stopped = true;
      completed = true;
      pendingPayload = null;
      storageSet(session.submittedStorageKey, '1');
      return { kind: 'submitted', result };
    } catch {
      return {
        kind: 'error',
        message: 'Не удалось отправить результат. Проверьте подключение и попробуйте ещё раз.',
      };
    } finally {
      submitInFlight = false;
    }
  };

  return {
    notifyProgress(typedChars: number, totalChars: number): void {
      if (stopped || typedChars <= 0 || typedChars <= lastProgressIndex || totalChars <= 0) {
        return;
      }

      const now = Date.now();
      const elapsed = Math.max(0, now - lastProgressSentAt);
      const isFirst = lastProgressSentAt === 0;
      if (isFirst || elapsed >= PROGRESS_INTERVAL_MS) {
        clearTrailingTimer();
        sendProgress(typedChars, totalChars);
        return;
      }

      pendingProgress = { typedChars, totalChars };
      if (trailingTimer === null) {
        trailingTimer = window.setTimeout(() => {
          trailingTimer = null;
          if (!stopped && pendingProgress && pendingProgress.typedChars > lastProgressIndex) {
            sendProgress(pendingProgress.typedChars, pendingProgress.totalChars);
          }
        }, PROGRESS_INTERVAL_MS - elapsed);
      }
    },

    async submit(metrics, totalKeystrokes, correctKeystrokes, errorCount) {
      if (completed) {
        return { kind: 'already-submitted' };
      }
      if (submitInFlight) {
        return { kind: 'error', message: 'Отправка уже выполняется.' };
      }
      clearTrailingTimer();
      abortProgress();
      pendingProgress = null;
      stopped = true;
      pendingPayload = {
        attemptId: session.attemptId,
        elapsedMs: Math.round(metrics.elapsedMs),
        totalKeystrokes,
        correctKeystrokes,
        errorCount,
        weakChars: metrics.weakChars,
        fullName: session.fullName ?? undefined,
      };
      return sendSubmit(pendingPayload);
    },

    async retrySubmit() {
      if (!pendingPayload || submitInFlight) {
        return null;
      }

      return sendSubmit(pendingPayload);
    },

    dispose(): void {
      stopped = true;
      clearTrailingTimer();
      abortProgress();
      pendingProgress = null;
    },
  };
}

function parseTypingSubmitResult(raw: unknown, payload: PendingSubmitPayload): TypingSubmitResult {
  if (typeof raw !== 'object' || raw === null || Array.isArray(raw)) {
    throw new Error('Malformed submit response');
  }
  const data = raw as Partial<TypingSubmitResult>;
  if (
    typeof data.cpm !== 'number' ||
    !Number.isFinite(data.cpm) ||
    typeof data.accuracy !== 'number' ||
    !Number.isFinite(data.accuracy)
  ) {
    throw new Error('Incomplete submit response');
  }
  return {
    cpm: data.cpm,
    accuracy: data.accuracy,
    errorCount:
      typeof data.errorCount === 'number' && Number.isFinite(data.errorCount)
        ? data.errorCount
        : payload.errorCount,
    elapsedMs:
      typeof data.elapsedMs === 'number' && Number.isFinite(data.elapsedMs)
        ? data.elapsedMs
        : payload.elapsedMs,
    weakChars: Array.isArray(data.weakChars)
      ? data.weakChars.filter((item): item is string => typeof item === 'string')
      : payload.weakChars,
  };
}
