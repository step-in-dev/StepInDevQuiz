import { describe, expect, it, vi } from 'vitest';
import { parseTestDocument } from './document';
import { httpSessionSource, resolveQuestionImageUrls } from './session-source';
import { firstSampleQuestion, sample } from './test/player-harness';

const imageHash = 'b'.repeat(64);

describe('resolveQuestionImageUrls', () => {
  it('resolves relative image paths against the document URL', () => {
    const document = parseTestDocument({
      ...sample,
      questions: [
        {
          ...firstSampleQuestion,
          image: { src: `images/${imageHash}`, width: 10, height: 8 },
        },
        sample.questions[1]!,
      ],
    });

    const resolved = resolveQuestionImageUrls(document, '/api/quizzes/ABC123?attemptId=1');
    expect(resolved.questions[0]?.image?.src).toBe(
      `http://localhost:3000/api/quizzes/ABC123/images/${imageHash}`,
    );
  });

  it('leaves data URIs unchanged', () => {
    const src = 'data:image/jpeg;base64,/9j/4AAQ';
    const document = parseTestDocument({
      ...sample,
      questions: [
        {
          ...firstSampleQuestion,
          image: { src, width: 2, height: 2 },
        },
        sample.questions[1]!,
      ],
    });

    const resolved = resolveQuestionImageUrls(document, '/api/quizzes/ABC123');
    expect(resolved.questions[0]?.image?.src).toBe(src);
  });
});

describe('httpSessionSource', () => {
  it('resolves image URLs after loading the document', async () => {
    const payload = {
      ...sample,
      questions: [
        {
          ...firstSampleQuestion,
          image: { src: `images/${imageHash}`, width: 4, height: 3 },
        },
        sample.questions[1]!,
      ],
    };
    const fetchImpl = vi.fn(
      async () =>
        new Response(JSON.stringify(payload), {
          status: 200,
          headers: { 'Content-Type': 'application/json' },
        }),
    );

    const document = await httpSessionSource(
      'https://host.example/api/quizzes/CODE9',
      null,
      fetchImpl as unknown as typeof fetch,
    ).load();

    expect(document.questions[0]?.image?.src).toBe(
      `https://host.example/api/quizzes/CODE9/images/${imageHash}`,
    );
  });
});
