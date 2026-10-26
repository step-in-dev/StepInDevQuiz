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
export function httpSessionSource(
  url: string,
  attemptId: string | null = null,
  fetchImpl: typeof fetch = fetch,
): SessionSource {
  return {
    async load() {
      const documentUrl = withAttemptId(url, attemptId);
      const response = await fetchImpl(documentUrl, {
        credentials: 'same-origin',
        headers: { Accept: 'application/json' },
      });

      if (response.status === 409) {
        throw new Error('Вы уже отправили ответы по этой попытке.');
      }

      if (!response.ok) {
        throw new Error(`Не удалось загрузить тест (${response.status}).`);
      }

      const document = parseTestDocument((await response.json()) as unknown);
      return resolveQuestionImageUrls(document, url);
    },
  };
}

/** Resolve relative image.src (images/<hash>) against the quiz document URL. */
export function resolveQuestionImageUrls(
  document: TestDocument,
  documentUrl: string,
): TestDocument {
  const withoutQuery = documentUrl.split('?')[0]!.replace(/\/$/, '');
  const baseHref = new URL(`${withoutQuery}/`, globalThis.location?.href ?? 'http://localhost/')
    .href;
  return {
    ...document,
    questions: document.questions.map((question) => {
      if (!question.image || question.image.src.startsWith('data:')) {
        return question;
      }

      return {
        ...question,
        image: {
          ...question.image,
          src: new URL(question.image.src, baseHref).href,
        },
      };
    }),
  };
}

export function withAttemptId(url: string, attemptId: string | null): string {
  if (!attemptId) {
    return url;
  }

  const separator = url.includes('?') ? '&' : '?';
  return `${url}${separator}attemptId=${encodeURIComponent(attemptId)}`;
}

export function quizCodeFromSrc(src: string): string | null {
  const trimmed = src.replace(/\/$/, '');
  const slash = trimmed.lastIndexOf('/');
  const code = slash >= 0 ? trimmed.slice(slash + 1) : trimmed;
  return code.length > 0 ? code : null;
}

/** Per-tab flag so the session gate can lock after submit without loading the document. */
export function sessionSubmittedStorageKey(code: string): string {
  return `stepindev.submitted:${code}`;
}
