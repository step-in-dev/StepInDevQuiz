import type { TestDocument } from './document';
import { playerStyles } from './styles';

export type AnswerMap = Record<string, string>;

export function renderPlayer(
  root: ShadowRoot,
  document: TestDocument,
  answers: AnswerMap,
  onAnswersChange: (answers: AnswerMap) => void,
): void {
  root.innerHTML = '';

  const style = root.ownerDocument.createElement('style');
  style.textContent = playerStyles;
  root.append(style);

  const wrapper = root.ownerDocument.createElement('div');
  wrapper.className = 'player';

  const heading = root.ownerDocument.createElement('h1');
  heading.textContent = document.title;
  wrapper.append(heading);

  const form = root.ownerDocument.createElement('form');
  const list = root.ownerDocument.createElement('ol');

  for (const question of document.questions) {
    const item = root.ownerDocument.createElement('li');
    const fieldset = root.ownerDocument.createElement('fieldset');
    const legend = root.ownerDocument.createElement('legend');
    legend.textContent = question.prompt;
    fieldset.append(legend);

    const choices = root.ownerDocument.createElement('div');
    choices.className = 'choices';

    for (const choice of question.choices) {
      const label = root.ownerDocument.createElement('label');
      const input = root.ownerDocument.createElement('input');
      input.type = 'radio';
      input.name = question.id;
      input.value = choice.id;
      input.checked = answers[question.id] === choice.id;
      label.append(input, root.ownerDocument.createTextNode(choice.text));
      choices.append(label);
    }

    fieldset.append(choices);
    item.append(fieldset);
    list.append(item);
  }

  const submit = root.ownerDocument.createElement('button');
  submit.type = 'submit';
  submit.textContent = 'Submit';

  const status = root.ownerDocument.createElement('p');
  status.className = 'status';
  status.hidden = true;

  form.append(list, submit, status);
  form.addEventListener('change', () => {
    onAnswersChange(readAnswers(form, document));
  });
  form.addEventListener('submit', (event) => {
    event.preventDefault();
    const current = readAnswers(form, document);
    onAnswersChange(current);
    const answered = Object.keys(current).length;
    status.hidden = false;
    status.classList.remove('error');
    status.textContent =
      `Recorded ${answered} of ${document.questions.length} answers on this device. ` +
      'This runtime does not send results to StepInDev Tests.';
  });

  wrapper.append(form);
  root.append(wrapper);
}

export function renderError(root: ShadowRoot, message: string): void {
  root.innerHTML = '';
  const style = root.ownerDocument.createElement('style');
  style.textContent = playerStyles;
  const status = root.ownerDocument.createElement('p');
  status.className = 'status error';
  status.textContent = message;
  const wrapper = root.ownerDocument.createElement('div');
  wrapper.className = 'player';
  wrapper.append(status);
  root.append(style, wrapper);
}

function readAnswers(form: HTMLFormElement, document: TestDocument): AnswerMap {
  const data = new FormData(form);
  const answers: AnswerMap = {};

  for (const question of document.questions) {
    const value = data.get(question.id);
    if (typeof value === 'string' && value.length > 0) {
      answers[question.id] = value;
    }
  }

  return answers;
}
