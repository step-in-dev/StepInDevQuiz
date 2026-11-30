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

/** In-page JSON payload used by player tests (`mountEmbedded`). */
export const TEST_DOCUMENT_SCRIPT_ID = 'test-document';
