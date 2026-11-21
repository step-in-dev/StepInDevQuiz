export const PROGRESS_DEBOUNCE_MS = 400;

export type ProgressPostResult = 'ok' | 'conflict' | 'error';

export interface ProgressSync {
  schedule: () => void;
  stop: () => void;
  dispose: () => void;
}

export function createProgressSync(options: {
  url: string;
  getBody: () => unknown;
  delayMs?: number;
  fetchImpl?: typeof fetch;
}): ProgressSync {
  const delayMs = options.delayMs ?? PROGRESS_DEBOUNCE_MS;
  const fetchImpl = options.fetchImpl ?? fetch;
  let timer: ReturnType<typeof setTimeout> | null = null;
  let inFlight = false;
  let pending = false;
  let stopped = false;

  const post = async (): Promise<ProgressPostResult> => {
    try {
      const response = await fetchImpl(options.url, {
        method: 'POST',
        credentials: 'same-origin',
        headers: {
          Accept: 'application/json',
          'Content-Type': 'application/json',
        },
        body: JSON.stringify(options.getBody()),
      });
      if (response.status === 409) {
        return 'conflict';
      }

      if (!response.ok) {
        return 'error';
      }

      return 'ok';
    } catch {
      return 'error';
    }
  };

  const send = async (): Promise<void> => {
    if (stopped) {
      return;
    }

    inFlight = true;
    pending = false;
    let result: ProgressPostResult = 'error';
    try {
      result = await post();
    } finally {
      inFlight = false;
    }

    if (stopped) {
      return;
    }

    if (result === 'conflict') {
      stop();
      return;
    }

    if (pending) {
      void send();
    }
  };

  const schedule = (): void => {
    if (stopped) {
      return;
    }

    if (inFlight) {
      pending = true;
      return;
    }

    if (timer !== null) {
      clearTimeout(timer);
    }

    timer = setTimeout(() => {
      timer = null;
      void send();
    }, delayMs);
  };

  const stop = (): void => {
    stopped = true;
    pending = false;
    if (timer !== null) {
      clearTimeout(timer);
      timer = null;
    }
  };

  return { schedule, stop, dispose: stop };
}
