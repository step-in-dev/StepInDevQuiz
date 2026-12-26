export type TypingLanguage = 'ru' | 'en' | 'be';

export interface StudentTypingTextDocument {
  id: string;
  title: string;
  language: TypingLanguage;
  body: string;
  allowHints?: boolean;
}

export interface StudentTypingCatalogItem {
  id: string;
  title: string;
  charCount: number;
}

export interface StudentTypingCatalogSection {
  key: string;
  title: string;
  language: TypingLanguage;
  items: StudentTypingCatalogItem[];
}

export interface StudentTypingCatalogDocument {
  enabledLanguages: TypingLanguage[];
  sections: StudentTypingCatalogSection[];
}

export function parseTypingTextDocument(raw: unknown): StudentTypingTextDocument {
  if (!isRecord(raw)) {
    throw new Error('Документ текста должен быть объектом.');
  }

  return {
    id: requiredString(raw.id, 'Нужен идентификатор текста.'),
    title: requiredString(raw.title, 'Нужно название текста.'),
    language: parseLanguage(raw.language),
    body: requiredString(raw.body, 'Нужен текст для печати.'),
    allowHints: typeof raw.allowHints === 'boolean' ? raw.allowHints : true,
  };
}

export function parseTypingCatalogDocument(raw: unknown): StudentTypingCatalogDocument {
  if (!isRecord(raw)) {
    throw new Error('Документ каталога должен быть объектом.');
  }

  if (!Array.isArray(raw.enabledLanguages) || !Array.isArray(raw.sections)) {
    throw new Error('В каталоге нет списка языков или разделов.');
  }

  return {
    enabledLanguages: raw.enabledLanguages.map(parseLanguage),
    sections: raw.sections.map(parseCatalogSection),
  };
}

export async function readTypingResponseError(
  response: Response,
  fallback: string,
): Promise<string> {
  try {
    const payload = (await response.json()) as unknown;
    if (isRecord(payload) && typeof payload.error === 'string' && payload.error.length > 0) {
      return payload.error;
    }
  } catch {
    // Fall through to the status message.
  }
  return fallback;
}

export function languageBadge(language: TypingLanguage): string {
  return language.toUpperCase();
}

export function languageLabel(language: TypingLanguage): string {
  if (language === 'en') {
    return 'English';
  }
  if (language === 'be') {
    return 'Беларуская';
  }
  return 'Русский';
}

function parseCatalogSection(raw: unknown): StudentTypingCatalogSection {
  if (!isRecord(raw)) {
    throw new Error('Раздел каталога должен быть объектом.');
  }

  if (!Array.isArray(raw.items)) {
    throw new Error('В разделе каталога нет списка текстов.');
  }

  return {
    key: requiredString(raw.key, 'Нужен ключ раздела каталога.'),
    title: requiredString(raw.title, 'Нужно название раздела каталога.'),
    language: parseLanguage(raw.language),
    items: raw.items.map(parseCatalogItem),
  };
}

function parseCatalogItem(raw: unknown): StudentTypingCatalogItem {
  if (!isRecord(raw)) {
    throw new Error('Карточка текста должна быть объектом.');
  }

  const charCount = raw.charCount;
  if (typeof charCount !== 'number' || !Number.isFinite(charCount) || charCount < 0) {
    throw new Error('Нужна длина текста.');
  }

  return {
    id: requiredString(raw.id, 'Нужен идентификатор текста.'),
    title: requiredString(raw.title, 'Нужно название текста.'),
    charCount,
  };
}

function parseLanguage(value: unknown): TypingLanguage {
  if (value === 'ru' || value === 'en' || value === 'be') {
    return value;
  }
  throw new Error('Некорректный язык текста.');
}

function requiredString(value: unknown, message: string): string {
  if (typeof value !== 'string' || value.length === 0) {
    throw new Error(message);
  }
  return value;
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null;
}
