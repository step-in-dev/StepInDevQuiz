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
  'touch_typing',
  'warmup',
  'general',
  'informatics',
  'hard',
  'other',
];

const SECTION_TITLES: Record<CatalogSectionKey, string> = {
  custom: 'От учителя',
  touch_typing: categoryLabel('touch_typing'),
  warmup: categoryLabel('warmup'),
  general: categoryLabel('general'),
  informatics: categoryLabel('informatics'),
  hard: categoryLabel('hard'),
  other: 'Другие тексты',
};

/** Finger-zone class from key-zones.css; null keeps the neutral key colour. */
export const SECTION_ZONES: Record<CatalogSectionKey, string | null> = {
  custom: 'zone-lr',
  touch_typing: 'zone-lm',
  warmup: 'zone-lp',
  general: 'zone-li',
  informatics: 'zone-ri',
  hard: 'zone-rr',
  other: null,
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

export function charCountLabel(charCount: number): string {
  return `~${charCount} зн.`;
}

function sectionKeyFor(item: StudentTypingCatalogItem): CatalogSectionKey {
  if (!item.isBuiltIn) {
    return 'custom';
  }
  return item.category ?? 'other';
}
