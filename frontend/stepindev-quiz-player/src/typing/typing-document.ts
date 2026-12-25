export type TypingLanguage = 'ru' | 'en' | 'be';
export type TypingCategory = 'touch_typing' | 'warmup' | 'general' | 'informatics' | 'hard';

export interface StudentTypingTextDocument {
  id: string;
  title: string;
  language: TypingLanguage;
  category: TypingCategory | null;
  body: string;
  isBuiltIn: boolean;
}

export interface StudentTypingCatalogItem {
  id: string;
  title: string;
  language: TypingLanguage;
  category: TypingCategory | null;
  charCount: number;
  isBuiltIn: boolean;
}

export interface StudentTypingCatalogDocument {
  code: string;
  enabledLanguages: TypingLanguage[];
  items: StudentTypingCatalogItem[];
}

export function parseTypingTextDocument(raw: unknown): StudentTypingTextDocument {
  if (!isRecord(raw)) {
    throw new Error('Документ текста должен быть объектом.');
  }

  return {
    id: requiredString(raw.id, 'Нужен идентификатор текста.'),
    title: requiredString(raw.title, 'Нужно название текста.'),
    language: parseLanguage(raw.language),
    category: parseOptionalCategory(raw.category),
    body: requiredString(raw.body, 'Нужен текст для печати.'),
    isBuiltIn: raw.isBuiltIn === true,
  };
}

export function parseTypingCatalogDocument(raw: unknown): StudentTypingCatalogDocument {
  if (!isRecord(raw)) {
    throw new Error('Документ каталога должен быть объектом.');
  }

  if (!Array.isArray(raw.enabledLanguages) || !Array.isArray(raw.items)) {
    throw new Error('В каталоге нет списка языков или текстов.');
  }

  return {
    code: requiredString(raw.code, 'Нужен код каталога текстов.'),
    enabledLanguages: raw.enabledLanguages.map(parseLanguage),
    items: raw.items.map(parseCatalogItem),
  };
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

export function categoryLabel(category: TypingCategory | null): string {
  switch (category) {
    case 'touch_typing':
      return 'Десять пальцев';
    case 'warmup':
      return 'Разминка';
    case 'general':
      return 'Тексты';
    case 'informatics':
      return 'Информатика';
    case 'hard':
      return 'Сложные';
    default:
      return '';
  }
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
    language: parseLanguage(raw.language),
    category: parseOptionalCategory(raw.category),
    charCount,
    isBuiltIn: raw.isBuiltIn === true,
  };
}

function parseLanguage(value: unknown): TypingLanguage {
  if (value === 'ru' || value === 'en' || value === 'be') {
    return value;
  }
  throw new Error('Некорректный язык текста.');
}

function parseOptionalCategory(value: unknown): TypingCategory | null {
  if (value === null || value === undefined || value === '') {
    return null;
  }
  if (
    value === 'touch_typing' ||
    value === 'warmup' ||
    value === 'general' ||
    value === 'informatics' ||
    value === 'hard'
  ) {
    return value;
  }
  throw new Error('Некорректная категория текста.');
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
