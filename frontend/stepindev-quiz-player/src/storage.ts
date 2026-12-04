export function sessionStore(): Storage | null {
  try {
    return globalThis.sessionStorage;
  } catch {
    return null;
  }
}

export function storageGet(key: string, storage: Storage | null = sessionStore()): string | null {
  if (!storage) {
    return null;
  }

  try {
    return storage.getItem(key);
  } catch {
    return null;
  }
}

export function storageSet(
  key: string,
  value: string,
  storage: Storage | null = sessionStore(),
): void {
  if (!storage) {
    return;
  }

  try {
    storage.setItem(key, value);
  } catch {
    // sessionStorage can be unavailable (private mode / quota).
  }
}

export function storageRemove(key: string, storage: Storage | null = sessionStore()): void {
  if (!storage) {
    return;
  }

  try {
    storage.removeItem(key);
  } catch {
    // sessionStorage can be unavailable.
  }
}
