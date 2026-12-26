import { defineCrosswordElement } from './crossword/crossword-element';
import { definePlayerElement } from './player/player-element';
import { defineQuizReviewElement } from './review/review-element';
import { defineQuizSessionElement } from './session/quiz-session-element';
import { defineTypingCatalogElement } from './typing/typing-catalog-element';
import { defineTypingElement } from './typing/typing-element';
import { defineTypingSessionElement } from './typing/typing-session-element';

definePlayerElement();
defineQuizSessionElement();
defineCrosswordElement();
defineQuizReviewElement();
defineTypingElement();
defineTypingSessionElement();
defineTypingCatalogElement();
