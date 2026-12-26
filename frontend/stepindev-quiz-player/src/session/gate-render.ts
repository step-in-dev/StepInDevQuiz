import { fullNameMaxLength } from '../attempt-limits';
import { withAttemptId } from '../session-source';
import gateStyles from './shell.css';

/** Always kept in the session shadow so the host stays a block box after the gate is cleared. */
const HOST_BASE_STYLE_ATTR = 'data-host-base';
const HOST_BASE_STYLES = ':host { display: block; }';

export function ensureHostBaseStyles(shadow: ShadowRoot): void {
  if (shadow.querySelector(`style[${HOST_BASE_STYLE_ATTR}]`)) {
    return;
  }

  const style = document.createElement('style');
  style.setAttribute(HOST_BASE_STYLE_ATTR, '');
  style.textContent = HOST_BASE_STYLES;
  shadow.prepend(style);
}

/** Clears gate UI / player slot, but keeps the permanent host base stylesheet. */
export function clearGate(shadow: ShadowRoot): void {
  ensureHostBaseStyles(shadow);
  for (const node of [...shadow.childNodes]) {
    if (node instanceof HTMLStyleElement && node.hasAttribute(HOST_BASE_STYLE_ATTR)) {
      continue;
    }

    node.remove();
  }
}

export function renderGateMessage(shadow: ShadowRoot, text: string, isError: boolean): void {
  clearGate(shadow);
  const style = document.createElement('style');
  style.textContent = gateStyles;
  shadow.append(style);

  const gate = document.createElement('main');
  gate.className = 'gate';
  const card = document.createElement('div');
  card.className = 'card';
  const title = document.createElement('h1');
  title.textContent = 'StepInDev Quiz';
  const status = document.createElement('p');
  status.className = isError ? 'error' : 'status';
  status.textContent = text;
  card.append(title, status);
  gate.append(card);
  shadow.append(gate);
}

export function renderNameForm(
  shadow: ShadowRoot,
  errorText: string | null,
  onSubmit: (fullName: string) => void,
  initialFullName: string | null = null,
  hintText = 'Перед тестом укажите свои данные.',
): void {
  clearGate(shadow);
  const style = document.createElement('style');
  style.textContent = gateStyles;
  shadow.append(style);

  const gate = document.createElement('main');
  gate.className = 'gate';
  const card = document.createElement('div');
  card.className = 'card';
  const title = document.createElement('h1');
  title.textContent = 'StepInDev Quiz';
  const hint = document.createElement('p');
  hint.className = 'hint';
  hint.textContent = hintText;
  const form = document.createElement('form');
  const label = document.createElement('label');
  label.htmlFor = 'fullName';
  label.textContent = 'Фамилия и имя';
  const input = document.createElement('input');
  input.id = 'fullName';
  input.name = 'fullName';
  input.type = 'text';
  input.required = true;
  input.maxLength = fullNameMaxLength;
  input.autocomplete = 'name';
  if (initialFullName) {
    input.value = initialFullName;
  }
  const button = document.createElement('button');
  button.type = 'submit';
  button.textContent = 'Начать';
  form.append(label, input, button);
  card.append(title, hint);
  if (errorText) {
    const error = document.createElement('p');
    error.className = 'error';
    error.textContent = errorText;
    card.append(error);
  }
  card.append(form);
  gate.append(card);
  shadow.append(gate);
  input.focus();

  form.addEventListener('submit', (event) => {
    event.preventDefault();
    const fullName = (input.value || '').trim();
    if (!fullName) {
      renderNameForm(shadow, 'Укажите ФИО.', onSubmit, input.value || null, hintText);
      return;
    }

    button.disabled = true;
    onSubmit(fullName);
  });
}

export type CreateAttemptOutcome = { ok: true; attemptId: string } | { ok: false; message: string };

export async function postCreateAttempt(
  baseSrc: string,
  fullName: string,
): Promise<CreateAttemptOutcome> {
  try {
    const response = await fetch(`${baseSrc}/attempts`, {
      method: 'POST',
      credentials: 'same-origin',
      headers: {
        Accept: 'application/json',
        'Content-Type': 'application/json',
      },
      body: JSON.stringify({ fullName }),
    });
    const body = (await response.json().catch(() => ({}))) as {
      error?: string;
      attemptId?: string;
    };
    if (!response.ok) {
      return {
        ok: false,
        message: body.error || `Не удалось начать попытку (${response.status}).`,
      };
    }

    if (!body.attemptId) {
      return { ok: false, message: 'Не удалось начать попытку.' };
    }

    return { ok: true, attemptId: body.attemptId };
  } catch {
    return { ok: false, message: 'Не удалось начать попытку.' };
  }
}

type AttemptProbeCopy = {
  notReady: string;
  notFound: string;
  loadFailed: string;
};

type AttemptProbeOutcome =
  | { kind: 'ok'; response: Response }
  | { kind: 'conflict' }
  | { kind: 'recoverable'; message: string | null }
  | { kind: 'error'; message: string };

export async function probeAttemptDocument(
  baseSrc: string,
  attemptId: string,
  copy: AttemptProbeCopy,
): Promise<AttemptProbeOutcome> {
  try {
    const response = await fetch(withAttemptId(baseSrc, attemptId), {
      credentials: 'same-origin',
      headers: { Accept: 'application/json' },
    });
    if (response.status === 409) {
      return { kind: 'conflict' };
    }

    if (response.ok) {
      return { kind: 'ok', response };
    }

    const body = (await response.json().catch(() => ({}))) as {
      error?: string;
      issues?: unknown;
    };
    if (Array.isArray(body.issues)) {
      return { kind: 'error', message: body.error || copy.notReady };
    }

    if (response.status === 404) {
      return { kind: 'error', message: body.error || copy.notFound };
    }

    if (response.status === 400) {
      return { kind: 'recoverable', message: body.error || null };
    }

    return { kind: 'error', message: body.error || copy.loadFailed };
  } catch {
    return { kind: 'error', message: copy.loadFailed };
  }
}

/** Light-DOM children of a shadowed host are only painted through a slot. */
export function mountSlottedElement(
  shadow: ShadowRoot,
  host: HTMLElement,
  child: HTMLElement,
): void {
  // clearGate keeps :host { display: block } so the session does not collapse to inline.
  clearGate(shadow);
  shadow.append(document.createElement('slot'));
  host.replaceChildren(child);
}
