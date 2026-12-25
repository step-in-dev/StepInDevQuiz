import type {
  StudentTypingCatalogDocument,
  StudentTypingCatalogItem,
  StudentTypingCatalogSection,
  TypingLanguage,
} from './typing-document';
import type { TypingProgressMap } from './typing-progress';

const CUSTOM_SECTION_KEY = 'custom';
const CUSTOM_SECTION_ZONE = 'zone-lr';

/** Finger-zone classes from key-zones.css cycled across non-custom sections. */
const BUILTIN_SECTION_ZONES = ['zone-lm', 'zone-lp', 'zone-li', 'zone-ri', 'zone-rr'] as const;

export interface CatalogSectionWithZone {
  section: StudentTypingCatalogSection;
  zoneClass: string;
}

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

export function hasCatalogItems(catalog: StudentTypingCatalogDocument): boolean {
  return catalog.sections.some((section) => section.items.length > 0);
}

export function sectionsForLanguage(
  catalog: StudentTypingCatalogDocument,
  language: TypingLanguage,
): StudentTypingCatalogSection[] {
  return catalog.sections.filter(
    (section) => section.language === language && section.items.length > 0,
  );
}

export function sectionsWithZones(
  sections: StudentTypingCatalogSection[],
): CatalogSectionWithZone[] {
  let builtInIndex = 0;
  return sections.map((section) => {
    if (section.key === CUSTOM_SECTION_KEY) {
      return { section, zoneClass: CUSTOM_SECTION_ZONE };
    }
    const zoneClass = BUILTIN_SECTION_ZONES[builtInIndex % BUILTIN_SECTION_ZONES.length]!;
    builtInIndex++;
    return { section, zoneClass };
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
