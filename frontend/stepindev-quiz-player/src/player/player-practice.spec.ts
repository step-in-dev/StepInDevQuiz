import { afterEach, describe, expect, it } from 'vitest';
import practiceJson from '../../fixtures/sample-practice-document.json';
import { PLAYER_TAG } from '../constants';
import { parseTestDocument } from '../document';
import { clearPlayerDom, mountEmbedded, seedOrder, waitFor } from '../test/player-harness';
import { submittedStorageKey } from './order';
import { definePlayerElement } from './player-element';

definePlayerElement();

const practice = parseTestDocument(practiceJson);
const firstPracticeQuestionId = practice.questions[0]!.id;
const secondPracticeQuestionId = practice.questions[1]!.id;

describe('practice mode player', () => {
  afterEach(clearPlayerDom);

  it('shows Проверить without a confirmation dialog and grades offline', async () => {
    seedOrder(practice);
    const player = mountEmbedded(practice);
    await waitFor(
      () => player.shadowRoot?.querySelector('button.submit') instanceof HTMLButtonElement,
    );

    const submit = player.shadowRoot!.querySelector('button.submit') as HTMLButtonElement;
    expect(submit.textContent).toBe('Проверить');

    const radios = [
      ...player.shadowRoot!.querySelectorAll('input[type="radio"]'),
    ] as HTMLInputElement[];
    const four = radios.find((input) => input.value === 'b')!;
    four.checked = true;
    four.dispatchEvent(new Event('change', { bubbles: true }));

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
    seedOrder(practice);
    const player = mountEmbedded(practice);
    await waitFor(
      () => player.shadowRoot?.querySelector('button.submit') instanceof HTMLButtonElement,
    );

    const submit = player.shadowRoot!.querySelector('button.submit') as HTMLButtonElement;
    const radios = [
      ...player.shadowRoot!.querySelectorAll('input[type="radio"]'),
    ] as HTMLInputElement[];
    const wrong = radios.find((input) => input.value === 'a')!;
    const right = radios.find((input) => input.value === 'b')!;

    wrong.checked = true;
    wrong.dispatchEvent(new Event('change', { bubbles: true }));
    submit.click();
    await waitFor(
      () => player.shadowRoot?.querySelector('.practice-mark')?.textContent === 'Неверно',
    );

    right.checked = true;
    wrong.checked = false;
    right.dispatchEvent(new Event('change', { bubbles: true }));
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
    seedOrder(practice);
    const player = mountEmbedded(practice);
    await waitFor(
      () => player.shadowRoot?.querySelector('button.submit') instanceof HTMLButtonElement,
    );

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
    seedOrder(practice);
    const player = mountEmbedded(practice);
    await waitFor(
      () => player.shadowRoot?.querySelector('button.submit') instanceof HTMLButtonElement,
    );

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
    seedOrder(practice);
    const player = mountEmbedded(practice);
    await waitFor(
      () => player.shadowRoot?.querySelector('button.submit') instanceof HTMLButtonElement,
    );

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

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (init?.method === 'POST') {
        expect(url).toBe('/api/quizzes/sample-practice/submit');
        return submitResponse;
      }

      expect(url).toBe('/api/quizzes/sample-practice');
      return new Response(JSON.stringify(practice), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample-practice');
    try {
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
        new Response(
          JSON.stringify({
            correct: 1,
            total: 2,
            questions: [
              { questionId: firstPracticeQuestionId, isCorrect: true },
              { questionId: secondPracticeQuestionId, isCorrect: false },
            ],
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } },
        ),
      );

      const submit = player.shadowRoot!.querySelector('button.submit') as HTMLButtonElement;
      await waitFor(() => !submit.disabled);
      expect(practiceMark(player)?.hidden).toBe(true);
      expect(practiceStatus(player)?.hidden).toBe(true);

      (player.shadowRoot!.querySelector('.previous') as HTMLButtonElement).click();
      await waitFor(() => practiceMarkText(player) === 'Верно');
      expect(practiceStatus(player)?.hidden).toBe(true);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('clears the current mark when the online grade omits that question', async () => {
    seedOrder(practice);
    let submitCount = 0;
    const originalFetch = globalThis.fetch;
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
        return new Response(
          JSON.stringify({ correct: submitCount === 1 ? 1 : 0, total: 2, questions }),
          {
            status: 200,
            headers: { 'Content-Type': 'application/json' },
          },
        );
      }

      return new Response(JSON.stringify(practice), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample-practice');
    try {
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
    } finally {
      globalThis.fetch = originalFetch;
    }
  });
});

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
