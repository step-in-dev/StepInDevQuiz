import { answerTextMaxLength } from '../attempt-limits';
import type { Question, TestDocument } from '../document';
import {
  type AnswerMap,
  fieldName,
  handleSubmit,
  isChoiceSelected,
  mergeVisibleAnswer,
} from './answers';
import { clearFocusLossStorage, createFocusLossTracker } from './focus-loss';
import { createMatches } from './match-question';
import { identityPresentation, type Presentation, presentQuestions } from './order';
import playerStyles from './player.css';
import { appendChoiceText, createPrompt } from './prompt-dom';
import { createSteps } from './step-reorder';

export type { AnswerMap, AnswerValue, GradeResult, QuestionGrade } from './answers';

export interface RenderPlayerOptions {
  answers: AnswerMap;
  onAnswersChange: (answers: AnswerMap) => void;
  submitUrl?: string | null;
  presentation?: Presentation;
  attemptId?: string | null;
  alreadySubmitted?: boolean;
  onSubmitted?: (() => void) | null;
  fullName?: string | null;
  startedAt?: number | null;
}

export interface RenderPlayerHandle {
  dispose: () => void;
}

export function renderPlayer(
  root: ShadowRoot,
  document: TestDocument,
  options: RenderPlayerOptions,
): RenderPlayerHandle {
  const {
    answers,
    onAnswersChange,
    submitUrl = null,
    presentation = identityPresentation(document),
    attemptId = null,
    alreadySubmitted = false,
    onSubmitted = null,
    fullName = null,
    startedAt = null,
  } = options;

  root.innerHTML = '';

  const style = root.ownerDocument.createElement('style');
  style.textContent = playerStyles;
  root.append(style);

  const wrapper = root.ownerDocument.createElement('div');
  wrapper.className = 'player';

  const heading = root.ownerDocument.createElement('h1');
  heading.textContent = document.title;
  wrapper.append(heading);

  const questions = presentQuestions(document, presentation);
  let currentIndex = 0;
  let currentAnswers: AnswerMap = { ...answers };
  let submitted = alreadySubmitted;
  let locked = false;
  let timerId: ReturnType<typeof setInterval> | null = null;
  const focusLoss = submitted ? null : createFocusLossTracker({ attemptId });

  const progressHeader = root.ownerDocument.createElement('div');
  progressHeader.className = 'progress-header';

  const progressRow = root.ownerDocument.createElement('div');
  progressRow.className = 'progress-row';

  const progress = root.ownerDocument.createElement('p');
  progress.className = 'progress';

  const timer = root.ownerDocument.createElement('p');
  timer.className = 'timer';
  timer.hidden = true;

  progressRow.append(progress, timer);

  const progressTrack = root.ownerDocument.createElement('div');
  progressTrack.className = 'progress-track';
  progressTrack.setAttribute('aria-hidden', 'true');

  const progressFill = root.ownerDocument.createElement('div');
  progressFill.className = 'progress-fill';
  progressTrack.append(progressFill);
  progressHeader.append(progressRow, progressTrack);
  wrapper.append(progressHeader);

  const form = root.ownerDocument.createElement('form');
  const questionHost = root.ownerDocument.createElement('div');
  questionHost.className = 'question';

  const previous = root.ownerDocument.createElement('button');
  previous.type = 'button';
  previous.className = 'previous';
  previous.textContent = 'Назад';

  const next = root.ownerDocument.createElement('button');
  next.type = 'button';
  next.className = 'next';
  next.textContent = 'Далее';

  const submit = root.ownerDocument.createElement('button');
  submit.type = 'submit';
  submit.textContent = 'Отправить';
  submit.disabled = submitted;

  const actions = root.ownerDocument.createElement('div');
  actions.className = 'actions';
  actions.append(previous, next, submit);

  const status = root.ownerDocument.createElement('p');
  status.className = 'status';
  if (submitted) {
    status.hidden = false;
    status.textContent = 'Ответы уже отправлены.';
  } else {
    status.hidden = true;
  }

  const persist = (): void => {
    // Disabled fieldset controls are omitted from FormData; never merge after lock
    // or a checked choice / open-text value would be wiped before submit/retry.
    if (locked) {
      return;
    }

    currentAnswers = mergeVisibleAnswer(form, questions[currentIndex]!, currentAnswers);
    onAnswersChange(currentAnswers);
  };

  const applyLock = (): void => {
    locked = true;
    questionHost.classList.add('is-locked');
    const fieldset = questionHost.querySelector('fieldset');
    if (fieldset instanceof HTMLFieldSetElement) {
      fieldset.disabled = true;
    }

    previous.disabled = true;
    next.disabled = true;
  };

  const showQuestion = (): void => {
    const question = questions[currentIndex]!;
    progress.textContent = `Вопрос ${currentIndex + 1} из ${questions.length}`;
    progressFill.style.width = `${((currentIndex + 1) / questions.length) * 100}%`;
    previous.disabled = locked || currentIndex === 0;
    next.disabled = locked || currentIndex === questions.length - 1;
    questionHost.replaceChildren(
      createFieldset(root.ownerDocument, question, currentIndex + 1, currentAnswers),
    );
    if (locked) {
      applyLock();
    }
    if (question.type === 'order' && currentAnswers[question.id] === undefined) {
      persist();
    }
  };

  const runSubmit = (): void => {
    if (submitted) {
      return;
    }

    persist();
    void handleSubmit(
      form,
      document,
      currentAnswers,
      submit,
      status,
      submitUrl,
      attemptId,
      fullName,
      focusLoss?.getCount() ?? 0,
      () => {
        submitted = true;
        clearFocusLossStorage(attemptId ?? null);
        focusLoss?.dispose();
        progressHeader.hidden = true;
        questionHost.hidden = true;
        actions.hidden = true;
        onSubmitted?.();
      },
      () => {
        submitted = true;
        clearFocusLossStorage(attemptId ?? null);
        focusLoss?.dispose();
        submit.disabled = true;
        onSubmitted?.();
      },
    );
  };

  const stopTimer = (): void => {
    if (timerId !== null) {
      clearInterval(timerId);
      timerId = null;
    }
  };

  const expire = (): void => {
    stopTimer();
    timer.textContent = '00:00';
    timer.hidden = false;
    persist();
    applyLock();
    if (!submitted) {
      runSubmit();
    }
  };

  const tick = (): void => {
    if (startedAt === null || document.timeLimitMinutes === undefined || submitted) {
      return;
    }

    const deadlineMs = startedAt + document.timeLimitMinutes * 60_000;
    const remainingMs = deadlineMs - Date.now();
    if (remainingMs <= 0) {
      expire();
      return;
    }

    timer.hidden = false;
    timer.textContent = formatRemaining(remainingMs);
  };

  previous.addEventListener('click', () => {
    if (locked) {
      return;
    }

    persist();
    if (currentIndex === 0) {
      return;
    }

    currentIndex -= 1;
    showQuestion();
  });
  next.addEventListener('click', () => {
    if (locked) {
      return;
    }

    persist();
    if (currentIndex >= questions.length - 1) {
      return;
    }

    currentIndex += 1;
    showQuestion();
  });

  questionHost.addEventListener(
    'keydown',
    (event) => {
      if (locked) {
        event.preventDefault();
        event.stopPropagation();
      }
    },
    true,
  );

  form.append(questionHost, actions, status);
  form.addEventListener('input', () => {
    if (!locked) {
      persist();
    }
  });
  form.addEventListener('change', () => {
    if (!locked) {
      persist();
    }
  });
  form.addEventListener('submit', (event) => {
    event.preventDefault();
    if (submitted) {
      return;
    }

    runSubmit();
  });

  showQuestion();
  wrapper.append(form);
  root.append(wrapper);

  if (startedAt !== null && document.timeLimitMinutes !== undefined && !submitted) {
    tick();
    if (!submitted && !locked) {
      timerId = setInterval(tick, 250);
    }
  }

  return {
    dispose: () => {
      stopTimer();
      focusLoss?.dispose();
    },
  };
}

export function renderError(root: ShadowRoot, message: string): void {
  root.innerHTML = '';
  const style = root.ownerDocument.createElement('style');
  style.textContent = playerStyles;
  const status = root.ownerDocument.createElement('p');
  status.className = 'status error';
  status.textContent = message;
  const wrapper = root.ownerDocument.createElement('div');
  wrapper.className = 'player';
  wrapper.append(status);
  root.append(style, wrapper);
}

function formatRemaining(remainingMs: number): string {
  const totalSeconds = Math.max(0, Math.ceil(remainingMs / 1000));
  const minutes = Math.floor(totalSeconds / 60);
  const seconds = totalSeconds % 60;
  return `${String(minutes).padStart(2, '0')}:${String(seconds).padStart(2, '0')}`;
}

function createFieldset(
  ownerDocument: globalThis.Document,
  question: Question,
  questionNumber: number,
  answers: AnswerMap,
): HTMLFieldSetElement {
  const fieldset = ownerDocument.createElement('fieldset');
  fieldset.dataset.questionId = question.id;

  const legend = ownerDocument.createElement('legend');
  legend.className = 'visually-hidden';
  legend.textContent = `Вопрос ${questionNumber}`;
  fieldset.append(legend);

  fieldset.append(createPrompt(ownerDocument, question.prompt));

  if (question.type === 'open-text') {
    const input = ownerDocument.createElement('input');
    input.type = 'text';
    input.name = fieldName(question);
    input.autocomplete = 'off';
    input.maxLength = answerTextMaxLength;
    const stored = answers[question.id];
    if (typeof stored === 'string') {
      input.value = stored;
    }
    fieldset.append(input);
    return fieldset;
  }

  if (question.type === 'order') {
    fieldset.append(createSteps(ownerDocument, question, answers));
    return fieldset;
  }

  if (question.type === 'matching') {
    fieldset.append(createMatches(ownerDocument, question, answers));
    return fieldset;
  }

  const choices = ownerDocument.createElement('div');
  choices.className = 'choices';
  const stored = answers[question.id];

  for (const choice of question.choices) {
    const label = ownerDocument.createElement('label');
    const input = ownerDocument.createElement('input');
    input.type = question.type === 'multiple-choice' ? 'checkbox' : 'radio';
    input.name = fieldName(question);
    input.value = choice.id;
    input.checked = isChoiceSelected(stored, choice.id);
    label.append(input);
    appendChoiceText(ownerDocument, label, choice.text);
    choices.append(label);
  }

  fieldset.append(choices);
  return fieldset;
}
