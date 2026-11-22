/** Public custom-element tag. Hosts (Kestrel, cloud, compiled HTML) all mount this. */
export const PLAYER_TAG = 'stepindev-player';

/**
 * Classroom Take host: collects student info / resumes an attempt, then mounts
 * {@link PLAYER_TAG}. Offline HTML export does not use this tag.
 */
export const SESSION_TAG = 'stepindev-quiz-session';

/** Classroom crossword host: practice-only grid loaded from `/api/crosswords/{code}`. */
export const CROSSWORD_TAG = 'stepindev-crossword';

/** Inlined published-test payload in a compiled HTML file. */
export const TEST_DOCUMENT_SCRIPT_ID = 'test-document';

/**
 * Replaced at export time with JSON. Must never appear in the player IIFE.
 * The application compiles a published version into this slot; it does not parse HTML back.
 */
export const TEST_DOCUMENT_PLACEHOLDER = '__STEPINDEV_TEST_DOCUMENT__';

/** postMessage type when the player is iframed on a teacher’s own page. */
export const PLAYER_HEIGHT_MESSAGE_TYPE = 'stepindev-player:height';
