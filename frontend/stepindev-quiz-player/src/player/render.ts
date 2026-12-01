import { answerTextMaxLength } from '../attempt-limits';
import type { Question, TestDocument } from '../document';
import {
  type AnswerMap,
  fieldName,
  formatGradeStatus,
  type GradeResult,
  handleSubmit,
  isChoiceSelected,
  mergeVisibleAnswer,
  parseGradeResult,
  toSubmission,
} from './answers';
import { clearFocusLossStorage, createFocusLossTracker } from './focus-loss';
import { gradeLocally } from './grade-local';
import { createMatches } from './match-question';
import { identityPresentation, type Presentation, presentQuestions } from './order';
import playerStyles from './player.css';
import promptStyles from './prompt.css';
import { appendChoiceText, createPrompt } from './prompt-dom';
import type { ReviewOverlay } from './review-overlay';
import { createSteps } from './step-reorder';

const playerSheet = promptStyles + playerStyles;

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
  onBeforeSubmit?: (() => void) | null;
  onFocusLoss?: ((count: number) => void) | null;
  fullName?: string | null;
  startedAt?: number | null;
  readOnly?: boolean;
  hideActions?: boolean;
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
    hideActions = false,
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
  let confirmOverlay: HTMLElement | null = null;
  let timerId: ReturnType<typeof setInterval> | null = null;
  const practiceMarks = new Map<string, boolean>();
  let checking = false;
  let currentOverlay: ReviewOverlay | null = null;
  const focusLoss =
    practice || submitted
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
  if (hideActions) {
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
    const isCorrect = practiceMarks.get(question.id);
    if (isCorrect === undefined) {
      practiceMark.hidden = true;
      practiceMark.textContent = '';
      practiceMark.classList.remove('is-correct', 'is-wrong');
      return;
    }

    practiceMark.hidden = false;
    practiceMark.textContent = isCorrect ? 'Верно' : 'Неверно';
    practiceMark.classList.toggle('is-correct', isCorrect);
    practiceMark.classList.toggle('is-wrong', !isCorrect);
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
    questionHost.classList.toggle('is-review-overlay', currentOverlay !== null);
    questionHost.classList.toggle('is-read-only', readOnly);
    const fieldset = questionHost.querySelector('fieldset');
    if (fieldset instanceof HTMLFieldSetElement) {
      fieldset.disabled = locked || readOnly || currentOverlay !== null;
    }

    if (currentOverlay !== null) {
      submit.disabled = true;
      practiceMark.hidden = true;
      practiceMark.textContent = '';
      practiceMark.classList.remove('is-correct', 'is-wrong');
      hidePracticeStatus();
      return;
    }

    submit.disabled = checking || submitted;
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
    if (!confirmOverlay) {
      return;
    }

    confirmOverlay.remove();
    confirmOverlay = null;
    confirmOpen = false;
    setBackgroundInert(false);
    if (restoreFocus && !submitted && !locked) {
      submit.focus();
    }
  };

  const runSubmit = (): void => {
    if (submitted) {
      return;
    }

    persist();
    onBeforeSubmit?.();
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
    );
  };

  const openConfirm = (): void => {
    if (submitted || locked || confirmOpen) {
      return;
    }

    persist();
    confirmOpen = true;

    const overlay = root.ownerDocument.createElement('div');
    overlay.className = 'confirm-overlay';
    overlay.setAttribute('role', 'dialog');
    overlay.setAttribute('aria-modal', 'true');
    overlay.setAttribute('aria-labelledby', 'stepindev-confirm-title');

    const dialog = root.ownerDocument.createElement('div');
    dialog.className = 'confirm-dialog';

    const title = root.ownerDocument.createElement('p');
    title.className = 'confirm-title';
    title.id = 'stepindev-confirm-title';
    title.textContent = 'Закончить тест?';

    const message = root.ownerDocument.createElement('p');
    message.className = 'confirm-message';
    if (forwardOnly) {
      const remaining = questions.length - currentIndex - 1;
      message.textContent =
        remaining > 0
          ? `Вопросов впереди: ${remaining} — они останутся без ответа.`
          : 'Тест будет завершён.';
    } else {
      message.textContent = 'После отправки изменить ответы нельзя.';
    }

    const count = root.ownerDocument.createElement('p');
    count.className = 'confirm-count';
    count.textContent = `Отвечено ${Object.keys(currentAnswers).length} из ${questions.length}.`;

    const confirmActions = root.ownerDocument.createElement('div');
    confirmActions.className = 'confirm-actions';

    const cancel = root.ownerDocument.createElement('button');
    cancel.type = 'button';
    cancel.className = 'confirm-cancel';
    cancel.textContent = 'Отменить';

    const confirm = root.ownerDocument.createElement('button');
    confirm.type = 'button';
    confirm.className = 'confirm-ok';
    confirm.textContent = 'Закончить тест';

    cancel.addEventListener('click', () => {
      closeConfirm(true);
    });
    confirm.addEventListener('click', () => {
      closeConfirm(false);
      runSubmit();
    });

    confirmActions.append(cancel, confirm);
    dialog.append(title, message, count, confirmActions);
    overlay.append(dialog);
    setBackgroundInert(true);
    wrapper.append(overlay);
    confirmOverlay = overlay;
    confirm.focus();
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
      practiceMarks.set(checkedQuestionId, grade.isCorrect);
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
      if (submitUrl) {
        const response = await fetch(submitUrl, {
          method: 'POST',
          credentials: 'same-origin',
          headers: {
            Accept: 'application/json',
            'Content-Type': 'application/json',
          },
          body: JSON.stringify(toSubmission(document, currentAnswers, null, null, 0)),
        });
        if (!response.ok) {
          let detail = `Не удалось проверить ответы (${response.status}).`;
          try {
            const body = (await response.json()) as { error?: unknown };
            if (typeof body.error === 'string' && body.error.length > 0) {
              detail = body.error;
            }
          } catch {
            // Keep the status-code fallback when the body is not JSON.
          }

          throw new Error(detail);
        }

        applyPracticeGrade(parseGradeResult(await response.json()), checkedQuestionId);
        return;
      }

      if (document.answerKey) {
        applyPracticeGrade(gradeLocally(document, currentAnswers), checkedQuestionId);
        return;
      }

      showPracticeStatusOnQuestion(
        checkedQuestionId,
        `На этом устройстве записано ${Object.keys(currentAnswers).length} из ${document.questions.length} ответов. ` +
          'Этот режим не отправляет результаты в StepInDev Quiz.',
      );
    } catch (error) {
      const message =
        error instanceof Error && error.message.length > 0
          ? error.message
          : 'Не удалось проверить ответы.';
      if (questions[currentIndex]?.id === checkedQuestionId) {
        status.classList.add('error');
        status.hidden = false;
        status.textContent = message;
      } else {
        hidePracticeStatus();
      }
    } finally {
      checking = false;
      submit.disabled = submitted || currentOverlay !== null;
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
    img.alt = '';
    img.decoding = 'async';
    fieldset.append(img);
  }

  if (overlay) {
    appendOverlayBody(ownerDocument, fieldset, question, overlay);
    return fieldset;
  }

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

function appendOverlayBody(
  ownerDocument: globalThis.Document,
  fieldset: HTMLFieldSetElement,
  question: Question,
  overlay: ReviewOverlay,
): void {
  if (question.type === 'open-text' && overlay.variant === 'text') {
    const input = ownerDocument.createElement('input');
    input.type = 'text';
    input.name = fieldName(question);
    input.autocomplete = 'off';
    input.maxLength = answerTextMaxLength;
    input.value = overlay.text;
    input.classList.add(overlay.kind === 'wrong' ? 'is-review-wrong' : 'is-review-correct');
    fieldset.append(input);
    if (overlay.kind === 'wrong') {
      fieldset.append(reviewCaption(ownerDocument, overlay.caption));
    }
    return;
  }

  if (question.type === 'order' && overlay.variant === 'order') {
    const list = ownerDocument.createElement('div');
    list.className = 'steps';
    list.setAttribute('role', 'list');
    const tone = overlay.kind === 'wrong' ? 'is-review-wrong' : 'is-review-correct';
    for (const text of overlay.sequence) {
      const row = ownerDocument.createElement('div');
      row.className = `step ${tone}`;
      row.setAttribute('role', 'listitem');
      const rail = ownerDocument.createElement('div');
      rail.className = 'step-rail';
      const grip = ownerDocument.createElement('span');
      grip.className = 'step-grip';
      grip.setAttribute('aria-hidden', 'true');
      grip.textContent = '⠿';
      rail.append(grip);
      row.append(rail);
      appendChoiceText(ownerDocument, row, text);
      list.append(row);
    }

    fieldset.append(list);
    if (overlay.kind === 'wrong') {
      fieldset.append(reviewCaption(ownerDocument, overlay.caption));
    }
    return;
  }

  if (question.type === 'matching' && overlay.variant === 'matching') {
    const list = ownerDocument.createElement('div');
    list.className = 'matches';
    list.setAttribute('role', 'group');
    for (const [index, term] of question.terms.entries()) {
      const row = ownerDocument.createElement('div');
      row.className = 'match';
      const termText = ownerDocument.createElement('span');
      termText.className = 'match-term';
      termText.textContent = term;
      const slot = ownerDocument.createElement('div');
      slot.className = 'match-slot';
      if (overlay.kind === 'wrong') {
        const match = overlay.termMatches[index];
        if (match) {
          slot.append(
            reviewMatchCard(ownerDocument, match.text, 'is-review-wrong', String(match.count)),
          );
        }
      } else {
        const text = overlay.matches[index];
        if (text) {
          slot.append(reviewMatchCard(ownerDocument, text, 'is-review-correct'));
        }
      }

      row.append(termText, slot);
      list.append(row);
    }

    const pool = ownerDocument.createElement('div');
    pool.className = 'match-pool';
    pool.hidden = true;
    list.append(pool);
    fieldset.append(list);
    return;
  }

  if (
    (question.type === 'single-choice' || question.type === 'multiple-choice') &&
    overlay.variant === 'choice'
  ) {
    const choices = ownerDocument.createElement('div');
    choices.className = 'choices';
    for (const choice of question.choices) {
      const label = ownerDocument.createElement('label');
      const input = ownerDocument.createElement('input');
      input.type = question.type === 'multiple-choice' ? 'checkbox' : 'radio';
      input.name = fieldName(question);
      input.value = choice.id;
      input.checked =
        overlay.kind === 'wrong'
          ? choice.id === overlay.choiceId
          : overlay.choiceIds.includes(choice.id);
      label.append(input);
      appendChoiceText(ownerDocument, label, choice.text);
      if (overlay.kind === 'wrong' && choice.id === overlay.choiceId) {
        label.classList.add('is-review-wrong');
        label.append(reviewPill(ownerDocument, overlay.badge));
      } else if (overlay.kind === 'correct' && overlay.choiceIds.includes(choice.id)) {
        label.classList.add('is-review-correct');
      }

      choices.append(label);
    }

    fieldset.append(choices);
  }
}

function reviewPill(ownerDocument: globalThis.Document, text: string): HTMLElement {
  const pill = ownerDocument.createElement('span');
  pill.className = 'review-pill';
  pill.textContent = text;
  return pill;
}

function reviewCaption(ownerDocument: globalThis.Document, text: string): HTMLElement {
  const caption = ownerDocument.createElement('p');
  caption.className = 'review-caption';
  caption.textContent = text;
  return caption;
}

function reviewMatchCard(
  ownerDocument: globalThis.Document,
  text: string,
  tone: 'is-review-wrong' | 'is-review-correct',
  count?: string,
): HTMLElement {
  const card = ownerDocument.createElement('div');
  card.className = `match-meaning ${tone}`;
  appendChoiceText(ownerDocument, card, text);
  if (count) {
    card.append(reviewPill(ownerDocument, count));
  }

  return card;
}
