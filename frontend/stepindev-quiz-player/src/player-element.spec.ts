import { afterEach, describe, expect, it } from 'vitest';
import matchingJson from '../fixtures/matching-document.json';
import mixedJson from '../fixtures/mixed-document.json';
import sampleJson from '../fixtures/sample-document.json';
import { PLAYER_TAG, TEST_DOCUMENT_SCRIPT_ID } from './constants';
import { parseTestDocument, type TestDocument } from './document';
import { identityPresentation, orderStorageKey } from './order';
import { definePlayerElement, StepindevPlayerElement } from './player-element';

const sample = parseTestDocument(sampleJson);
const mixed = parseTestDocument(mixedJson);
const matching = parseTestDocument(matchingJson);
const firstSampleQuestion = sample.questions[0]!;
const secondSampleQuestion = sample.questions[1]!;
const firstSampleChoice = firstSampleQuestion.choices[1]!;
const openTextQuestion = mixed.questions[2]!;

definePlayerElement();

describe('stepindev-player', () => {
  afterEach(() => {
    document.body.innerHTML = '';
    localStorage.clear();
    sessionStorage.clear();
  });

  it('renders an embedded document one question at a time', async () => {
    seedOrder(sample);
    const player = mountEmbedded(sample);

    await waitFor(() => player.shadowRoot?.querySelector('h1')?.textContent === sample.title);

    const root = player.shadowRoot!;
    expect(root.querySelectorAll('fieldset')).toHaveLength(1);
    expect(root.querySelector('.progress')?.textContent).toBe('Вопрос 1 из 2');
    expect((root.querySelector('.previous') as HTMLButtonElement | null)?.disabled).toBe(true);
    expect((root.querySelector('.next') as HTMLButtonElement | null)?.disabled).toBe(false);
    expect(root.querySelector('button[type="submit"]')?.textContent).toBe('Отправить');
  });

  it('keeps line breaks in the prompt', async () => {
    const multiline = {
      ...sample,
      questions: [{ ...firstSampleQuestion, prompt: 'Read this:\n2 + 2' }, secondSampleQuestion],
    };
    seedOrder(multiline);
    const player = mountEmbedded(multiline);

    await waitFor(
      () => player.shadowRoot?.querySelector('.prompt') instanceof HTMLParagraphElement,
    );

    expect(player.shadowRoot?.querySelector('.prompt')?.textContent).toBe('Read this:\n2 + 2');
    expect(player.shadowRoot?.querySelector('style')?.textContent).toContain('pre-wrap');
  });

  it('renders a fenced program in a pre tag', async () => {
    const fenced = {
      ...sample,
      questions: [
        {
          ...firstSampleQuestion,
          prompt: 'Read this:\n```\nprint(2 < 3)\n```\nWhat is printed?',
        },
        secondSampleQuestion,
      ],
    };
    seedOrder(fenced);
    const player = mountEmbedded(fenced);

    await waitFor(() => player.shadowRoot?.querySelector('.prompt pre') instanceof HTMLPreElement);

    const prompt = player.shadowRoot?.querySelector('.prompt');
    expect(prompt).toBeInstanceOf(HTMLDivElement);
    const code = prompt?.querySelector('code');
    expect(code?.textContent).toBe('print(2 < 3)');
    expect(code?.childNodes).toHaveLength(1);
    expect(code?.childNodes[0]).toBeInstanceOf(Text);
    expect(prompt?.querySelector('b, em, span, print')).toBeNull();
    expect(
      [...(prompt?.querySelectorAll('p') ?? [])].map((paragraph) => paragraph.textContent),
    ).toEqual(['Read this:', 'What is printed?']);
  });

  it('wraps choice text so inline code stays in one aligned block', async () => {
    const withInlineChoice = {
      ...sample,
      questions: [
        {
          ...firstSampleQuestion,
          choices: [
            { ...firstSampleQuestion.choices[0]!, text: 'plain option' },
            {
              ...firstSampleChoice,
              text: 'Внутри `draw` будет создаваться новая локальная переменная, и круг не сдвинется',
            },
          ],
        },
        secondSampleQuestion,
      ],
    };
    seedOrder(withInlineChoice);
    const player = mountEmbedded(withInlineChoice);

    await waitFor(
      () => player.shadowRoot?.querySelector('.choice-text code.inline') instanceof HTMLElement,
    );

    const label = player.shadowRoot
      ?.querySelector(`input[value="${firstSampleChoice.id}"]`)
      ?.closest('label');
    expect(label?.children).toHaveLength(2);
    const wrapper = label?.children[1];
    expect(wrapper).toBeInstanceOf(HTMLSpanElement);
    expect(wrapper?.className).toBe('choice-text');
    expect(wrapper?.querySelector('code.inline')?.textContent).toBe('draw');
    expect(wrapper?.textContent).toBe(
      'Внутри draw будет создаваться новая локальная переменная, и круг не сдвинется',
    );
  });

  it('renders inline code in the prompt paragraph', async () => {
    const inline = {
      ...sample,
      questions: [
        { ...firstSampleQuestion, prompt: 'Run `print(2 < 3)` now.' },
        secondSampleQuestion,
      ],
    };
    seedOrder(inline);
    const player = mountEmbedded(inline);

    await waitFor(
      () => player.shadowRoot?.querySelector('.prompt code.inline') instanceof HTMLElement,
    );

    const prompt = player.shadowRoot?.querySelector('.prompt');
    expect(prompt).toBeInstanceOf(HTMLParagraphElement);
    const code = prompt?.querySelector('code.inline');
    expect(code?.textContent).toBe('print(2 < 3)');
    expect(code?.childNodes).toHaveLength(1);
    expect(code?.childNodes[0]).toBeInstanceOf(Text);
    expect(prompt?.childNodes[0]).toBeInstanceOf(Text);
    expect(prompt?.childNodes[0]?.textContent).toBe('Run ');
    expect(prompt?.childNodes[2]?.textContent).toBe(' now.');
  });

  it('moves between questions and keeps an earlier answer', async () => {
    seedOrder(sample);
    const player = mountEmbedded(sample);
    await waitFor(() => player.shadowRoot?.querySelector('form') instanceof HTMLFormElement);

    const firstChoice = player.shadowRoot?.querySelector(
      `input[value="${firstSampleChoice.id}"]`,
    ) as HTMLInputElement;
    firstChoice.checked = true;
    firstChoice.dispatchEvent(new Event('change', { bubbles: true }));

    const root = player.shadowRoot!;
    (root.querySelector('.next') as HTMLButtonElement).click();
    await waitFor(() => root.querySelector('.progress')?.textContent === 'Вопрос 2 из 2');
    expect(root.querySelector(`[data-question-id="${secondSampleQuestion.id}"]`)).not.toBeNull();
    expect((root.querySelector('.next') as HTMLButtonElement).disabled).toBe(true);

    (root.querySelector('.previous') as HTMLButtonElement).click();
    await waitFor(() => root.querySelector('.progress')?.textContent === 'Вопрос 1 из 2');
    expect(
      (root.querySelector(`input[value="${firstSampleChoice.id}"]`) as HTMLInputElement).checked,
    ).toBe(true);
  });

  it('renders radios, checkboxes, and a text field', async () => {
    seedOrder(mixed);
    const player = mountEmbedded(mixed);

    await waitFor(() => player.shadowRoot?.querySelector('h1')?.textContent === mixed.title);

    const root = player.shadowRoot!;
    expect(root.querySelectorAll('input[type="radio"]')).toHaveLength(2);

    (root.querySelector('.next') as HTMLButtonElement).click();
    expect(root.querySelectorAll('input[type="checkbox"]')).toHaveLength(3);

    (root.querySelector('.next') as HTMLButtonElement).click();
    expect(root.querySelectorAll('input[type="text"]')).toHaveLength(1);
  });

  it('does not restore a leftover choice id into an open-text question', async () => {
    seedOpenTextFirst();
    sessionStorage.setItem(
      `stepindev.player.answers:${mixed.id}:${mixed.contentRevision}`,
      JSON.stringify({ [openTextQuestion.id]: 'df078ab3-0219-4f0f-af6a-d981e2e9912d' }),
    );

    const player = mountEmbedded(mixed);
    await waitFor(
      () => player.shadowRoot?.querySelector('input[type="text"]') instanceof HTMLInputElement,
    );

    expect((player.shadowRoot!.querySelector('input[type="text"]') as HTMLInputElement).value).toBe(
      '',
    );
  });

  it('restores a typed open-text answer', async () => {
    seedOpenTextFirst();
    sessionStorage.setItem(
      `stepindev.player.answers:${mixed.id}:${mixed.contentRevision}`,
      JSON.stringify({ [openTextQuestion.id]: { type: 'open-text', value: 'Paris' } }),
    );

    const player = mountEmbedded(mixed);
    await waitFor(
      () => player.shadowRoot?.querySelector('input[type="text"]') instanceof HTMLInputElement,
    );

    expect((player.shadowRoot!.querySelector('input[type="text"]') as HTMLInputElement).value).toBe(
      'Paris',
    );
  });

  it('loads from src when hosted on HTTP', async () => {
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async () =>
      new Response(JSON.stringify(sample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });

    try {
      document.body.append(player);
      await waitFor(() => player.shadowRoot?.querySelector('h1')?.textContent === sample.title);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('loads once when the element is upgraded with src already set', async () => {
    const tag = `stepindev-player-upgrade-${crypto.randomUUID()}`;
    const src = '/api/quizzes/sample';
    let getCount = 0;

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      if (!init?.method || init.method === 'GET') {
        expect(String(input)).toBe(src);
        getCount += 1;
      }

      return new Response(JSON.stringify(sample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.innerHTML = `<${tag} src="${src}"></${tag}>`;
      customElements.define(tag, class extends StepindevPlayerElement {});

      const player = document.body.querySelector(tag);
      expect(player).toBeInstanceOf(HTMLElement);
      await waitFor(() => player?.shadowRoot?.querySelector('h1')?.textContent === sample.title);
      expect(getCount).toBe(1);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('loads once when connectedCallback runs before attributeChangedCallback', async () => {
    const src = '/api/quizzes/sample';
    let getCount = 0;

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      if (!init?.method || init.method === 'GET') {
        expect(String(input)).toBe(src);
        getCount += 1;
      }

      return new Response(JSON.stringify(sample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      const player = document.createElement(PLAYER_TAG) as StepindevPlayerElement;
      player.setAttribute('src', src);
      document.body.append(player);
      await waitFor(() => player.shadowRoot?.querySelector('h1')?.textContent === sample.title);
      expect(getCount).toBe(1);

      player.attributeChangedCallback('src', null, src);
      await new Promise((resolve) => setTimeout(resolve, 20));
      expect(getCount).toBe(1);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('reloads when src changes after connect', async () => {
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');

    const urls: string[] = [];
    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input) => {
      const url = String(input);
      urls.push(url);
      const body = url.includes('mixed') ? mixed : sample;
      return new Response(JSON.stringify(body), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(() => player.shadowRoot?.querySelector('h1')?.textContent === sample.title);
      expect(urls).toEqual(['/api/quizzes/sample']);

      player.setAttribute('src', '/api/quizzes/mixed');
      await waitFor(() => player.shadowRoot?.querySelector('h1')?.textContent === mixed.title);
      expect(urls).toEqual(['/api/quizzes/sample', '/api/quizzes/mixed']);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('keeps submit local when the document is embedded', async () => {
    const payload = document.createElement('script');
    payload.type = 'application/json';
    payload.id = TEST_DOCUMENT_SCRIPT_ID;
    payload.textContent = JSON.stringify(sample);

    const player = document.createElement(PLAYER_TAG);
    document.body.append(payload, player);
    await waitFor(() => player.shadowRoot?.querySelector('form') instanceof HTMLFormElement);

    player.shadowRoot?.querySelector('form')?.requestSubmit();

    await waitFor(() =>
      (player.shadowRoot?.querySelector('.status')?.textContent ?? '').includes(
        'не отправляет результаты',
      ),
    );
  });

  it('seeds an order question with the displayed step order', async () => {
    const quiz = parseTestDocument(orderDocumentJson);
    seedOrder(quiz);
    const player = mountEmbedded(quiz);
    await waitFor(() => player.shadowRoot?.querySelector('.step') instanceof HTMLElement);

    expect(stepIds(player)).toEqual(['a', 'b', 'c']);
    expect(player.shadowRoot?.querySelector('.step-grip')?.textContent).toBe('⠿');
    expect(player.shadowRoot?.querySelector('.step-position')).toBeNull();
    expect(player.shadowRoot?.querySelector('.step-up')).toBeNull();
    expect(player.shadowRoot?.querySelector('.step-down')).toBeNull();
    expect(
      JSON.parse(
        sessionStorage.getItem(`stepindev.player.answers:${quiz.id}:${quiz.contentRevision}`)!,
      ),
    ).toEqual({
      'q-order': { type: 'order', value: ['a', 'b', 'c'] },
    });
  });

  it('moves an order step down with the keyboard and submits that permutation', async () => {
    const quiz = parseTestDocument(orderDocumentJson);
    seedOrder(quiz);
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/order');

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      if (init?.method === 'POST') {
        const body = JSON.parse(String(init.body)) as { answers: Array<{ choiceIds?: string[] }> };
        expect(body.answers[0]?.choiceIds).toEqual(['b', 'a', 'c']);
        return new Response(
          JSON.stringify({
            correct: 0,
            total: 1,
            questions: [{ questionId: 'q-order', isCorrect: false }],
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } },
        );
      }

      expect(String(input)).toBe('/api/quizzes/order');
      return new Response(JSON.stringify(quiz), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(() => player.shadowRoot?.querySelector('.step') instanceof HTMLElement);
      const first = player.shadowRoot?.querySelector('.step') as HTMLElement;
      first.focus();
      first.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }));
      expect(stepIds(player)).toEqual(['b', 'a', 'c']);
      expect(player.shadowRoot?.querySelector('[aria-live="polite"]')?.textContent).toBe(
        'Select the sky, позиция 2 из 3',
      );
      player.shadowRoot?.querySelector('form')?.requestSubmit();
      await waitFor(() =>
        (player.shadowRoot?.querySelector('.status')?.textContent ?? '').includes('Результат:'),
      );
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('reorders an order step before the drag reaches the next row midpoint', async () => {
    const quiz = parseTestDocument(orderDocumentJson);
    seedOrder(quiz);
    const player = mountEmbedded(quiz);
    await waitFor(() => player.shadowRoot?.querySelector('.step') instanceof HTMLElement);

    const first = player.shadowRoot?.querySelector('.step') as HTMLElement;
    stubStackedRects(player);
    dispatchPointer(first, 'pointerdown', 20);
    dispatchPointer(first, 'pointermove', 25);
    expect(first.classList.contains('is-dragging')).toBe(true);
    expect(player.shadowRoot?.querySelector('.step-placeholder')).toBeInstanceOf(HTMLElement);
    expect(first.style.position).toBe('absolute');
    dispatchPointer(first, 'pointermove', 55);
    expect(first.getAttribute('aria-posinset')).toBe('2');
    expect(
      player.shadowRoot?.querySelector('[data-step-id="b"]')?.getAttribute('aria-posinset'),
    ).toBe('1');
    dispatchPointer(first, 'pointermove', 48);
    expect(first.getAttribute('aria-posinset')).toBe('2');
    dispatchPointer(first, 'pointerup', 80);

    expect(player.shadowRoot?.querySelector('.step-placeholder')).toBeNull();
    expect(first.classList.contains('is-dragging')).toBe(false);
    expect(first.style.position).toBe('');
    expect(stepIds(player)).toEqual(['b', 'a', 'c']);
    expect(
      JSON.parse(
        sessionStorage.getItem(`stepindev.player.answers:${quiz.id}:${quiz.contentRevision}`)!,
      ),
    ).toEqual({
      'q-order': { type: 'order', value: ['b', 'a', 'c'] },
    });
    expect(player.shadowRoot?.querySelector('[aria-live="polite"]')?.textContent).toBe(
      'Select the sky, позиция 2 из 3',
    );
  });

  it('starts an order drag from inline code inside a step', async () => {
    const quiz = parseTestDocument({
      ...orderDocumentJson,
      questions: [
        {
          ...orderDocumentJson.questions[0]!,
          choices: [
            { id: 'a', text: 'Read the number: `num = int(input())`' },
            { id: 'b', text: 'Print the digit: `print(d)`' },
            { id: 'c', text: 'Discard the last digit: `num = num // 10`' },
          ],
        },
      ],
    });
    seedOrder(quiz);
    const player = mountEmbedded(quiz);
    await waitFor(() => player.shadowRoot?.querySelector('.step code') instanceof HTMLElement);

    const first = player.shadowRoot?.querySelector('.step') as HTMLElement;
    const code = first.querySelector('code');
    if (!(code instanceof HTMLElement)) {
      throw new Error('Expected inline code in the first step.');
    }

    stubStackedRects(player);
    dispatchPointer(code, 'pointerdown', 20);
    dispatchPointer(code, 'pointermove', 25);
    expect(first.classList.contains('is-dragging')).toBe(true);
    dispatchPointer(code, 'pointerup', 25);
    expect(first.classList.contains('is-dragging')).toBe(false);
  });

  it('restores a saved order permutation', async () => {
    const quiz = parseTestDocument(orderDocumentJson);
    seedOrder(quiz);
    sessionStorage.setItem(
      `stepindev.player.answers:${quiz.id}:${quiz.contentRevision}`,
      JSON.stringify({ 'q-order': { type: 'order', value: ['c', 'a', 'b'] } }),
    );

    const player = mountEmbedded(quiz);
    await waitFor(() => player.shadowRoot?.querySelector('.step') instanceof HTMLElement);
    expect(stepIds(player)).toEqual(['c', 'a', 'b']);
  });

  it('does not restore a partial order answer', async () => {
    const quiz = parseTestDocument(orderDocumentJson);
    seedOrder(quiz);
    sessionStorage.setItem(
      `stepindev.player.answers:${quiz.id}:${quiz.contentRevision}`,
      JSON.stringify({ 'q-order': { type: 'order', value: ['a', 'b'] } }),
    );

    const player = mountEmbedded(quiz);
    await waitFor(() => player.shadowRoot?.querySelector('.step') instanceof HTMLElement);
    expect(stepIds(player)).toEqual(['a', 'b', 'c']);
  });

  it('does not seed a matching answer', async () => {
    seedOrder(matching);
    const player = mountEmbedded(matching);
    await waitFor(() => player.shadowRoot?.querySelector('.match-slot') instanceof HTMLElement);

    expect(matchingSlotIds(player)).toEqual(['', '', '']);
    expect(matchingPoolIds(player)).toEqual(['a', 'b', 'c']);
    expect(player.shadowRoot?.querySelector('.match-term')?.textContent).toBe('photosynthesis');
    expect(
      sessionStorage.getItem(`stepindev.player.answers:${matching.id}:${matching.contentRevision}`),
    ).toBeNull();
  });

  it('moves a pool meaning onto the first term with the keyboard', async () => {
    seedOrder(matching);
    const player = mountEmbedded(matching);
    await waitFor(() => player.shadowRoot?.querySelector('.match-slot') instanceof HTMLElement);

    const card = matchingMeaning(player, 'a');
    card.focus();
    card.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }));

    expect(matchingSlotIds(player)).toEqual(['a', '', '']);
    expect(matchingPoolIds(player)).toEqual(['b', 'c']);
    expect(player.shadowRoot?.querySelector('[aria-live="polite"]')?.textContent).toBe(
      'plants make food from light, сопоставлено с photosynthesis',
    );
    expect(
      JSON.parse(
        sessionStorage.getItem(
          `stepindev.player.answers:${matching.id}:${matching.contentRevision}`,
        )!,
      ),
    ).toEqual({
      'q-match': { type: 'matching', value: ['a', '', ''] },
    });
  });

  it('restores a partial matching answer', async () => {
    seedOrder(matching);
    sessionStorage.setItem(
      `stepindev.player.answers:${matching.id}:${matching.contentRevision}`,
      JSON.stringify({ 'q-match': { type: 'matching', value: ['a', '', 'c'] } }),
    );

    const player = mountEmbedded(matching);
    await waitFor(() => player.shadowRoot?.querySelector('.match-slot') instanceof HTMLElement);
    expect(matchingSlotIds(player)).toEqual(['a', '', 'c']);
    expect(matchingPoolIds(player)).toEqual(['b']);
  });

  it('drops a pool meaning onto the first term', async () => {
    seedOrder(matching);
    const player = mountEmbedded(matching);
    await waitFor(() => player.shadowRoot?.querySelector('.match-slot') instanceof HTMLElement);

    const card = matchingMeaning(player, 'a');
    stubMatchingRects(player);
    dispatchPointer(card, 'pointerdown', 180, 20);
    dispatchPointer(card, 'pointermove', 170, 20);
    expect(card.classList.contains('is-dragging')).toBe(true);
    expect(player.shadowRoot?.querySelector('.match-placeholder')).toBeInstanceOf(HTMLElement);
    dispatchPointer(card, 'pointermove', 20, 150);
    expect(
      player.shadowRoot?.querySelector('.match-slot')?.classList.contains('is-drop-target'),
    ).toBe(true);
    dispatchPointer(card, 'pointerup', 20, 150);

    expect(player.shadowRoot?.querySelector('.match-placeholder')).toBeNull();
    expect(card.classList.contains('is-dragging')).toBe(false);
    expect(matchingSlotIds(player)).toEqual(['a', '', '']);
    expect(matchingPoolIds(player)).toEqual(['b', 'c']);
    expect(
      JSON.parse(
        sessionStorage.getItem(
          `stepindev.player.answers:${matching.id}:${matching.contentRevision}`,
        )!,
      ),
    ).toEqual({
      'q-match': { type: 'matching', value: ['a', '', ''] },
    });
    expect(player.shadowRoot?.querySelector('[aria-live="polite"]')?.textContent).toBe(
      'plants make food from light, сопоставлено с photosynthesis',
    );
  });

  it('submits matching meaning ids in term order', async () => {
    seedOrder(matching);
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/matching');

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      if (init?.method === 'POST') {
        const body = JSON.parse(String(init.body)) as { answers: Array<{ choiceIds?: string[] }> };
        expect(body.answers[0]?.choiceIds).toEqual(['a', 'b', 'c']);
        return new Response(
          JSON.stringify({
            correct: 1,
            total: 1,
            questions: [{ questionId: 'q-match', isCorrect: true }],
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } },
        );
      }

      expect(String(input)).toBe('/api/quizzes/matching');
      return new Response(JSON.stringify(matching), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(() => player.shadowRoot?.querySelector('.match-slot') instanceof HTMLElement);
      assignMatchingFromPool(player, 'c', 3);
      assignMatchingFromPool(player, 'b', 2);
      assignMatchingFromPool(player, 'a', 1);
      expect(matchingSlotIds(player)).toEqual(['a', 'b', 'c']);
      player.shadowRoot?.querySelector('form')?.requestSubmit();
      await waitFor(() =>
        (player.shadowRoot?.querySelector('.status')?.textContent ?? '').includes(
          'Результат: 1 из 1',
        ),
      );
      expect(
        player.shadowRoot
          ?.querySelector(`[data-question-id="${matching.questions[0]!.id}"]`)
          ?.classList.contains('correct'),
      ).toBe(true);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('posts answers and shows the score', async () => {
    seedOrder(sample);
    const player = document.createElement(PLAYER_TAG);
    player.setAttribute('src', '/api/quizzes/sample');

    const originalFetch = globalThis.fetch;
    globalThis.fetch = async (input, init) => {
      const url = String(input);
      if (init?.method === 'POST') {
        expect(url).toBe('/api/quizzes/sample/submit');
        const body = JSON.parse(String(init.body)) as {
          answers: Array<{ questionId: string; choiceIds?: string[] }>;
        };
        expect(body.answers.map((answer) => answer.questionId)).toEqual([
          firstSampleQuestion.id,
          secondSampleQuestion.id,
        ]);
        expect(body.answers[0]?.choiceIds).toEqual([firstSampleChoice.id]);
        return new Response(
          JSON.stringify({
            correct: 1,
            total: 2,
            questions: [
              { questionId: firstSampleQuestion.id, isCorrect: true },
              { questionId: secondSampleQuestion.id, isCorrect: false },
            ],
          }),
          { status: 200, headers: { 'Content-Type': 'application/json' } },
        );
      }

      expect(url).toBe('/api/quizzes/sample');
      return new Response(JSON.stringify(sample), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    };

    try {
      document.body.append(player);
      await waitFor(() => player.shadowRoot?.querySelector('form') instanceof HTMLFormElement);

      const firstChoice = player.shadowRoot?.querySelector(
        `input[value="${firstSampleChoice.id}"]`,
      );
      expect(firstChoice).toBeInstanceOf(HTMLInputElement);
      (firstChoice as HTMLInputElement).checked = true;
      firstChoice?.dispatchEvent(new Event('change', { bubbles: true }));

      player.shadowRoot?.querySelector('form')?.requestSubmit();

      await waitFor(
        () => player.shadowRoot?.querySelector('.status')?.textContent === 'Результат: 1 из 2.',
      );
      expect(
        player.shadowRoot
          ?.querySelector(`[data-question-id="${firstSampleQuestion.id}"]`)
          ?.classList.contains('correct'),
      ).toBe(true);

      (player.shadowRoot!.querySelector('.next') as HTMLButtonElement).click();
      expect(
        player.shadowRoot
          ?.querySelector(`[data-question-id="${secondSampleQuestion.id}"]`)
          ?.classList.contains('incorrect'),
      ).toBe(true);
    } finally {
      globalThis.fetch = originalFetch;
    }
  });
});

describe('parseTestDocument', () => {
  it('accepts multiple-choice and open-text questions', () => {
    expect(mixed.questions.map((question) => question.type)).toEqual([
      'single-choice',
      'multiple-choice',
      'open-text',
    ]);
    expect(openTextQuestion.choices).toEqual([]);
  });

  it('accepts order questions with at least three steps', () => {
    const document = parseTestDocument(orderDocumentJson);
    expect(document.questions[0]?.type).toBe('order');
    expect(document.questions[0]?.choices).toHaveLength(3);
  });

  it('rejects order questions with fewer than three steps', () => {
    expect(() =>
      parseTestDocument({
        ...orderDocumentJson,
        questions: [
          {
            id: 'q',
            prompt: 'Put the steps in order.',
            type: 'order',
            choices: [
              { id: 'a', text: 'First' },
              { id: 'b', text: 'Second' },
            ],
          },
        ],
      }),
    ).toThrow(/не меньше трёх вариантов/);
  });

  it('accepts matching questions with three to five pairs', () => {
    expect(matching.questions[0]?.type).toBe('matching');
    expect(matching.questions[0]?.terms).toEqual([
      'photosynthesis',
      'respiration',
      'transpiration',
    ]);
    expect(matching.questions[0]?.choices).toHaveLength(3);
  });

  it('rejects matching questions with fewer than three pairs', () => {
    expect(() =>
      parseTestDocument({
        ...matchingDocumentJson,
        questions: [
          {
            id: 'q',
            prompt: 'Match each term to its meaning.',
            type: 'matching',
            terms: ['one', 'two'],
            choices: [
              { id: 'a', text: '1' },
              { id: 'b', text: '2' },
            ],
          },
        ],
      }),
    ).toThrow(/не меньше трёх пар/);
  });

  it('rejects matching questions with more than five pairs', () => {
    expect(() =>
      parseTestDocument({
        ...matchingDocumentJson,
        questions: [
          {
            id: 'q',
            prompt: 'Match each term to its meaning.',
            type: 'matching',
            terms: ['one', 'two', 'three', 'four', 'five', 'six'],
            choices: [
              { id: 'a', text: '1' },
              { id: 'b', text: '2' },
              { id: 'c', text: '3' },
              { id: 'd', text: '4' },
              { id: 'e', text: '5' },
              { id: 'f', text: '6' },
            ],
          },
        ],
      }),
    ).toThrow(/не больше пяти пар/);
  });

  it('rejects terms on choice questions', () => {
    expect(() =>
      parseTestDocument({
        ...sample,
        questions: [
          {
            ...firstSampleQuestion,
            terms: ['not for this type'],
          },
        ],
      }),
    ).toThrow(/не должен содержать термины/);
  });

  it('rejects choices on open-text questions', () => {
    expect(() =>
      parseTestDocument({
        ...mixed,
        questions: [
          {
            id: 'q',
            prompt: 'Name?',
            type: 'open-text',
            choices: [
              { id: 'a', text: 'A' },
              { id: 'b', text: 'B' },
            ],
          },
        ],
      }),
    ).toThrow(/не должен содержать варианты/);
  });
});

async function waitFor(predicate: () => boolean, timeoutMs = 1000): Promise<void> {
  const start = Date.now();
  while (Date.now() - start < timeoutMs) {
    if (predicate()) {
      return;
    }
    await new Promise((resolve) => setTimeout(resolve, 10));
  }

  throw new Error('Timed out waiting for player to render.');
}

function matchingSlotIds(player: HTMLElement): string[] {
  return [...(player.shadowRoot?.querySelectorAll('.match-slot') ?? [])].map(
    (slot) => slot.querySelector<HTMLElement>('[data-choice-id]')?.dataset.choiceId ?? '',
  );
}

function matchingPoolIds(player: HTMLElement): string[] {
  return [...(player.shadowRoot?.querySelectorAll('.match-pool [data-choice-id]') ?? [])].map(
    (card) => (card as HTMLElement).dataset.choiceId ?? '',
  );
}

function matchingMeaning(player: HTMLElement, id: string): HTMLElement {
  const card = player.shadowRoot?.querySelector(`[data-choice-id="${id}"]`);
  if (!(card instanceof HTMLElement)) {
    throw new Error(`Expected meaning ${id}.`);
  }

  return card;
}

function assignMatchingFromPool(player: HTMLElement, id: string, downs: number): void {
  const card = matchingMeaning(player, id);
  card.focus();
  for (let step = 0; step < downs; step += 1) {
    card.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }));
  }
}

const matchingDocumentJson = matchingJson;

const orderDocumentJson = {
  id: 'order-quiz',
  contentRevision: 'test-revision',
  title: 'Order',
  questions: [
    {
      id: 'q-order',
      prompt: 'Put the steps in order.',
      type: 'order',
      choices: [
        { id: 'a', text: 'Select the sky' },
        { id: 'b', text: 'Choose the sky layer' },
        { id: 'c', text: 'Choose Invert' },
      ],
    },
  ],
};

function stepIds(player: HTMLElement): string[] {
  return [...(player.shadowRoot?.querySelectorAll('[data-step-id]') ?? [])].map(
    (row) => (row as HTMLElement).dataset.stepId ?? '',
  );
}

function stubStackedRects(player: HTMLElement): void {
  const list = player.shadowRoot?.querySelector('.steps');
  if (!(list instanceof HTMLElement)) {
    throw new Error('Expected an order list.');
  }

  const height = 40;
  const gap = 10;
  const stackedRect = (index: number) => {
    const top = index * (height + gap);
    return {
      x: 0,
      y: top,
      top,
      bottom: top + height,
      left: 0,
      right: 100,
      width: 100,
      height,
      toJSON() {
        return {};
      },
    };
  };

  Object.defineProperty(list, 'getBoundingClientRect', {
    configurable: true,
    value: () => stackedRect(0),
  });

  for (const row of list.querySelectorAll('.step')) {
    Object.defineProperty(row, 'getBoundingClientRect', {
      configurable: true,
      value() {
        const dragged = list.querySelector('.step.is-dragging');
        const inFlow = [...list.children].filter((child) => child !== dragged);
        const index = inFlow.indexOf(this as HTMLElement);
        return stackedRect(index < 0 ? 0 : index);
      },
    });
  }
}

function stubMatchingRects(player: HTMLElement): void {
  const list = player.shadowRoot?.querySelector('.matches');
  const pool = player.shadowRoot?.querySelector('.match-pool');
  if (!(list instanceof HTMLElement) || !(pool instanceof HTMLElement)) {
    throw new Error('Expected a matching board.');
  }

  const box = (left: number, top: number, width: number, height: number) => ({
    x: left,
    y: top,
    top,
    bottom: top + height,
    left,
    right: left + width,
    width,
    height,
    toJSON() {
      return {};
    },
  });

  Object.defineProperty(list, 'getBoundingClientRect', {
    configurable: true,
    value: () => box(0, 0, 220, 220),
  });
  Object.defineProperty(pool, 'getBoundingClientRect', {
    configurable: true,
    value: () => box(0, 160, 220, 60),
  });
  [...list.querySelectorAll('.match-slot')].forEach((slot, index) => {
    Object.defineProperty(slot, 'getBoundingClientRect', {
      configurable: true,
      value: () => box(120, index * 50, 100, 40),
    });
  });
}

function dispatchPointer(target: EventTarget, type: string, clientY: number, clientX = 0): void {
  target.dispatchEvent(
    new PointerEvent(type, {
      bubbles: true,
      composed: true,
      pointerId: 1,
      button: 0,
      clientX,
      clientY,
    }),
  );
}

function seedOrder(document: TestDocument): void {
  sessionStorage.setItem(orderStorageKey(document), JSON.stringify(identityPresentation(document)));
}

function seedOpenTextFirst(): void {
  const identity = identityPresentation(mixed);
  sessionStorage.setItem(
    orderStorageKey(mixed),
    JSON.stringify({
      questionIds: [
        openTextQuestion.id,
        ...identity.questionIds.filter((id) => id !== openTextQuestion.id),
      ],
      choiceIdsByQuestion: identity.choiceIdsByQuestion,
    }),
  );
}

function mountEmbedded(document: TestDocument): HTMLElement {
  const payload = window.document.createElement('script');
  payload.type = 'application/json';
  payload.id = TEST_DOCUMENT_SCRIPT_ID;
  payload.textContent = JSON.stringify(document);

  const player = window.document.createElement(PLAYER_TAG);
  window.document.body.append(payload, player);
  return player;
}
