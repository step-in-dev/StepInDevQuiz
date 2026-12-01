import type { AnswerKeyEntry, Question, TestDocument } from '../document';
import type { Presentation } from '../player/order';
import type { ReviewOverlay } from '../player/review-overlay';
import type { ReviewQuestion, ReviewReport } from './review-types';

export function toPracticeDocument(
  report: ReviewReport,
  questions: ReviewQuestion[],
  imageUrl: (imageId: string) => string,
): { document: TestDocument; presentation: Presentation } {
  const mapped: Question[] = questions.map((question) => toQuestion(question, imageUrl));
  const answerKey: AnswerKeyEntry[] = questions.map((question, index) =>
    toAnswerKey(question, mapped[index]!),
  );
  const choiceIdsByQuestion: Record<string, string[]> = {};
  for (const [index, question] of questions.entries()) {
    const mappedQuestion = mapped[index]!;
    const ids = mappedQuestion.choices.map((choice) => choice.id);
    choiceIdsByQuestion[question.questionId] =
      question.type === 'order' || question.type === 'matching'
        ? shuffleChoiceIds(ids, question.questionId)
        : ids;
  }

  return {
    document: {
      id: report.quizId,
      title: report.title,
      questions: mapped,
      practice: true,
      answerKey,
    },
    presentation: {
      questionIds: mapped.map((question) => question.id),
      choiceIdsByQuestion,
      questionShuffle: 'none',
    },
  };
}

export function buildWrongOverlay(question: ReviewQuestion): ReviewOverlay | null {
  switch (question.type) {
    case 'single-choice':
    case 'multiple-choice': {
      const wrongs = (question.choices ?? []).filter(
        (choice) => !choice.isCorrect && choice.count > 0,
      );
      if (wrongs.length === 0) {
        return null;
      }

      let best = wrongs[0]!;
      for (const choice of wrongs) {
        if (choice.count > best.count) {
          best = choice;
        }
      }

      return {
        kind: 'wrong',
        variant: 'choice',
        choiceId: best.choiceId,
        badge: wrongShare(best.count, question.seenCount),
      };
    }
    case 'open-text': {
      const wrong = question.openText?.wrongAnswers[0];
      if (!wrong) {
        return null;
      }

      return {
        kind: 'wrong',
        variant: 'text',
        text: wrong.text,
        caption: wrongCaption(wrong.count, question.seenCount),
      };
    }
    case 'order': {
      const wrong = question.order?.wrongSequences[0];
      if (!wrong) {
        return null;
      }

      return {
        kind: 'wrong',
        variant: 'order',
        sequence: wrong.sequence,
        caption: wrongCaption(wrong.count, question.seenCount),
      };
    }
    case 'matching': {
      const terms = question.matching?.terms ?? [];
      const termMatches = terms.map((term) => {
        const wrong = term.wrongMatches[0];
        return wrong
          ? { text: wrong.text, badge: wrongShare(wrong.count, question.seenCount) }
          : null;
      });
      if (termMatches.every((item) => item === null)) {
        return null;
      }

      return {
        kind: 'wrong',
        variant: 'matching',
        termMatches,
      };
    }
    default:
      return null;
  }
}

export function buildCorrectOverlay(question: ReviewQuestion): ReviewOverlay {
  switch (question.type) {
    case 'single-choice':
    case 'multiple-choice':
      return {
        kind: 'correct',
        variant: 'choice',
        choiceIds: (question.choices ?? [])
          .filter((choice) => choice.isCorrect)
          .map((choice) => choice.choiceId),
      };
    case 'open-text':
      return {
        kind: 'correct',
        variant: 'text',
        text: question.openText?.acceptedAnswer ?? '',
      };
    case 'order':
      return {
        kind: 'correct',
        variant: 'order',
        sequence: question.order?.correctSequence ?? [],
      };
    case 'matching':
      return {
        kind: 'correct',
        variant: 'matching',
        matches: (question.matching?.terms ?? []).map((term) => term.expectedMatch),
      };
    default:
      return {
        kind: 'correct',
        variant: 'text',
        text: '',
      };
  }
}

function toQuestion(question: ReviewQuestion, imageUrl: (imageId: string) => string): Question {
  const image = question.image
    ? {
        src: imageUrl(question.image.id),
        width: question.image.width,
        height: question.image.height,
      }
    : undefined;

  if (question.type === 'open-text') {
    return {
      id: question.questionId,
      prompt: question.prompt,
      type: 'open-text',
      choices: [],
      terms: [],
      ...(image ? { image } : {}),
    };
  }

  if (question.type === 'order') {
    const sequence = question.order?.correctSequence ?? [];
    return {
      id: question.questionId,
      prompt: question.prompt,
      type: 'order',
      choices: sequence.map((text, index) => ({ id: `step-${index}`, text })),
      terms: [],
      ...(image ? { image } : {}),
    };
  }

  if (question.type === 'matching') {
    const terms = question.matching?.terms ?? [];
    return {
      id: question.questionId,
      prompt: question.prompt,
      type: 'matching',
      choices: terms.map((term, index) => ({ id: `match-${index}`, text: term.expectedMatch })),
      terms: terms.map((term) => term.term),
      ...(image ? { image } : {}),
    };
  }

  return {
    id: question.questionId,
    prompt: question.prompt,
    type: question.type,
    choices: (question.choices ?? []).map((choice) => ({ id: choice.choiceId, text: choice.text })),
    terms: [],
    ...(image ? { image } : {}),
  };
}

function toAnswerKey(question: ReviewQuestion, mapped: Question): AnswerKeyEntry {
  const base: AnswerKeyEntry = { questionId: mapped.id, points: 1 };
  if (mapped.type === 'open-text') {
    return { ...base, acceptedAnswer: question.openText?.acceptedAnswer ?? '' };
  }

  if (mapped.type === 'order' || mapped.type === 'matching') {
    return { ...base, sequence: mapped.choices.map((choice) => choice.id) };
  }

  return {
    ...base,
    correctChoiceIds: (question.choices ?? [])
      .filter((choice) => choice.isCorrect)
      .map((choice) => choice.choiceId),
  };
}

function wrongCaption(count: number, seenCount: number): string {
  return `Частая ошибка · ${wrongShare(count, seenCount)}`;
}

function wrongShare(count: number, seenCount: number): string {
  return `${count} из ${seenCount}`;
}

function shuffleChoiceIds(ids: string[], seedKey: string): string[] {
  const random = mulberry32(hashString(seedKey));
  const next = [...ids];
  for (let index = next.length - 1; index > 0; index -= 1) {
    const swapIndex = Math.floor(random() * (index + 1));
    const current = next[index]!;
    next[index] = next[swapIndex]!;
    next[swapIndex] = current;
  }

  if (next.length >= 2 && next.every((id, index) => id === ids[index])) {
    next.push(next.shift()!);
  }

  return next;
}

function hashString(value: string): number {
  let hash = 2166136261;
  for (let index = 0; index < value.length; index += 1) {
    hash ^= value.charCodeAt(index);
    hash = Math.imul(hash, 16777619);
  }

  return hash >>> 0;
}

function mulberry32(seed: number): () => number {
  let state = seed >>> 0;
  return () => {
    state += 0x6d2b79f5;
    let next = Math.imul(state ^ (state >>> 15), 1 | state);
    next ^= next + Math.imul(next ^ (next >>> 7), 61 | next);
    return ((next ^ (next >>> 14)) >>> 0) / 4294967296;
  };
}
