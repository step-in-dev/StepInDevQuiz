import type { Question, TestDocument } from '../document';
import themeStyles from '../theme.css';
import {
  type AnswerMap,
  formatGradeStatus,
  type GradeResult,
  handleSubmit,
  isChoiceSelected,
  isPartialCredit,
  mergeVisibleAnswer,
  type QuestionGrade,
} from './answers';
import { type ConfirmDialog, openConfirmDialog } from './confirm-dialog';
import { clearFocusLossStorage, createFocusLossTracker } from './focus-loss';
import { createMatches } from './match-question';
import openTextStyles from './open-text.css';
import { identityPresentation, type Presentation, presentQuestions } from './order';
import playerStyles from './player.css';
import { runPracticeCheck as postPracticeCheck } from './practice-check';
import promptStyles from './prompt.css';
import { createPrompt } from './prompt-dom';
import { createChoiceLabel, createOpenTextInput } from './question-cards';
import { paintReviewOverlay, type ReviewOverlay } from './review-overlay';
import { createSteps } from './step-reorder';

const playerSheet = themeStyles + promptStyles + playerStyles + openTextStyles;

export type { AnswerMap, AnswerValue, GradeResult, QuestionGrade } from './answers';
export type { ReviewOverlay } from './review-overlay';

export interface RenderPlayerOptions {
  answers: AnswerMap;
  onAnswersChange: (answers: AnswerMap) => void;
  initialQuestionId?: string | null;
  onPositionChange?: ((questionId: string) => void) | null;
  submitUrl?: string | null;
  presentation?: Presentation;
  attemptId?: string | null;
  alreadySubmitted?: boolean;
  onSubmitted?: (() => void) | null;
  onBeforeSubmit?: (() => number | null | undefined) | null;
  onFocusLoss?: ((count: number) => void) | null;
  fullName?: string | null;
  startedAt?: number | null;
  readOnly?: boolean;
}

export interface RenderPlayerHandle {
  dispose: () => void;
  getFocusLossCount: () => number;
  goToQuestion: (questionId: string) => void;
  step: (delta: number) => void;
  setReviewOverlay: (overlay: ReviewOverlay | null) => void;
}

export function renderPlayer(
  root: ShadowRoot,
  document: TestDocument,
  options: RenderPlayerOptions,
): RenderPlayerHandle {
  const {
    answers,
    onAnswersChange,
    initialQuestionId = null,
    onPositionChange = null,
    submitUrl = null,
    presentation = identityPresentation(document),
    attemptId = null,
    alreadySubmitted = false,
    onSubmitted = null,
    onBeforeSubmit = null,
    onFocusLoss = null,
    fullName = null,
    startedAt = null,
    readOnly = false,
  } = options;

  root.innerHTML = '';

  const style = root.ownerDocument.createElement('style');
  style.textContent = playerSheet;
  root.append(style);

  const wrapper = root.ownerDocument.createElement('div');
  wrapper.className = 'player';

  const heading = root.ownerDocument.createElement('h1');
  heading.textContent = document.title;
  wrapper.append(heading);

  const questions = presentQuestions(document, presentation);
  const forwardOnly = document.forwardOnly === true;
  const practice = document.practice === true;
  const restoredIndex =
    initialQuestionId === null
      ? 0
      : questions.findIndex((question) => question.id === initialQuestionId);
  let currentIndex = restoredIndex >= 0 ? restoredIndex : 0;
  let currentAnswers: AnswerMap = { ...answers };
  let submitted = practice ? false : alreadySubmitted;
  let locked = false;
  let confirmOpen = false;
  let confirmDialog: ConfirmDialog | null = null;
  let timerId: ReturnType<typeof setInterval> | null = null;
  const practiceMarks = new Map<string, QuestionGrade>();
  let checking = false;
  let currentOverlay: ReviewOverlay | null = null;
  const focusLoss =
    practice || submitted || readOnly
      ? null
      : createFocusLossTracker({
          attemptId,
          onIncrement: onFocusLoss ?? undefined,
        });

  const progressHeader = root.ownerDocument.createElement('div');
  progressHeader.className = 'progress-header';

  const progressRow = root.ownerDocument.createElement('div');
  progressRow.className = 'progress-row';

  const progress = root.ownerDocument.createElement('p');
  progress.className = 'progress';

  const timer = root.ownerDocument.createElement('p');
  Object.assign(timer, { className: 'timer', hidden: true });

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
  submit.type = 'button';
  submit.className = 'submit';
  submit.textContent = practice ? 'Проверить' : 'Закончить тест';
  submit.disabled = submitted;

  const practiceMark = root.ownerDocument.createElement('p');
  practiceMark.className = 'practice-mark';
  practiceMark.hidden = true;

  const forwardOnlyNote = root.ownerDocument.createElement('p');
  forwardOnlyNote.className = 'forward-only-note';
  forwardOnlyNote.id = 'stepindev-forward-only-note';
  forwardOnlyNote.textContent = 'После нажатия «Далее» вернуться к этому вопросу будет нельзя.';
  if (forwardOnly) {
    next.setAttribute('aria-describedby', forwardOnlyNote.id);
  }

  const actions = root.ownerDocument.createElement('div');
  actions.className = 'actions';
  if (forwardOnly) {
    actions.append(next, submit);
  } else {
    actions.append(previous, next, submit);
  }
  if (readOnly) {
    actions.hidden = true;
  }

  const status = root.ownerDocument.createElement('p');
  status.className = 'status';
  if (submitted) {
    status.hidden = false;
    status.textContent = 'Ответы уже отправлены.';
  } else {
    status.hidden = true;
  }

  const hidePracticeStatus = (): void => {
    status.hidden = true;
    status.textContent = '';
    status.classList.remove('error');
  };

  const updatePracticeMark = (): void => {
    if (!practice) {
      practiceMark.hidden = true;
      return;
    }

    const question = questions[currentIndex]!;
    const grade = practiceMarks.get(question.id);
    if (grade === undefined) {
      practiceMark.hidden = true;
      practiceMark.textContent = '';
      practiceMark.classList.remove('is-correct', 'is-partial', 'is-wrong');
      return;
    }

    practiceMark.hidden = false;
    const isPartial = isPartialCredit(grade, question.points);
    if (grade.isCorrect) {
      practiceMark.textContent = 'Верно';
      practiceMark.classList.toggle('is-correct', true);
      practiceMark.classList.toggle('is-partial', false);
      practiceMark.classList.toggle('is-wrong', false);
      return;
    }

    if (isPartial) {
      const totalPoints =
        typeof grade.totalPoints === 'number' && grade.totalPoints > 0
          ? grade.totalPoints
          : question.points;
      practiceMark.textContent =
        typeof totalPoints === 'number' && totalPoints > 0
          ? `Частично верно: ${grade.earnedPoints} из ${totalPoints}`
          : 'Частично верно';
      practiceMark.classList.toggle('is-correct', false);
      practiceMark.classList.toggle('is-partial', true);
      practiceMark.classList.toggle('is-wrong', false);
      return;
    }

    practiceMark.textContent = 'Неверно';
    practiceMark.classList.toggle('is-correct', false);
    practiceMark.classList.toggle('is-partial', false);
    practiceMark.classList.toggle('is-wrong', true);
  };

  const clearPracticeMarkForQuestion = (questionId: string): void => {
    practiceMarks.delete(questionId);
    hidePracticeStatus();
    updatePracticeMark();
  };

  const persist = (): void => {
    // Disabled fieldset controls are omitted from FormData; never merge after lock
    // or a checked choice / open-text value would be wiped before submit/retry.
    // Review overlays are read-only paint and must not overwrite practice answers.
    if (locked || readOnly || currentOverlay !== null) {
      return;
    }

    const question = questions[currentIndex]!;
    const previous = currentAnswers[question.id];
    currentAnswers = mergeVisibleAnswer(form, question, currentAnswers);
    const next = currentAnswers[question.id];
    if (practice && JSON.stringify(previous) !== JSON.stringify(next)) {
      clearPracticeMarkForQuestion(question.id);
    }

    onAnswersChange(currentAnswers);
  };

  const updateForwardOnlyNote = (): void => {
    if (!forwardOnly) {
      return;
    }

    forwardOnlyNote.hidden = locked || submitted || currentIndex >= questions.length - 1;
  };

  const updatePrimaryCta = (): void => {
    const onLast = currentIndex >= questions.length - 1;
    next.classList.toggle('primary', !locked && !onLast);
    submit.classList.toggle('primary', locked || onLast);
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
    updateForwardOnlyNote();
    updatePrimaryCta();
  };

  const applyOverlayChrome = (): void => {
    questionHost.classList.toggle('is-read-only', readOnly);
    const fieldset = questionHost.querySelector('fieldset');
    if (fieldset instanceof HTMLFieldSetElement) {
      fieldset.disabled = locked || readOnly || currentOverlay !== null;
    }

    submit.disabled = checking || submitted || readOnly;
    updatePracticeMark();
  };

  const paintQuestion = (): void => {
    const question = questions[currentIndex]!;
    progress.textContent = `Вопрос ${currentIndex + 1} из ${questions.length}`;
    progressFill.style.width = `${((currentIndex + 1) / questions.length) * 100}%`;
    previous.disabled = locked || currentIndex === 0;
    next.disabled = locked || currentIndex === questions.length - 1;
    updatePrimaryCta();
    updateForwardOnlyNote();
    if (practice) {
      hidePracticeStatus();
    }
    questionHost.replaceChildren(
      createFieldset(
        root.ownerDocument,
        question,
        currentIndex + 1,
        currentAnswers,
        currentOverlay,
        readOnly,
      ),
    );
    applyOverlayChrome();
    if (locked) {
      applyLock();
    }
    if (
      !readOnly &&
      currentOverlay === null &&
      question.type === 'order' &&
      currentAnswers[question.id] === undefined
    ) {
      persist();
    }
  };

  const showQuestion = (): void => {
    currentOverlay = null;
    paintQuestion();
    onPositionChange?.(questions[currentIndex]!.id);
  };

  const navigateTo = (index: number): void => {
    if (index < 0 || index >= questions.length || locked || confirmOpen) {
      return;
    }

    if (index === currentIndex) {
      return;
    }

    if (currentOverlay === null) {
      persist();
    }

    currentOverlay = null;
    currentIndex = index;
    paintQuestion();
    onPositionChange?.(questions[currentIndex]!.id);
  };

  const setBackgroundInert = (inert: boolean): void => {
    heading.inert = inert;
    progressHeader.inert = inert;
    form.inert = inert;
  };

  const closeConfirm = (restoreFocus = true): void => {
    if (!confirmDialog) {
      return;
    }

    confirmDialog.close(restoreFocus);
    confirmDialog = null;
    confirmOpen = false;
  };

  const runSubmit = (): void => {
    if (submitted) {
      return;
    }

    persist();
    const submitQuestion = onBeforeSubmit?.();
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
        forwardOnlyNote.hidden = true;
        actions.hidden = true;
        onSubmitted?.();
      },
      () => {
        submitted = true;
        clearFocusLossStorage(attemptId ?? null);
        focusLoss?.dispose();
        submit.disabled = true;
        updateForwardOnlyNote();
        onSubmitted?.();
      },
      typeof submitQuestion === 'number' ? submitQuestion : null,
    );
  };

  const openConfirm = (): void => {
    if (submitted || locked || confirmOpen) {
      return;
    }

    persist();
    confirmOpen = true;
    confirmDialog = openConfirmDialog({
      ownerDocument: root.ownerDocument,
      wrapper,
      forwardOnly,
      remainingAhead: questions.length - currentIndex - 1,
      answeredCount: Object.keys(currentAnswers).length,
      questionCount: questions.length,
      setBackgroundInert,
      canRestoreFocus: () => !submitted && !locked,
      restoreFocusTarget: submit,
      onCancel: () => closeConfirm(true),
      onConfirm: () => {
        closeConfirm(false);
        runSubmit();
      },
    });
  };

  const stopTimer = (): void => {
    if (timerId !== null) {
      clearInterval(timerId);
      timerId = null;
    }
  };

  const expire = (): void => {
    stopTimer();
    closeConfirm(false);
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
    if (forwardOnly || locked || confirmOpen) {
      return;
    }

    navigateTo(currentIndex - 1);
  });
  next.addEventListener('click', () => {
    if (locked || confirmOpen) {
      return;
    }

    navigateTo(currentIndex + 1);
  });

  questionHost.addEventListener(
    'keydown',
    (event) => {
      if (locked || readOnly) {
        event.preventDefault();
        event.stopPropagation();
      }
    },
    true,
  );

  const onConfirmKeydown = (event: KeyboardEvent): void => {
    if (!confirmOpen || event.key !== 'Escape') {
      return;
    }

    event.preventDefault();
    closeConfirm(true);
  };
  root.ownerDocument.addEventListener('keydown', onConfirmKeydown);

  if (forwardOnly) {
    form.append(questionHost, forwardOnlyNote, practiceMark, actions, status);
  } else {
    form.append(questionHost, practiceMark, actions, status);
  }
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

  const applyPracticeGrade = (result: GradeResult, checkedQuestionId: string): void => {
    const grade = result.questions.find((item) => item.questionId === checkedQuestionId);
    if (grade) {
      practiceMarks.set(checkedQuestionId, grade);
    } else {
      practiceMarks.delete(checkedQuestionId);
    }

    if (questions[currentIndex]?.id === checkedQuestionId) {
      status.hidden = false;
      status.classList.remove('error');
      status.textContent = formatGradeStatus(result, document.questions.length);
    } else {
      hidePracticeStatus();
    }

    updatePracticeMark();
  };

  const showPracticeStatusOnQuestion = (checkedQuestionId: string, message: string): void => {
    if (questions[currentIndex]?.id !== checkedQuestionId) {
      hidePracticeStatus();
      return;
    }

    status.hidden = false;
    status.textContent = message;
  };

  const runPracticeCheck = async (): Promise<void> => {
    if (checking) {
      return;
    }

    persist();
    const checkedQuestionId = questions[currentIndex]!.id;
    checking = true;
    submit.disabled = true;
    status.hidden = false;
    status.classList.remove('error');
    status.textContent = 'Проверка…';

    try {
      await postPracticeCheck({
        submitUrl,
        document,
        currentAnswers,
        checkedQuestionId,
        status: {
          applyGrade: applyPracticeGrade,
          showLocalNote: showPracticeStatusOnQuestion,
          showError: (questionId, message) => {
            if (questions[currentIndex]?.id === questionId) {
              status.classList.add('error');
              status.hidden = false;
              status.textContent = message;
            } else {
              hidePracticeStatus();
            }
          },
        },
      });
    } finally {
      checking = false;
      submit.disabled = submitted || readOnly || currentOverlay !== null;
    }
  };

  const beginSubmit = (): void => {
    if (practice) {
      void runPracticeCheck();
      return;
    }

    if (submitted || confirmOpen) {
      return;
    }

    // Timer lock: skip confirm so a failed auto-submit can be retried.
    if (locked) {
      runSubmit();
      return;
    }

    openConfirm();
  };
  submit.addEventListener('click', beginSubmit);
  form.addEventListener('submit', (event) => {
    event.preventDefault();
  });

  showQuestion();
  if (submitted) {
    progressHeader.hidden = true;
    questionHost.hidden = true;
    forwardOnlyNote.hidden = true;
    actions.hidden = true;
  }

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
      closeConfirm(false);
      root.ownerDocument.removeEventListener('keydown', onConfirmKeydown);
      focusLoss?.dispose();
    },
    getFocusLossCount: () => focusLoss?.getCount() ?? 0,
    goToQuestion: (questionId: string) => {
      const index = questions.findIndex((question) => question.id === questionId);
      if (index < 0) {
        return;
      }

      if (index === currentIndex) {
        currentOverlay = null;
        paintQuestion();
        onPositionChange?.(questionId);
        return;
      }

      navigateTo(index);
    },
    step: (delta: number) => {
      navigateTo(currentIndex + delta);
    },
    setReviewOverlay: (overlay: ReviewOverlay | null) => {
      currentOverlay = overlay;
      paintQuestion();
    },
  };
}

export function renderError(root: ShadowRoot, message: string): void {
  root.innerHTML = '';
  const style = root.ownerDocument.createElement('style');
  style.textContent = playerSheet;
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
  overlay: ReviewOverlay | null,
  readOnly: boolean,
): HTMLFieldSetElement {
  const fieldset = ownerDocument.createElement('fieldset');
  fieldset.dataset.questionId = question.id;

  const legend = ownerDocument.createElement('legend');
  legend.className = 'visually-hidden';
  legend.textContent = `Вопрос ${questionNumber}`;
  fieldset.append(legend);

  fieldset.append(createPrompt(ownerDocument, question.prompt, { lineNumbers: true }));
  if (question.image) {
    const img = ownerDocument.createElement('img');
    img.className = 'prompt-image';
    img.src = question.image.src;
    img.width = question.image.width;
    img.height = question.image.height;
    Object.assign(img, { alt: '', decoding: 'async' });
    fieldset.append(img);
  }

  if (overlay) {
    paintReviewOverlay(ownerDocument, fieldset, question, overlay);
    return fieldset;
  }

  if (question.type === 'open-text') {
    const stored = answers[question.id];
    fieldset.append(
      createOpenTextInput(ownerDocument, question, typeof stored === 'string' ? stored : ''),
    );
    return fieldset;
  }

  if (question.type === 'order') {
    fieldset.append(createSteps(ownerDocument, question, answers, readOnly));
    return fieldset;
  }

  if (question.type === 'matching') {
    fieldset.append(createMatches(ownerDocument, question, answers, readOnly));
    return fieldset;
  }

  const choices = ownerDocument.createElement('div');
  choices.className = 'choices';
  const stored = answers[question.id];
  for (const choice of question.choices) {
    choices.append(
      createChoiceLabel(ownerDocument, question, choice, isChoiceSelected(stored, choice.id)),
    );
  }

  fieldset.append(choices);
  return fieldset;
}
