import { afterEach, describe, expect, it } from 'vitest';
import { REVIEW_TAG } from '../constants';
import { waitFor } from '../test/player-harness';
import { defineQuizReviewElement } from './review-element';
import type { ReviewQuestion, ReviewReport } from './review-types';

defineQuizReviewElement();

const codePrompt = 'Что выведет программа?\n\n```python\nx = 1\nprint(x)\n```';

const mixedReport: ReviewReport = {
  quizId: '11111111-1111-1111-1111-111111111111',
  title: 'Контрольная',
  submittedAttempts: 10,
  latestSubmittedAt: '2026-11-30T12:00:00Z',
  questions: [
    choiceQuestion('q-single', 1, 'Выберите ответ', 'single-choice'),
    choiceQuestion('q-multi', 2, 'Отметьте верные', 'multiple-choice'),
    {
      questionId: 'q-open',
      number: 3,
      prompt: 'Столица Франции?',
      type: 'open-text',
      isDeleted: false,
      seenCount: 10,
      answeredCount: 8,
      correctCount: 5,
      wrongCount: 3,
      skippedCount: 2,
      correctPercent: 50,
      openText: {
        acceptedAnswer: 'Париж',
        wrongAnswers: [{ text: 'Лион', count: 2 }],
        otherWrongCount: 1,
      },
    },
    {
      questionId: 'q-match',
      number: 4,
      prompt: 'Соотнесите',
      type: 'matching',
      isDeleted: false,
      seenCount: 10,
      answeredCount: 9,
      correctCount: 4,
      wrongCount: 5,
      skippedCount: 1,
      correctPercent: 40,
      matching: {
        terms: [
          {
            term: 'A',
            expectedMatch: '1',
            correctCount: 6,
            wrongCount: 3,
            wrongMatches: [{ text: '2', count: 3 }],
          },
          {
            term: 'B',
            expectedMatch: '2',
            correctCount: 9,
            wrongCount: 0,
            wrongMatches: [],
          },
        ],
      },
    },
    {
      questionId: 'q-order',
      number: 5,
      prompt: 'Расставьте шаги',
      type: 'order',
      isDeleted: false,
      seenCount: 10,
      answeredCount: 7,
      correctCount: 2,
      wrongCount: 5,
      skippedCount: 3,
      correctPercent: 20,
      order: {
        correctSequence: ['Вызовите `print()`', 'Проверьте вывод'],
        wrongSequences: [{ sequence: ['Проверьте вывод', 'Вызовите `print()`'], count: 4 }],
      },
    },
    {
      questionId: 'q-code',
      number: 6,
      prompt: codePrompt,
      type: 'single-choice',
      isDeleted: true,
      seenCount: 10,
      answeredCount: 10,
      correctCount: 9,
      wrongCount: 1,
      skippedCount: 0,
      correctPercent: 90,
      choices: [
        {
          choiceId: 'c-ok',
          text: 'hi',
          isCorrect: true,
          count: 9,
          percent: 90,
        },
      ],
    },
  ],
};

afterEach(() => {
  document.body.innerHTML = '';
});

describe('stepindev-quiz-review', () => {
  it('renders all five question types as a read-only Praktika card without bottom actions', async () => {
    const restore = mockFetch(mixedReport);
    try {
      const element = mountReview();
      await waitForPlayer(element, 'Выберите ответ');

      const bar = element.shadowRoot!;
      expect(bar.querySelector('.sample')?.textContent).toBe('По 10 завершённым попыткам');
      expect(bar.querySelector('.stats')?.textContent).toBe(
        'Верно 6 · Неверно 2 · Без ответа 2 · 60% верно',
      );

      const previous = barButton(bar, 'Назад');
      const next = barButton(bar, 'Далее');
      expect(previous.disabled).toBe(true);
      expect(next.disabled).toBe(false);
      expect(
        [...bar.querySelectorAll('button')].indexOf(previous) <
          [...bar.querySelectorAll('button')].indexOf(next),
      ).toBe(true);

      const player = playerRoot(element);
      expect((player.querySelector('.actions') as HTMLElement | null)?.hidden).toBe(true);
      expect(player.querySelector('.question')?.classList.contains('is-read-only')).toBe(true);
      expect((player.querySelector('fieldset') as HTMLFieldSetElement).disabled).toBe(true);
      expect(player.querySelector('input[type="radio"]')).not.toBeNull();

      const ok = player.querySelector('input[value="q-single-ok"]') as HTMLInputElement;
      ok.checked = true;
      ok.dispatchEvent(new Event('change', { bubbles: true }));
      click(bar, 'Верный ответ');
      click(bar, 'Верный ответ');
      expect((player.querySelector('input[value="q-single-ok"]') as HTMLInputElement).checked).toBe(
        false,
      );

      click(bar, 'Далее');
      expect(player.querySelector('input[type="checkbox"]')).not.toBeNull();
      expect(player.textContent).toContain('Отметьте верные');
      expect((player.querySelector('fieldset') as HTMLFieldSetElement).disabled).toBe(true);

      click(bar, 'Далее');
      expect(player.querySelector('input[type="text"]')).not.toBeNull();
      expect(player.textContent).toContain('Столица Франции?');
      expect((player.querySelector('fieldset') as HTMLFieldSetElement).disabled).toBe(true);

      click(bar, 'Далее');
      expect(player.querySelector('.match')).not.toBeNull();
      expect(player.textContent).toContain('Соотнесите');
      expect(player.querySelector('.match-meaning')?.hasAttribute('tabindex')).toBe(false);

      click(bar, 'Далее');
      expect(player.querySelector('.step')).not.toBeNull();
      expect(player.textContent).toContain('Расставьте шаги');
      expect(player.querySelector('.step')?.hasAttribute('tabindex')).toBe(false);
      expect(player.querySelector('.choice-text code, code')?.textContent).toBe('print()');
    } finally {
      restore();
    }
  });

  it('reuses syntax highlighting for a code-block prompt', async () => {
    const restore = mockFetch(mixedReport);
    try {
      const element = mountReview({ question: 'q-code' });
      await waitForPlayer(element, 'Что выведет программа?');

      const pre = playerRoot(element).querySelector('pre');
      expect(pre?.classList.contains('has-line-numbers')).toBe(true);
      expect(pre?.textContent).toContain('print');
      expect(pre?.querySelector('.tok-keyword, .code-line-text')).not.toBeNull();
    } finally {
      restore();
    }
  });

  it('keeps focus on Частая ошибка when toggling the overlay', async () => {
    const restore = mockFetch(mixedReport);
    try {
      const element = mountReview();
      await waitForPlayer(element, 'Выберите ответ');

      const button = barButton(element.shadowRoot!, 'Частая ошибка');
      button.focus();
      expect(element.shadowRoot!.activeElement).toBe(button);
      button.click();
      expect(element.shadowRoot!.activeElement).toBe(button);
      expect(button.getAttribute('aria-pressed')).toBe('true');
      button.click();
      expect(element.shadowRoot!.activeElement).toBe(button);
      expect(button.getAttribute('aria-pressed')).toBe('false');
    } finally {
      restore();
    }
  });

  it('highlights only the most frequent wrong choice and disables Частая ошибка when none exists', async () => {
    const restore = mockFetch(mixedReport);
    try {
      const element = mountReview();
      await waitForPlayer(element, 'Выберите ответ');

      click(element.shadowRoot!, 'Частая ошибка');
      const wrong = playerRoot(element).querySelectorAll('.is-review-wrong');
      expect(wrong).toHaveLength(1);
      expect(wrong[0]?.textContent).toContain('Неверный');
      expect(wrong[0]?.textContent).toContain('2 из 10');
      expect(
        playerRoot(element)
          .querySelector('input[value="q-single-rare"]')
          ?.closest('label')
          ?.classList.contains('is-review-wrong'),
      ).toBe(false);
      expect(
        (playerRoot(element).querySelector('button.submit') as HTMLButtonElement).disabled,
      ).toBe(true);

      click(element.shadowRoot!, 'Далее');
      click(element.shadowRoot!, 'Частая ошибка');
      expect(playerRoot(element).querySelectorAll('.is-review-wrong')).toHaveLength(1);

      click(element.shadowRoot!, 'Далее');
      click(element.shadowRoot!, 'Далее');
      click(element.shadowRoot!, 'Далее');
      click(element.shadowRoot!, 'Далее');
      await waitForPlayer(element, 'Что выведет программа?');
      const frequent = [...element.shadowRoot!.querySelectorAll('button')].find(
        (item) => item.textContent === 'Частая ошибка',
      ) as HTMLButtonElement;
      expect(frequent.disabled).toBe(true);
      expect(element.shadowRoot!.textContent).toContain('Удалённый вопрос');
    } finally {
      restore();
    }
  });

  it('toggles open-text, order, and matching overlays and restores the read-only view', async () => {
    const restore = mockFetch(mixedReport);
    try {
      const element = mountReview({ question: 'q-open' });
      await waitForPlayer(element, 'Столица Франции?');

      click(element.shadowRoot!, 'Частая ошибка');
      expect(
        (playerRoot(element).querySelector('input[type="text"]') as HTMLInputElement).value,
      ).toBe('Лион');
      expect(playerRoot(element).querySelector('.review-caption')?.textContent).toBe(
        'Частая ошибка · 2 из 10',
      );
      expect(playerRoot(element).querySelector('.is-review-wrong')).not.toBeNull();

      click(element.shadowRoot!, 'Частая ошибка');
      expect(
        (playerRoot(element).querySelector('input[type="text"]') as HTMLInputElement).value,
      ).toBe('');
      expect(playerRoot(element).querySelector('.review-caption')).toBeNull();
      expect(
        playerRoot(element).querySelector('.question')?.classList.contains('is-read-only'),
      ).toBe(true);
      expect((playerRoot(element).querySelector('fieldset') as HTMLFieldSetElement).disabled).toBe(
        true,
      );

      click(element.shadowRoot!, 'Верный ответ');
      expect(
        (playerRoot(element).querySelector('input[type="text"]') as HTMLInputElement).value,
      ).toBe('Париж');
      expect(playerRoot(element).querySelector('.is-review-correct')).not.toBeNull();

      click(element.shadowRoot!, 'Далее');
      click(element.shadowRoot!, 'Частая ошибка');
      const wrongCards = [
        ...playerRoot(element).querySelectorAll('.match-meaning.is-review-wrong'),
      ];
      expect(wrongCards).toHaveLength(1);
      expect(wrongCards[0]?.textContent).toContain('2');
      expect(wrongCards[0]?.querySelector('.review-pill')?.textContent).toBe('3 из 10');
      expect(playerRoot(element).querySelectorAll('.match-slot .match-meaning')).toHaveLength(1);
      expect((playerRoot(element).querySelector('.match-pool') as HTMLElement | null)?.hidden).toBe(
        true,
      );

      click(element.shadowRoot!, 'Верный ответ');
      expect(playerRoot(element).querySelectorAll('.match-meaning.is-review-correct')).toHaveLength(
        2,
      );
      expect(playerRoot(element).querySelector('.is-review-wrong')).toBeNull();

      click(element.shadowRoot!, 'Далее');
      click(element.shadowRoot!, 'Частая ошибка');
      const steps = [...playerRoot(element).querySelectorAll('.step.is-review-wrong')];
      expect(steps).toHaveLength(2);
      expect(playerRoot(element).querySelector('.review-caption')?.textContent).toBe(
        'Частая ошибка · 4 из 10',
      );
      expect(playerRoot(element).querySelector('.step code')?.textContent).toBe('print()');
      expect(playerRoot(element).textContent).not.toContain('`print()`');

      click(element.shadowRoot!, 'Верный ответ');
      expect(playerRoot(element).querySelectorAll('.step.is-review-correct')).toHaveLength(2);
      expect(playerRoot(element).querySelector('.review-caption')).toBeNull();
    } finally {
      restore();
    }
  });

  it('navigates with the teacher bar and keyboard without hijacking widgets', async () => {
    const restore = mockFetch(mixedReport);
    try {
      const element = mountReview();
      await waitForPlayer(element, 'Выберите ответ');

      document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
      expect(
        [...element.shadowRoot!.querySelectorAll('button')]
          .find((item) => item.textContent === 'Верный ответ')
          ?.getAttribute('aria-pressed'),
      ).toBe('true');
      expect(playerRoot(element).querySelector('.is-review-correct')).not.toBeNull();

      document.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }));
      expect(playerRoot(element).textContent).toContain('Отметьте верные');
      expect(playerRoot(element).querySelector('.is-review-correct')).toBeNull();

      document.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowLeft', bubbles: true }));
      expect(playerRoot(element).textContent).toContain('Выберите ответ');

      click(element.shadowRoot!, 'Далее');
      click(element.shadowRoot!, 'Далее');
      await waitForPlayer(element, 'Столица Франции?');
      const typed = playerRoot(element).querySelector('input[type="text"]') as HTMLInputElement;
      typed.focus();
      typed.dispatchEvent(
        new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true, composed: true }),
      );
      expect(playerRoot(element).textContent).toContain('Столица Франции?');

      click(element.shadowRoot!, 'Далее');
      click(element.shadowRoot!, 'Далее');
      await waitForPlayer(element, 'Расставьте шаги');
      const step = playerRoot(element).querySelector('.step') as HTMLElement;
      step.focus();
      step.dispatchEvent(
        new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true, composed: true }),
      );
      expect(playerRoot(element).textContent).toContain('Расставьте шаги');

      document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
      expect(playerRoot(element).querySelector('.is-review-correct')).not.toBeNull();
      document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      expect(playerRoot(element).querySelector('.is-review-correct')).toBeNull();

      click(element.shadowRoot!, 'Верный ответ');
      expect(playerRoot(element).querySelector('.is-review-correct')).not.toBeNull();
      click(element.shadowRoot!, 'Назад');
      expect(playerRoot(element).textContent).toContain('Соотнесите');
      expect(playerRoot(element).querySelector('.is-review-correct')).toBeNull();
    } finally {
      restore();
    }
  });

  it('sorts hardest questions first and keeps the current question', async () => {
    const restore = mockFetch(mixedReport);
    try {
      const element = mountReview({ sort: 'hardest' });
      await waitForPlayer(element, 'Расставьте шаги');
      expect(element.shadowRoot!.textContent).toContain('№5 в тесте');

      const select = element.shadowRoot!.querySelector('select') as HTMLSelectElement;
      expect(select.value).toBe('hardest');
      select.value = 'order';
      select.dispatchEvent(new Event('change', { bubbles: true }));
      await waitForPlayer(element, 'Расставьте шаги');
      expect((element.shadowRoot!.querySelector('select') as HTMLSelectElement).value).toBe(
        'order',
      );
      expect(element.shadowRoot!.textContent).not.toContain('№5 в тесте');
    } finally {
      restore();
    }
  });

  it('keeps the current question and overlay on refresh', async () => {
    const restore = mockFetch(mixedReport);
    try {
      const element = mountReview({ question: 'q-order' });
      await waitForPlayer(element, 'Расставьте шаги');
      click(element.shadowRoot!, 'Верный ответ');
      expect(playerRoot(element).querySelectorAll('.step.is-review-correct')).toHaveLength(2);

      clickLabel(element.shadowRoot!, 'Обновить');
      await waitForPlayer(element, 'Расставьте шаги');
      expect(playerRoot(element).querySelectorAll('.step.is-review-correct')).toHaveLength(2);
      expect(
        [...element.shadowRoot!.querySelectorAll('button')]
          .find((item) => item.textContent === 'Верный ответ')
          ?.getAttribute('aria-pressed'),
      ).toBe('true');
    } finally {
      restore();
    }
  });

  it('keeps the current question when the sort attribute changes', async () => {
    const restore = mockFetch(mixedReport);
    try {
      const element = mountReview({ sort: 'hardest' });
      await waitForPlayer(element, 'Расставьте шаги');

      element.setAttribute('sort', '');
      await waitForPlayer(element, 'Расставьте шаги');
      expect((element.shadowRoot!.querySelector('select') as HTMLSelectElement).value).toBe(
        'order',
      );
    } finally {
      restore();
    }
  });

  it('shows the empty state when submittedAttempts is 0 even if questions exist', async () => {
    const restore = mockFetch({ ...mixedReport, submittedAttempts: 0 });
    try {
      const element = mountReview();
      await waitFor(() => element.shadowRoot?.querySelector('.empty') instanceof HTMLElement);
      expect(element.shadowRoot!.textContent).toContain('Пока нет завершённых попыток.');
      expect(element.shadowRoot!.querySelector('.review-player-host')?.hasAttribute('hidden')).toBe(
        true,
      );
      expect(barButton(element.shadowRoot!, 'Частая ошибка').disabled).toBe(true);
      expect(barButton(element.shadowRoot!, 'Назад').disabled).toBe(true);
      expect(barButton(element.shadowRoot!, 'Далее').disabled).toBe(true);
      expect(
        [...element.shadowRoot!.querySelectorAll('button')]
          .find((item) => item.getAttribute('aria-label') === 'Обновить')
          ?.hasAttribute('disabled'),
      ).toBe(false);
    } finally {
      restore();
    }
  });

  it.each([
    [1, 'По 1 завершённой попытке'],
    [2, 'По 2 завершённым попыткам'],
    [11, 'По 11 завершённым попыткам'],
    [21, 'По 21 завершённой попытке'],
  ] as const)('uses dative Russian pluralization for %s attempts', async (count, expected) => {
    const restore = mockFetch({ ...mixedReport, submittedAttempts: count });
    try {
      const element = mountReview();
      await waitFor(() => element.shadowRoot?.querySelector('.sample')?.textContent === expected);
      expect(element.shadowRoot!.querySelector('.sample')?.textContent).toBe(expected);
    } finally {
      restore();
    }
  });

  it('disables teacher-bar Далее on the last question and Назад on the first', async () => {
    const restore = mockFetch(mixedReport);
    try {
      const element = mountReview({ question: 'q-code' });
      await waitForPlayer(element, 'Что выведет программа?');
      expect(barButton(element.shadowRoot!, 'Далее').disabled).toBe(true);
      expect(barButton(element.shadowRoot!, 'Назад').disabled).toBe(false);

      click(element.shadowRoot!, 'Назад');
      await waitForPlayer(element, 'Расставьте шаги');
      expect(barButton(element.shadowRoot!, 'Назад').disabled).toBe(false);

      const first = mountReview();
      await waitForPlayer(first, 'Выберите ответ');
      expect(barButton(first.shadowRoot!, 'Назад').disabled).toBe(true);
      expect(barButton(first.shadowRoot!, 'Далее').disabled).toBe(false);
    } finally {
      restore();
    }
  });

  it('ignores fullscreen rejection and toggles the label on fullscreenchange', async () => {
    const restore = mockFetch(mixedReport);
    try {
      const element = mountReview();
      await waitForPlayer(element, 'Выберите ответ');
      const doc = element.ownerDocument;
      const root = element.shadowRoot!;

      let requested = false;
      doc.documentElement.requestFullscreen = async () => {
        requested = true;
        throw new Error('denied');
      };
      clickLabel(root, 'Полный экран');
      await waitFor(() => requested);
      expect(
        [...root.querySelectorAll('button')].some(
          (item) => item.getAttribute('aria-label') === 'Полный экран',
        ),
      ).toBe(true);

      let fullscreen: Element | null = null;
      Object.defineProperty(doc, 'fullscreenElement', {
        configurable: true,
        get: () => fullscreen,
      });
      doc.documentElement.requestFullscreen = async () => {
        fullscreen = doc.documentElement;
        doc.dispatchEvent(new Event('fullscreenchange'));
      };
      doc.exitFullscreen = async () => {
        fullscreen = null;
        doc.dispatchEvent(new Event('fullscreenchange'));
      };

      clickLabel(root, 'Полный экран');
      await waitFor(
        () =>
          [...root.querySelectorAll('button')].some(
            (item) => item.getAttribute('aria-label') === 'Выйти из полного экрана',
          ) === true,
      );

      clickLabel(root, 'Выйти из полного экрана');
      await waitFor(
        () =>
          [...root.querySelectorAll('button')].some(
            (item) => item.getAttribute('aria-label') === 'Полный экран',
          ) === true,
      );
    } finally {
      restore();
    }
  });

  it('sends the review token when fetching the report', async () => {
    let header = '';
    const restore = mockFetch(mixedReport, (headers) => {
      header = headers.get('X-Review-Token') ?? '';
    });
    try {
      const element = mountReview({ token: 'secret-token' });
      await waitForPlayer(element, 'Выберите ответ');
      expect(header).toBe('secret-token');
    } finally {
      restore();
    }
  });
});

function choiceQuestion(
  id: string,
  number: number,
  prompt: string,
  type: 'single-choice' | 'multiple-choice',
): ReviewQuestion {
  return {
    questionId: id,
    number,
    prompt,
    type,
    isDeleted: false,
    seenCount: 10,
    answeredCount: 8,
    correctCount: 6,
    wrongCount: 2,
    skippedCount: 2,
    correctPercent: 60,
    choices: [
      {
        choiceId: `${id}-ok`,
        text: 'Верный',
        isCorrect: true,
        count: 6,
        percent: 60,
      },
      {
        choiceId: `${id}-no`,
        text: 'Неверный',
        isCorrect: false,
        count: 2,
        percent: 20,
      },
      {
        choiceId: `${id}-rare`,
        text: 'Редкий',
        isCorrect: false,
        count: 1,
        percent: 10,
      },
    ],
  };
}

function mountReview(options?: { question?: string; sort?: string; token?: string }): HTMLElement {
  const element = document.createElement(REVIEW_TAG);
  element.setAttribute('src', '/api/review/quizzes/11111111-1111-1111-1111-111111111111');
  element.setAttribute('token', options?.token ?? 'token');
  if (options?.question) {
    element.setAttribute('question', options.question);
  }

  if (options?.sort) {
    element.setAttribute('sort', options.sort);
  }

  document.body.append(element);
  return element;
}

function mockFetch(report: ReviewReport, onRequest?: (headers: Headers) => void): () => void {
  const original = globalThis.fetch;
  globalThis.fetch = async (_input, init) => {
    onRequest?.(new Headers(init?.headers));
    return new Response(JSON.stringify(report), {
      status: 200,
      headers: { 'Content-Type': 'application/json' },
    });
  };

  return () => {
    globalThis.fetch = original;
  };
}

function playerRoot(element: HTMLElement): ShadowRoot {
  const host = element.shadowRoot?.querySelector('.review-player-host');
  if (!(host instanceof HTMLElement) || !host.shadowRoot) {
    throw new Error('Expected inner player host.');
  }

  return host.shadowRoot;
}

async function waitForPlayer(element: HTMLElement, text: string): Promise<void> {
  await waitFor(() => {
    const host = element.shadowRoot?.querySelector('.review-player-host');
    return host instanceof HTMLElement && host.shadowRoot?.textContent?.includes(text) === true;
  });
}

function click(root: ShadowRoot, label: string): void {
  const button = [...root.querySelectorAll('button')].find((item) => item.textContent === label);
  expect(button).toBeInstanceOf(HTMLButtonElement);
  (button as HTMLButtonElement).click();
}

function clickLabel(root: ShadowRoot, label: string): void {
  const button = [...root.querySelectorAll('button')].find(
    (item) => item.getAttribute('aria-label') === label,
  );
  expect(button).toBeInstanceOf(HTMLButtonElement);
  (button as HTMLButtonElement).click();
}

function barButton(root: ShadowRoot, label: string): HTMLButtonElement {
  const button = [...root.querySelectorAll('button')].find((item) => item.textContent === label);
  expect(button).toBeInstanceOf(HTMLButtonElement);
  return button as HTMLButtonElement;
}
