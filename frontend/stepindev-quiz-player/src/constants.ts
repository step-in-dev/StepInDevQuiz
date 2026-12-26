/** Public custom-element tag mounted by the classroom Take page and by player tests. */
export const PLAYER_TAG = 'stepindev-player';

/**
 * Classroom Take host: collects student info / resumes an attempt, then mounts
 * {@link PLAYER_TAG}.
 */
export const SESSION_TAG = 'stepindev-quiz-session';

/** Classroom crossword host: practice-only grid loaded from `/api/crosswords/{code}`. */
export const CROSSWORD_TAG = 'stepindev-crossword';

/** Loopback classroom discussion host: anonymous per-question analytics. */
export const REVIEW_TAG = 'stepindev-quiz-review';

/** Classroom typing tutor: strict inline practice for one text. */
export const TYPING_TAG = 'stepindev-typing';

/** Classroom typing session host: practice direct mount or control-mode name gate. */
export const TYPING_SESSION_TAG = 'stepindev-typing-session';

/** Classroom free-practice catalog: students pick a language and text. */
export const TYPING_CATALOG_TAG = 'stepindev-typing-catalog';

/** In-page JSON payload used by player tests (`mountEmbedded`). */
export const TEST_DOCUMENT_SCRIPT_ID = 'test-document';
