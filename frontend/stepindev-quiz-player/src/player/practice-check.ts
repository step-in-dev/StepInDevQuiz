import type { TestDocument } from '../document';
import { type AnswerMap, type GradeResult, parseGradeResult, toSubmission } from './answers';

export interface PracticeCheckStatus {
  applyGrade: (result: GradeResult, checkedQuestionId: string) => void;
  showLocalNote: (checkedQuestionId: string, message: string) => void;
  showError: (checkedQuestionId: string, message: string) => void;
}

export async function runPracticeCheck(options: {
  submitUrl: string | null | undefined;
  document: TestDocument;
  currentAnswers: AnswerMap;
  checkedQuestionId: string;
  status: PracticeCheckStatus;
}): Promise<void> {
  const { submitUrl, document, currentAnswers, checkedQuestionId, status } = options;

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

      status.applyGrade(parseGradeResult(await response.json()), checkedQuestionId);
      return;
    }

    status.showLocalNote(
      checkedQuestionId,
      `На этом устройстве записано ${Object.keys(currentAnswers).length} из ${document.questions.length} ответов. ` +
        'Этот режим не отправляет результаты в StepInDev Quiz.',
    );
  } catch (error) {
    const message =
      error instanceof Error && error.message.length > 0
        ? error.message
        : 'Не удалось проверить ответы.';
    status.showError(checkedQuestionId, message);
  }
}
