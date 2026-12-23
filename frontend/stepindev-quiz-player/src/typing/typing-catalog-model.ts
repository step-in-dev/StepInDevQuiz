import {
  categoryLabel,
  type StudentTypingCatalogItem,
  type TypingCategory,
  type TypingLanguage,
} from './typing-document';
import type { TypingProgressMap } from './typing-progress';

export type CatalogSectionKey = 'custom' | TypingCategory | 'other';

export interface CatalogSection {
  key: CatalogSectionKey;
  title: string;
  items: StudentTypingCatalogItem[];
}

const SECTION_ORDER: CatalogSectionKey[] = [
  'custom',
  'warmup',
  'general',
  'informatics',
  'hard',
  'other',
];

const SECTION_TITLES: Record<CatalogSectionKey, string> = {
  custom: 'От учителя',
  warmup: categoryLabel('warmup'),
  general: categoryLabel('general'),
  informatics: categoryLabel('informatics'),
  hard: categoryLabel('hard'),
  other: 'Другие тексты',
};

export function resolveCatalogLanguage(
  enabled: TypingLanguage[],
  saved: TypingLanguage | null,
): TypingLanguage {
  if (saved && enabled.includes(saved)) {
    return saved;
  }
  if (enabled.includes('ru')) {
    return 'ru';
  }
  return enabled[0] ?? 'ru';
}

export function groupCatalogSections(items: StudentTypingCatalogItem[]): CatalogSection[] {
  const buckets = new Map<CatalogSectionKey, StudentTypingCatalogItem[]>();
  for (const key of SECTION_ORDER) {
    buckets.set(key, []);
  }
  for (const item of items) {
    buckets.get(sectionKeyFor(item))!.push(item);
  }
  return SECTION_ORDER.flatMap((key) => {
    const sectionItems = buckets.get(key) ?? [];
    if (sectionItems.length === 0) {
      return [];
    }
    return [{ key, title: SECTION_TITLES[key], items: sectionItems }];
  });
}

export function completedCount(
  items: StudentTypingCatalogItem[],
  progress: TypingProgressMap,
): number {
  return items.filter((item) => progress[item.id] !== undefined).length;
}

export function progressLabel(done: number, total: number): string {
  return done === total ? `✓ ${done} из ${total}` : `${done} из ${total}`;
}

export function charCountLabel(charCount: number): string {
  return `~${charCount} зн.`;
}

export function sectionProgressPercent(done: number, total: number): number {
  return total === 0 ? 0 : Math.round((done / total) * 100);
}

function sectionKeyFor(item: StudentTypingCatalogItem): CatalogSectionKey {
  if (!item.isBuiltIn) {
    return 'custom';
  }
  return item.category ?? 'other';
}
