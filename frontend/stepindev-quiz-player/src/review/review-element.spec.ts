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
        correctSequence: ['Шаг 1', 'Шаг 2'],
        wrongSequences: [{ sequence: ['Шаг 2', 'Шаг 1'], count: 4 }],
      },
    },
    {
      questionId: 'q-code',
      number: 6,
      prompt: codePrompt,
      type: 'single-choice',
      isDeleted: false,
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
  it('renders all five question types and keeps answers hidden by default', async () => {
    const restore = mockFetch(mixedReport);
    try {
      const element = mountReview();
      await waitFor(() => element.shadowRoot?.querySelector('h1')?.textContent === 'Контрольная');

      const root = element.shadowRoot!;
      expect(root.querySelector('.sample')?.textContent).toBe('По 10 завершённым попыткам');
      expect(root.querySelector('.counter')?.textContent).toBe('1 / 6');
      expect(root.querySelector('.is-correct')).toBeNull();
      expect(root.querySelector('.accepted')).toBeNull();
      expect(root.textContent).toContain('Выберите ответ');
      expect(root.textContent).toContain('Без ответа');

      click(root, 'Далее');
      expect(root.querySelector('.counter')?.textContent).toBe('2 / 6');
      expect(root.textContent).toContain('Отметьте верные');

      click(root, 'Далее');
      expect(root.textContent).toContain('Столица Франции?');
      expect(root.textContent).not.toContain('Верный ответ: Париж');
      click(root, 'Показать верный ответ');
      expect(root.textContent).toContain('Верный ответ: Париж');
      expect(root.querySelector('.accepted')).not.toBeNull();

      click(root, 'Далее');
      expect(root.textContent).toContain('Соотнесите');
      expect(root.textContent).toContain('6 верно · 3 неверно');
      click(root, 'Показать верный ответ');
      expect(root.textContent).toContain('A → 1');
      const matchingRows = [...root.querySelectorAll('.bar-row')];
      const easyTerm = matchingRows.find((row) => row.textContent?.includes('B → 2'));
      expect(easyTerm?.classList.contains('is-wrong')).toBe(false);
      expect(easyTerm?.classList.contains('is-correct')).toBe(true);
      click(root, 'Далее');
      expect(root.textContent).toContain('Расставьте шаги');
      expect(root.textContent).not.toContain('Верный порядок');
    } finally {
      restore();
    }
  });

  it('reuses syntax highlighting for a code-block prompt', async () => {
    const restore = mockFetch(mixedReport);
    try {
      const element = mountReview({ question: 'q-code' });
      await waitFor(() => element.shadowRoot?.querySelector('pre') instanceof HTMLPreElement);

      const pre = element.shadowRoot!.querySelector('pre');
      expect(pre?.classList.contains('has-line-numbers')).toBe(true);
      expect(pre?.textContent).toContain('print');
      expect(pre?.querySelector('.tok-keyword, .code-line-text')).not.toBeNull();
    } finally {
      restore();
    }
  });

  it('navigates with keyboard and resets reveal on the next question', async () => {
    const restore = mockFetch(mixedReport);
    try {
      const element = mountReview();
      await waitFor(() => element.shadowRoot?.querySelector('h1') instanceof HTMLHeadingElement);

      click(element.shadowRoot!, 'Показать верный ответ');
      expect(element.shadowRoot!.querySelector('.is-correct')).not.toBeNull();

      document.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }));
      expect(element.shadowRoot!.querySelector('.counter')?.textContent).toBe('2 / 6');
      expect(element.shadowRoot!.querySelector('.is-correct')).toBeNull();

      document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
      expect(element.shadowRoot!.textContent).toContain('Скрыть верный ответ');

      document.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowLeft', bubbles: true }));
      expect(element.shadowRoot!.querySelector('.counter')?.textContent).toBe('1 / 6');
    } finally {
      restore();
    }
  });

  it('sorts hardest questions first', async () => {
    const restore = mockFetch(mixedReport);
    try {
      const element = mountReview({ sort: 'hardest' });
      await waitFor(() => element.shadowRoot?.querySelector('.slide') instanceof HTMLElement);
      expect(element.shadowRoot!.textContent).toContain('Расставьте шаги');
      expect(element.shadowRoot!.querySelector('.counter')?.textContent).toBe('1 / 6');

      click(element.shadowRoot!, 'По порядку');
      const orderButton = [...element.shadowRoot!.querySelectorAll('button')].find(
        (item) => item.textContent === 'По порядку',
      );
      expect(orderButton?.getAttribute('aria-pressed')).toBe('true');
      expect(element.shadowRoot!.textContent).toContain('Расставьте шаги');
    } finally {
      restore();
    }
  });

  it('keeps the current question and reveal state on refresh', async () => {
    const restore = mockFetch(mixedReport);
    try {
      const element = mountReview();
      await waitFor(() => element.shadowRoot?.querySelector('.slide') instanceof HTMLElement);
      click(element.shadowRoot!, 'Далее');
      click(element.shadowRoot!, 'Далее');
      click(element.shadowRoot!, 'Далее');
      click(element.shadowRoot!, 'Далее');
      expect(element.shadowRoot!.textContent).toContain('Расставьте шаги');
      click(element.shadowRoot!, 'Показать верный ответ');
      expect(element.shadowRoot!.textContent).toContain('Верный порядок');

      click(element.shadowRoot!, 'Обновить');
      await waitFor(() => element.shadowRoot?.textContent?.includes('Расставьте шаги') === true);
      expect(element.shadowRoot!.querySelector('.counter')?.textContent).toBe('5 / 6');
      expect(element.shadowRoot!.textContent).toContain('Верный порядок');
    } finally {
      restore();
    }
  });

  it('keeps the current question when the sort attribute changes', async () => {
    const restore = mockFetch(mixedReport);
    try {
      const element = mountReview({ sort: 'hardest' });
      await waitFor(() => element.shadowRoot?.textContent?.includes('Расставьте шаги') === true);

      element.setAttribute('sort', '');
      expect(element.shadowRoot!.textContent).toContain('Расставьте шаги');
      const orderButton = [...element.shadowRoot!.querySelectorAll('button')].find(
        (item) => item.textContent === 'По порядку',
      );
      expect(orderButton?.getAttribute('aria-pressed')).toBe('true');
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
      expect(element.shadowRoot!.querySelector('.slide')).toBeNull();
      expect(element.shadowRoot!.querySelector('.sample')).toBeNull();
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

  it('groups matching wrong matches under the term on reveal', async () => {
    const restore = mockFetch(mixedReport);
    try {
      const element = mountReview({ question: 'q-match' });
      await waitFor(() => element.shadowRoot?.textContent?.includes('Соотнесите') === true);

      click(element.shadowRoot!, 'Показать верный ответ');
      const groups = [...element.shadowRoot!.querySelectorAll('.matching-group')];
      expect(groups).toHaveLength(2);
      const firstWrong = groups[0]?.querySelector('.bar-row.is-subrow');
      expect(firstWrong?.textContent).toContain('«2»');
      expect(groups[1]?.querySelector('.bar-row.is-subrow')).toBeNull();
    } finally {
      restore();
    }
  });

  it('keeps a single primary button in nav for reveal', async () => {
    const restore = mockFetch(mixedReport);
    try {
      const element = mountReview();
      await waitFor(() => element.shadowRoot?.querySelector('.nav') instanceof HTMLElement);

      const primary = [...element.shadowRoot!.querySelectorAll('.nav button.primary')];
      expect(primary).toHaveLength(1);
      expect(primary[0]?.textContent).toBe('Показать верный ответ');
      const next = [...element.shadowRoot!.querySelectorAll('.nav button')].find(
        (item) => item.textContent === 'Далее',
      );
      expect(next?.classList.contains('primary')).toBe(false);
    } finally {
      restore();
    }
  });

  it('ignores fullscreen rejection and toggles the label on fullscreenchange', async () => {
    const restore = mockFetch(mixedReport);
    try {
      const element = mountReview();
      await waitFor(() => element.shadowRoot?.querySelector('h1') instanceof HTMLHeadingElement);
      const doc = element.ownerDocument;
      const root = element.shadowRoot!;

      let requested = false;
      doc.documentElement.requestFullscreen = async () => {
        requested = true;
        throw new Error('denied');
      };
      click(root, 'Полный экран');
      await waitFor(() => requested);
      expect(
        [...root.querySelectorAll('button')].some((item) => item.textContent === 'Полный экран'),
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

      click(root, 'Полный экран');
      await waitFor(
        () =>
          [...root.querySelectorAll('button')].some(
            (item) => item.textContent === 'Выйти из полного экрана',
          ) === true,
      );

      click(root, 'Выйти из полного экрана');
      await waitFor(
        () =>
          [...root.querySelectorAll('button')].some(
            (item) => item.textContent === 'Полный экран',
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
      await waitFor(() => element.shadowRoot?.querySelector('h1') instanceof HTMLHeadingElement);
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

function click(root: ShadowRoot, label: string): void {
  const button = [...root.querySelectorAll('button')].find((item) => item.textContent === label);
  expect(button).toBeInstanceOf(HTMLButtonElement);
  (button as HTMLButtonElement).click();
}
