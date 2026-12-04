export interface ConfirmDialog {
  overlay: HTMLElement;
  close: (restoreFocus?: boolean) => void;
}

export function openConfirmDialog(options: {
  ownerDocument: Document;
  wrapper: HTMLElement;
  forwardOnly: boolean;
  remainingAhead: number;
  answeredCount: number;
  questionCount: number;
  setBackgroundInert: (inert: boolean) => void;
  canRestoreFocus: () => boolean;
  restoreFocusTarget: HTMLElement;
  onCancel: () => void;
  onConfirm: () => void;
}): ConfirmDialog {
  const overlay = options.ownerDocument.createElement('div');
  overlay.className = 'confirm-overlay';
  overlay.setAttribute('role', 'dialog');
  overlay.setAttribute('aria-modal', 'true');
  overlay.setAttribute('aria-labelledby', 'stepindev-confirm-title');

  const dialog = options.ownerDocument.createElement('div');
  dialog.className = 'confirm-dialog';

  const title = options.ownerDocument.createElement('p');
  title.className = 'confirm-title';
  title.id = 'stepindev-confirm-title';
  title.textContent = 'Закончить тест?';

  const message = options.ownerDocument.createElement('p');
  message.className = 'confirm-message';
  if (options.forwardOnly) {
    message.textContent =
      options.remainingAhead > 0
        ? `Вопросов впереди: ${options.remainingAhead} — они останутся без ответа.`
        : 'Тест будет завершён.';
  } else {
    message.textContent = 'После отправки изменить ответы нельзя.';
  }

  const count = options.ownerDocument.createElement('p');
  count.className = 'confirm-count';
  count.textContent = `Отвечено ${options.answeredCount} из ${options.questionCount}.`;

  const confirmActions = options.ownerDocument.createElement('div');
  confirmActions.className = 'confirm-actions';

  const cancel = options.ownerDocument.createElement('button');
  cancel.type = 'button';
  cancel.className = 'confirm-cancel';
  cancel.textContent = 'Отменить';

  const confirm = options.ownerDocument.createElement('button');
  confirm.type = 'button';
  confirm.className = 'confirm-ok';
  confirm.textContent = 'Закончить тест';

  const close = (restoreFocus = true): void => {
    overlay.remove();
    options.setBackgroundInert(false);
    if (restoreFocus && options.canRestoreFocus()) {
      options.restoreFocusTarget.focus();
    }
  };

  cancel.addEventListener('click', () => {
    options.onCancel();
  });
  confirm.addEventListener('click', () => {
    options.onConfirm();
  });

  confirmActions.append(cancel, confirm);
  dialog.append(title, message, count, confirmActions);
  overlay.append(dialog);
  options.setBackgroundInert(true);
  options.wrapper.append(overlay);
  confirm.focus();

  return { overlay, close };
}
