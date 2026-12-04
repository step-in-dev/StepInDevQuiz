import { afterEach, describe, expect, it } from 'vitest';
import practiceJson from '../../fixtures/sample-practice-document.json';
import { PLAYER_TAG } from '../constants';
import { parseTestDocument } from '../document';
import { clearPlayerDom, seedOrder, waitFor } from '../test/player-harness';
import { submittedStorageKey } from './order';
import { definePlayerElement } from './player-element';

definePlayerElement();

const practice = parseTestDocument(practiceJson);
const firstPracticeQuestionId = practice.questions[0]!.id;
const secondPracticeQuestionId = practice.questions[1]!.id;
const realFetch = globalThis.fetch;
const practiceSrc = '/api/quizzes/sample-practice';
const practiceSubmitUrl = `${practiceSrc}/submit`;

describe('practice mode player', () => {
  afterEach(() => {
    clearPlayerDom();
    globalThis.fetch = realFetch;
  });

  it('shows Проверить without a confirmation dialog and grades over HTTP', async () => {
    const player = await mountPracticePlayer();

    const submit = player.shadowRoot!.querySelector('button.submit') as HTMLButtonElement;
    expect(submit.textContent).toBe('Проверить');

    selectChoice(player, 'b');
    submit.click();
    await waitFor(() => {
      const status = player.shadowRoot?.querySelector('.status');
      return (
        status instanceof HTMLParagraphElement &&
        !status.hidden &&
        /Результат/.test(status.textContent ?? '')
      );
    });

    expect(player.shadowRoot?.querySelector('.confirm-overlay')).toBeNull();
    expect(player.shadowRoot?.querySelector('.question')).not.toBeNull();
    expect(player.shadowRoot?.querySelector('.practice-mark')?.textContent).toBe('Верно');
  });

  it('clears the mark when the answer changes and allows another check', async () => {
    const player = await mountPracticePlayer();

    const submit = player.shadowRoot!.querySelector('button.submit') as HTMLButtonElement;
    selectChoice(player, 'a');
    submit.click();
    await waitFor(
      () => player.shadowRoot?.querySelector('.practice-mark')?.textContent === 'Неверно',
    );

    selectChoice(player, 'b');
    await waitFor(() => {
      const mark = player.shadowRoot?.querySelector(
        '.practice-mark',
      ) as HTMLParagraphElement | null;
      return mark?.hidden === true;
    });

    submit.click();
    await waitFor(
      () => player.shadowRoot?.querySelector('.practice-mark')?.textContent === 'Верно',
    );
  });

  it('can check answers more than once without writing submitted storage', async () => {
    const player = await mountPracticePlayer();

    const submit = player.shadowRoot!.querySelector('button.submit') as HTMLButtonElement;
    submit.click();
    await waitFor(() => {
      const status = player.shadowRoot?.querySelector('.status');
      return status instanceof HTMLParagraphElement && !status.hidden;
    });
    expect(sessionStorage.getItem(submittedStorageKey(practice))).toBeNull();

    submit.click();
    await waitFor(() => {
      const status = player.shadowRoot?.querySelector('.status');
      return (
        status instanceof HTMLParagraphElement && /Результат|Верно/.test(status.textContent ?? '')
      );
    });
    expect(sessionStorage.getItem(submittedStorageKey(practice))).toBeNull();
    expect(player.shadowRoot?.querySelector('.question')).not.toBeNull();
  });

  it('marks only the current question and hides status after navigation', async () => {
    const player = await mountPracticePlayer();

    selectChoice(player, 'a');
    const submit = player.shadowRoot!.querySelector('button.submit') as HTMLButtonElement;
    submit.click();
    await waitFor(() => practiceMarkText(player) === 'Неверно');
    await waitFor(() => {
      const status = practiceStatus(player);
      return status !== null && !status.hidden && /Результат/.test(status.textContent ?? '');
    });

    (player.shadowRoot!.querySelector('.next') as HTMLButtonElement).click();
    await waitFor(() => {
      const mark = practiceMark(player);
      const status = practiceStatus(player);
      return mark?.hidden === true && status?.hidden === true;
    });

    (player.shadowRoot!.querySelector('.previous') as HTMLButtonElement).click();
    await waitFor(() => practiceMarkText(player) === 'Неверно');
    expect(practiceStatus(player)?.hidden).toBe(true);
  });

  it('clears only the edited question mark and keeps other marks', async () => {
    const player = await mountPracticePlayer();

    const submit = player.shadowRoot!.querySelector('button.submit') as HTMLButtonElement;
    selectChoice(player, 'b');
    submit.click();
    await waitFor(() => practiceMarkText(player) === 'Верно');

    (player.shadowRoot!.querySelector('.next') as HTMLButtonElement).click();
    await waitFor(() => practiceMark(player)?.hidden === true);

    selectChoice(player, 'b');
    submit.click();
    await waitFor(() => practiceMarkText(player) === 'Верно');

    selectChoice(player, 'a');
    await waitFor(() => {
      const mark = practiceMark(player);
      const status = practiceStatus(player);
      return mark?.hidden === true && status?.hidden === true;
    });

    (player.shadowRoot!.querySelector('.previous') as HTMLButtonElement).click();
    await waitFor(() => practiceMarkText(player) === 'Верно');
    expect(practiceStatus(player)?.hidden).toBe(true);
  });

  it('applies a delayed online grade to the checked question after navigation', async () => {
    seedOrder(practice);
    let resolveSubmit: ((response: Response) => void) | null = null;
    const submitResponse = new Promise<Response>((resolve) => {
      resolveSubmit = resolve;
    });

    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (init?.method === 'POST') {
        expect(url).toBe(practiceSubmitUrl);
        return submitResponse;
      }

      expect(url).toBe(practiceSrc);
      return jsonResponse(practice);
    };

    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', practiceSrc);
    document.body.append(player);
    await waitFor(
      () => player.shadowRoot?.querySelector('button.submit') instanceof HTMLButtonElement,
    );

    selectChoice(player, 'b');
    (player.shadowRoot!.querySelector('button.submit') as HTMLButtonElement).click();
    await waitFor(() => practiceStatus(player)?.textContent === 'Проверка…');

    (player.shadowRoot!.querySelector('.next') as HTMLButtonElement).click();
    await waitFor(() => {
      const mark = practiceMark(player);
      const status = practiceStatus(player);
      return mark?.hidden === true && status?.hidden === true;
    });

    resolveSubmit!(
      jsonResponse({
        correct: 1,
        total: 2,
        questions: [
          { questionId: firstPracticeQuestionId, isCorrect: true },
          { questionId: secondPracticeQuestionId, isCorrect: false },
        ],
      }),
    );

    const submit = player.shadowRoot!.querySelector('button.submit') as HTMLButtonElement;
    await waitFor(() => !submit.disabled);
    expect(practiceMark(player)?.hidden).toBe(true);
    expect(practiceStatus(player)?.hidden).toBe(true);

    (player.shadowRoot!.querySelector('.previous') as HTMLButtonElement).click();
    await waitFor(() => practiceMarkText(player) === 'Верно');
    expect(practiceStatus(player)?.hidden).toBe(true);
  });

  it('clears the current mark when the online grade omits that question', async () => {
    seedOrder(practice);
    let submitCount = 0;
    globalThis.fetch = async (_input, init) => {
      if (init?.method === 'POST') {
        submitCount += 1;
        const questions =
          submitCount === 1
            ? [
                { questionId: firstPracticeQuestionId, isCorrect: true },
                { questionId: secondPracticeQuestionId, isCorrect: false },
              ]
            : [{ questionId: secondPracticeQuestionId, isCorrect: false }];
        return jsonResponse({
          correct: submitCount === 1 ? 1 : 0,
          total: 2,
          questions,
        });
      }

      return jsonResponse(practice);
    };

    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', practiceSrc);
    document.body.append(player);
    await waitFor(
      () => player.shadowRoot?.querySelector('button.submit') instanceof HTMLButtonElement,
    );

    selectChoice(player, 'b');
    const submit = player.shadowRoot!.querySelector('button.submit') as HTMLButtonElement;
    submit.click();
    await waitFor(() => practiceMarkText(player) === 'Верно');

    submit.click();
    await waitFor(() => {
      const mark = practiceMark(player);
      const status = practiceStatus(player);
      return (
        mark?.hidden === true &&
        status !== null &&
        !status.hidden &&
        /Результат/.test(status.textContent ?? '')
      );
    });
  });

  it('shows a partial mark, clears it on edit, and switches to Верно when complete', async () => {
    const player = await mountMultipleChoicePracticePlayer();
    const submit = player.shadowRoot!.querySelector('button.submit') as HTMLButtonElement;

    setCheckboxes(player, ['a', 'c', 'b']);
    submit.click();
    await waitFor(() => practiceMarkText(player) === 'Частично верно: 1 из 2');

    const partialMark = practiceMark(player);
    expect(partialMark?.classList.contains('is-partial')).toBe(true);
    expect(partialMark?.classList.contains('is-correct')).toBe(false);
    expect(partialMark?.classList.contains('is-wrong')).toBe(false);
    expect(practiceStatus(player)?.textContent).toBe('Верно: 0 из 1, частично: 1. Баллы: 1 из 2.');

    setCheckboxes(player, ['a', 'c']);
    await waitFor(() => practiceMark(player)?.hidden === true);

    submit.click();
    await waitFor(() => practiceMarkText(player) === 'Верно');
    expect(practiceMark(player)?.classList.contains('is-correct')).toBe(true);
    expect(practiceMark(player)?.classList.contains('is-partial')).toBe(false);
    expect(practiceMark(player)?.classList.contains('is-wrong')).toBe(false);
  });
});

async function mountPracticePlayer(): Promise<HTMLElement> {
  seedOrder(practice);
  globalThis.fetch = async (input, init) => {
    const url = String(input);
    if (init?.method === 'POST') {
      expect(url).toBe(practiceSubmitUrl);
      const payload = typeof init.body === 'string' ? JSON.parse(init.body) : {};
      return jsonResponse(gradePractice(payload));
    }

    expect(url.split('?')[0]).toBe(practiceSrc);
    return jsonResponse(practice);
  };

  const player = document.createElement(PLAYER_TAG);
  player.setAttribute('src', practiceSrc);
  document.body.append(player);
  await waitFor(
    () => player.shadowRoot?.querySelector('button.submit') instanceof HTMLButtonElement,
  );
  return player;
}

function gradePractice(payload: {
  answers?: Array<{ questionId?: string; choiceIds?: string[] }>;
}): {
  correct: number;
  total: number;
  questions: Array<{ questionId: string; isCorrect: boolean }>;
} {
  const byId = new Map((payload.answers ?? []).map((answer) => [answer.questionId, answer]));
  const questions = practice.questions.map((question) => {
    const choiceIds = byId.get(question.id)?.choiceIds ?? [];
    return {
      questionId: question.id,
      isCorrect: choiceIds.length === 1 && choiceIds[0] === 'b',
    };
  });
  return {
    correct: questions.filter((question) => question.isCorrect).length,
    total: questions.length,
    questions,
  };
}

function jsonResponse(body: unknown): Response {
  return new Response(JSON.stringify(body), {
    status: 200,
    headers: { 'Content-Type': 'application/json' },
  });
}

const multipleChoicePracticeSrc = '/api/quizzes/mc-practice';
const multipleChoicePracticeSubmitUrl = `${multipleChoicePracticeSrc}/submit`;
const multipleChoicePractice = parseTestDocument({
  id: 'mc-practice',
  title: 'Практика: гласные',
  practice: true,
  questions: [
    {
      id: 'q-vowels',
      prompt: 'Отметьте гласные.',
      type: 'multiple-choice',
      points: 2,
      choices: [
        { id: 'a', text: 'A' },
        { id: 'b', text: 'B' },
        { id: 'c', text: 'E' },
        { id: 'd', text: 'C' },
      ],
    },
  ],
});

async function mountMultipleChoicePracticePlayer(): Promise<HTMLElement> {
  seedOrder(multipleChoicePractice);
  globalThis.fetch = async (input, init) => {
    const url = String(input);
    if (init?.method === 'POST') {
      expect(url).toBe(multipleChoicePracticeSubmitUrl);
      const payload = typeof init.body === 'string' ? JSON.parse(init.body) : {};
      return jsonResponse(gradeMultipleChoicePractice(payload));
    }

    expect(url.split('?')[0]).toBe(multipleChoicePracticeSrc);
    return jsonResponse(multipleChoicePractice);
  };

  const player = document.createElement(PLAYER_TAG);
  player.setAttribute('src', multipleChoicePracticeSrc);
  document.body.append(player);
  await waitFor(
    () => player.shadowRoot?.querySelector('button.submit') instanceof HTMLButtonElement,
  );
  return player;
}

function gradeMultipleChoicePractice(payload: {
  answers?: Array<{ questionId?: string; choiceIds?: string[] }>;
}): {
  correct: number;
  total: number;
  questions: Array<{
    questionId: string;
    isCorrect: boolean;
    earnedPoints: number;
    totalPoints: number;
  }>;
} {
  const correct = new Set(['a', 'c']);
  const selected = new Set(
    payload.answers?.find((answer) => answer.questionId === 'q-vowels')?.choiceIds ?? [],
  );
  let correctSelected = 0;
  let wrongSelected = 0;
  for (const choiceId of selected) {
    if (correct.has(choiceId)) {
      correctSelected += 1;
    } else {
      wrongSelected += 1;
    }
  }

  const earned = (Math.max(0, correctSelected - wrongSelected) * 2) / correct.size;
  return {
    correct: earned,
    total: 2,
    questions: [
      {
        questionId: 'q-vowels',
        isCorrect: earned === 2,
        earnedPoints: earned,
        totalPoints: 2,
      },
    ],
  };
}

function setCheckboxes(player: HTMLElement, values: string[]): void {
  const boxes = [
    ...player.shadowRoot!.querySelectorAll('input[type="checkbox"]'),
  ] as HTMLInputElement[];
  for (const box of boxes) {
    const shouldCheck = values.includes(box.value);
    if (box.checked === shouldCheck) {
      continue;
    }

    box.checked = shouldCheck;
    box.dispatchEvent(new Event('change', { bubbles: true }));
  }
}

function selectChoice(player: HTMLElement, value: string): void {
  const radios = [
    ...player.shadowRoot!.querySelectorAll('input[type="radio"]'),
  ] as HTMLInputElement[];
  const chosen = radios.find((input) => input.value === value);
  if (!chosen) {
    throw new Error(`Expected radio value ${value}.`);
  }

  for (const radio of radios) {
    radio.checked = radio === chosen;
  }
  chosen.dispatchEvent(new Event('change', { bubbles: true }));
}

function practiceMark(player: HTMLElement): HTMLParagraphElement | null {
  const mark = player.shadowRoot?.querySelector('.practice-mark');
  return mark instanceof HTMLParagraphElement ? mark : null;
}

function practiceMarkText(player: HTMLElement): string | null {
  return practiceMark(player)?.textContent ?? null;
}

function practiceStatus(player: HTMLElement): HTMLParagraphElement | null {
  const status = player.shadowRoot?.querySelector('.status');
  return status instanceof HTMLParagraphElement ? status : null;
}
