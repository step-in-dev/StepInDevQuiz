import { afterEach, describe, expect, it } from 'vitest';
import { answerTextMaxLength } from '../attempt-limits';
import { parseTestDocument, type Question } from '../document';
import { clearPlayerDom, mountEmbedded, waitFor } from '../test/player-harness';
import { answersStorageKey } from './order';
import { definePlayerElement } from './player-element';
import { createOpenTextInput } from './question-cards';

definePlayerElement();

function openTextDocument(
  openTextInput?: 'text' | 'numeric' | 'multiline',
): ReturnType<typeof parseTestDocument> {
  return parseTestDocument({
    id: 'open-text-kinds',
    title: 'Open',
    questions: [
      {
        id: 'q1',
        prompt: 'Answer',
        type: 'open-text',
        ...(openTextInput ? { openTextInput } : {}),
      },
    ],
  });
}

describe('open-text input kinds', () => {
  afterEach(clearPlayerDom);

  it('parses openTextInput kinds and defaults missing to text', () => {
    expect(parseTestDocument(openTextDocument()).questions[0]?.openTextInput).toBeUndefined();
    expect(parseTestDocument(openTextDocument('text')).questions[0]?.openTextInput).toBeUndefined();
    expect(parseTestDocument(openTextDocument('numeric')).questions[0]?.openTextInput).toBe(
      'numeric',
    );
    expect(parseTestDocument(openTextDocument('multiline')).questions[0]?.openTextInput).toBe(
      'multiline',
    );
  });

  it('renders decimal inputmode for numeric', async () => {
    const numeric = mountEmbedded(openTextDocument('numeric'));
    await waitFor(
      () => numeric.shadowRoot?.querySelector('input[type="text"]') instanceof HTMLInputElement,
    );
    const numericInput = numeric.shadowRoot!.querySelector(
      'input[type="text"]',
    ) as HTMLInputElement;
    expect(numericInput.inputMode).toBe('decimal');
    expect(numericInput.maxLength).toBe(answerTextMaxLength);
  });

  it('renders a textarea for multiline program output', async () => {
    const multiline = mountEmbedded(openTextDocument('multiline'));
    await waitFor(
      () =>
        multiline.shadowRoot?.querySelector('textarea.open-text-multiline') instanceof
        HTMLTextAreaElement,
    );
    const textarea = multiline.shadowRoot!.querySelector(
      'textarea.open-text-multiline',
    ) as HTMLTextAreaElement;
    expect(textarea.rows).toBe(4);
    expect(textarea.maxLength).toBe(answerTextMaxLength);
    expect(multiline.shadowRoot?.textContent).toContain('построчно');
  });

  it('keeps multiline newlines and restores them after reload', async () => {
    const document = openTextDocument('multiline');
    sessionStorage.setItem(
      answersStorageKey(document),
      JSON.stringify({ q1: { type: 'open-text', value: '1\n2' } }),
    );
    const player = mountEmbedded(document);
    await waitFor(
      () =>
        player.shadowRoot?.querySelector('textarea.open-text-multiline') instanceof
        HTMLTextAreaElement,
    );
    const textarea = player.shadowRoot!.querySelector(
      'textarea.open-text-multiline',
    ) as HTMLTextAreaElement;
    expect(textarea.value).toBe('1\n2');

    textarea.value = '1\n2\n3';
    textarea.dispatchEvent(new Event('input', { bubbles: true }));
    await waitFor(
      () => sessionStorage.getItem(answersStorageKey(document))?.includes('3') === true,
    );
    expect(JSON.parse(sessionStorage.getItem(answersStorageKey(document))!)).toEqual({
      q1: { type: 'open-text', value: '1\n2\n3' },
    });
  });

  it('omits the multiline hint when showHint is false', () => {
    const question: Question = {
      id: 'q1',
      prompt: 'Answer',
      type: 'open-text',
      choices: [],
      terms: [],
      openTextInput: 'multiline',
    };
    const field = createOpenTextInput(document, question, '', { showHint: false });
    expect(field.querySelector('.open-text-multiline-hint')).toBeNull();
    const withHint = createOpenTextInput(document, question, '');
    expect(withHint.querySelector('.open-text-multiline-hint')?.textContent).toContain('построчно');
  });
});
