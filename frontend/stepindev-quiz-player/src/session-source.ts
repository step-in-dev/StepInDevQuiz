import { parseTestDocument, type TestDocument } from './document';

export interface SessionSource {
  load(): Promise<TestDocument>;
}

/** Compiled HTML / USB: the published version is already in the page. */
export function embeddedSessionSource(jsonText: string): SessionSource {
  return {
    load() {
      return Promise.resolve(parseTestDocument(JSON.parse(jsonText) as unknown));
    },
  };
}

/** Classroom and online: the host page points at a session document URL. */
export function httpSessionSource(url: string, fetchImpl: typeof fetch = fetch): SessionSource {
  return {
    async load() {
      const response = await fetchImpl(url, {
        credentials: 'same-origin',
        headers: { Accept: 'application/json' },
      });

      if (!response.ok) {
        throw new Error(`Failed to load test document (${response.status}).`);
      }

      return parseTestDocument((await response.json()) as unknown);
    },
  };
}
