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
  let pendingPayload: PendingSubmitPayload | null = null;

  const sendSubmit = async (payload: PendingSubmitPayload): Promise<SubmitOutcome> => {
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

      const data = (await response.json()) as Partial<TypingSubmitResult>;
      storageSet(session.submittedStorageKey, '1');
      return {
        kind: 'submitted',
        result: {
          cpm: typeof data.cpm === 'number' ? data.cpm : 0,
          accuracy: typeof data.accuracy === 'number' ? data.accuracy : 100,
          errorCount: typeof data.errorCount === 'number' ? data.errorCount : payload.errorCount,
          elapsedMs: typeof data.elapsedMs === 'number' ? data.elapsedMs : payload.elapsedMs,
          weakChars: Array.isArray(data.weakChars)
            ? data.weakChars.filter((item): item is string => typeof item === 'string')
            : payload.weakChars,
        },
      };
    } catch {
      return {
        kind: 'error',
        message: 'Не удалось отправить результат. Проверьте подключение и попробуйте ещё раз.',
      };
    }
  };

  return {
    notifyProgress(typedChars: number, totalChars: number): void {
      if (typedChars <= 0 || typedChars <= lastProgressIndex || totalChars <= 0) {
        return;
      }

      const now = Date.now();
      const isFirst = lastProgressSentAt === 0;
      if (!isFirst && now - lastProgressSentAt < PROGRESS_INTERVAL_MS) {
        return;
      }

      lastProgressSentAt = now;
      lastProgressIndex = typedChars;
      void fetch(`${session.baseSrc}/progress`, {
        method: 'POST',
        credentials: 'same-origin',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          attemptId: session.attemptId,
          typedChars: Math.min(typedChars, totalChars),
          totalChars,
        }),
      }).catch(() => {
        // Transient progress ping failures are safe to ignore.
      });
    },

    async submit(metrics, totalKeystrokes, correctKeystrokes, errorCount) {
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
      if (!pendingPayload) {
        return null;
      }

      return sendSubmit(pendingPayload);
    },
  };
}
