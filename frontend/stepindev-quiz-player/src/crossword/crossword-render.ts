import { appendChoiceText, createPrompt } from '../player/prompt-dom';
import crosswordStyles from './crossword.css';
import {
  activeWord,
  backspace,
  type CrosswordPlayState,
  check,
  clearPlay,
  clickCell,
  directionLabel,
  hint,
  isComplete,
  moveArrow,
  nextIncompleteWord,
  nextWord,
  normalizeTypedChar,
  selectWord,
  solvedCount,
  toggleDirection,
  typeLetter,
  wordSolved,
} from './crossword-state';

export interface RenderCrosswordHandle {
  dispose: () => void;
  focus: () => void;
}

export function renderCrossword(
  root: ShadowRoot,
  initial: CrosswordPlayState,
  onChange: (next: CrosswordPlayState) => void,
): RenderCrosswordHandle {
  let current = initial;
  root.innerHTML = '';
  const ownerDocument = root.ownerDocument;
  const style = ownerDocument.createElement('style');
  style.textContent = crosswordStyles;

  const host = ownerDocument.createElement('div');
  host.className = 'crossword';

  const input = ownerDocument.createElement('input');
  input.className = 'letter-input';
  input.type = 'text';
  input.autocomplete = 'off';
  input.setAttribute('autocapitalize', 'characters');
  input.setAttribute('autocorrect', 'off');
  input.setAttribute('spellcheck', 'false');
  input.setAttribute('inputmode', 'text');
  input.setAttribute('aria-label', 'Буква');
  input.setAttribute('enterkeyhint', 'done');

  const title = ownerDocument.createElement('h1');
  title.textContent = current.document.title;

  const progressHeader = ownerDocument.createElement('div');
  progressHeader.className = 'progress-header';
  const progressRow = ownerDocument.createElement('div');
  progressRow.className = 'progress-row';
  const progress = ownerDocument.createElement('p');
  progress.className = 'progress';
  progressRow.append(progress);
  const track = ownerDocument.createElement('div');
  track.className = 'progress-track';
  const fill = ownerDocument.createElement('div');
  fill.className = 'progress-fill';
  track.append(fill);
  progressHeader.append(progressRow, track);

  const banner = ownerDocument.createElement('div');
  banner.className = 'clue-banner';
  const prev = ownerDocument.createElement('button');
  prev.type = 'button';
  prev.className = 'clue-nav';
  prev.textContent = '‹';
  prev.setAttribute('aria-label', 'Предыдущее слово');
  prev.addEventListener('click', (event) => {
    event.preventDefault();
    commit(nextWord(current, true));
    input.focus({ preventScroll: true });
  });
  const bannerText = ownerDocument.createElement('p');
  bannerText.className = 'clue-banner-text';
  const next = ownerDocument.createElement('button');
  next.type = 'button';
  next.className = 'clue-nav';
  next.textContent = '›';
  next.setAttribute('aria-label', 'Следующее слово');
  next.addEventListener('click', (event) => {
    event.preventDefault();
    commit(nextWord(current, false));
    input.focus({ preventScroll: true });
  });
  banner.append(prev, bannerText, next);

  const layout = ownerDocument.createElement('div');
  layout.className = 'board-and-clues';
  const boardWrap = renderBoard(ownerDocument, current, (row, column) => {
    commit(clickCell(current, row, column));
    input.focus({ preventScroll: true });
  });
  const clues = renderClues(ownerDocument, current, (direction, number) => {
    commit(selectWord(current, direction, number));
    input.focus({ preventScroll: true });
  });
  layout.append(boardWrap, clues);

  const actions = ownerDocument.createElement('div');
  actions.className = 'actions';
  const checkButton = actionButton(ownerDocument, 'check', 'Проверить', false, () =>
    commit(check(current)),
  );
  const hintButton = actionButton(ownerDocument, 'hint', 'Подсказать букву', false, () => {
    commit(hint(current));
    input.focus({ preventScroll: true });
  });
  const clearButton = actionButton(ownerDocument, 'clear', 'Очистить', true, () => {
    commit(clearPlay(current));
    input.focus({ preventScroll: true });
  });
  actions.append(checkButton, hintButton, clearButton);

  const completion = ownerDocument.createElement('p');
  completion.className = 'status';
  completion.textContent = 'Кроссворд разгадан!';

  host.append(title, progressHeader, banner, layout, actions, completion);
  const board = boardWrap.querySelector('.board');
  if (board instanceof HTMLElement) {
    board.append(input);
  }

  let ignoreNextDelete = false;
  let pendingInsertId = 0;
  const pendingInserts: Array<{
    id: number;
    text: string;
    timer: ReturnType<typeof setTimeout>;
  }> = [];

  const onKeyDown = (event: KeyboardEvent): void => {
    if (event.key.length === 1 && event.key !== ' ') {
      return;
    }

    const nextState = handleKey(current, event);
    if (!nextState) {
      return;
    }

    event.preventDefault();
    if (event.key === 'Backspace') {
      ignoreNextDelete = true;
    }

    commit(nextState);
  };

  const onBeforeInput = (event: InputEvent): void => {
    if (event.inputType.startsWith('insert') && event.data) {
      event.preventDefault();
      rememberInsert(event.data);
      commit(typeInto(current, event.data));
      return;
    }

    if (event.inputType.startsWith('delete')) {
      event.preventDefault();
      if (ignoreNextDelete) {
        ignoreNextDelete = false;
        return;
      }

      commit(backspace(current));
    }
  };

  const onInput = (): void => {
    const typed = input.value;
    input.value = '';
    ignoreNextDelete = false;
    if (!typed) {
      return;
    }

    if (consumePendingInsert(typed)) {
      return;
    }

    commit(typeInto(current, typed));
  };

  const onInputPointerDown = (): void => {
    if (root.activeElement === input) {
      commit(clickCell(current, current.cursor.row, current.cursor.column));
    }
  };

  const onInputClick = (event: MouseEvent): void => {
    event.preventDefault();
  };

  input.addEventListener('keydown', onKeyDown);
  input.addEventListener('beforeinput', onBeforeInput);
  input.addEventListener('input', onInput);
  input.addEventListener('pointerdown', onInputPointerDown);
  input.addEventListener('click', onInputClick);
  const resizeObserver =
    board instanceof HTMLElement && typeof ResizeObserver === 'function'
      ? new ResizeObserver(() => syncLetterInput())
      : null;
  if (board instanceof HTMLElement) {
    resizeObserver?.observe(board);
  }

  root.append(style, host);
  patch();

  function rememberInsert(raw: string): void {
    const id = ++pendingInsertId;
    const timer = globalThis.setTimeout(() => {
      const index = pendingInserts.findIndex((item) => item.id === id);
      if (index >= 0) {
        pendingInserts.splice(index, 1);
      }
    }, 50);
    pendingInserts.push({ id, text: raw, timer });
  }

  function consumePendingInsert(raw: string): boolean {
    const index = pendingInserts.findIndex((item) => sameTypedText(raw, item.text));
    if (index < 0) {
      return false;
    }

    globalThis.clearTimeout(pendingInserts[index]!.timer);
    pendingInserts.splice(index, 1);
    return true;
  }

  function commit(nextState: CrosswordPlayState): void {
    if (nextState === current) {
      return;
    }

    const moved =
      nextState.cursor.row !== current.cursor.row ||
      nextState.cursor.column !== current.cursor.column;
    current = nextState;
    patch(moved);
    onChange(nextState);
  }

  function patch(scrollCursor = false): void {
    const { solved, total } = solvedCount(current);
    progress.textContent = `${solved} из ${total} слов`;
    fill.style.width = total === 0 ? '0%' : `${(solved / total) * 100}%`;
    completion.hidden = !isComplete(current);
    patchBanner();
    patchBoard();
    patchClues();
    syncLetterInput(scrollCursor);
  }

  function patchBanner(): void {
    bannerText.replaceChildren();
    const word = activeWord(current);
    if (!word) {
      return;
    }

    const meta = ownerDocument.createElement('span');
    meta.className = 'clue-banner-meta';
    meta.textContent = `${word.number} ${directionLabel(word.direction)} · `;
    bannerText.append(meta);
    appendChoiceText(ownerDocument, bannerText, word.clue);
    const length = ownerDocument.createElement('span');
    length.className = 'clue-banner-meta';
    length.textContent = ` (${word.answer.length})`;
    bannerText.append(length);
  }

  function patchBoard(): void {
    const word = activeWord(current);
    const activeCells = new Set(word?.cells.map((cell) => `${cell.row},${cell.column}`) ?? []);
    const buttons = boardWrap.querySelectorAll<HTMLButtonElement>('.cell[data-row]');
    for (const button of buttons) {
      const row = Number(button.dataset.row);
      const column = Number(button.dataset.column);
      const cell = current.cells[row]?.[column];
      if (!cell) {
        continue;
      }

      const letter = button.querySelector('.cell-letter');
      if (letter) {
        letter.textContent = current.letters[row]![column]!;
      }

      button.classList.toggle('active-word', activeCells.has(`${row},${column}`));
      button.classList.toggle(
        'cursor',
        current.cursor.row === row && current.cursor.column === column,
      );
      button.classList.toggle('correct', current.marks[row]![column] === 'correct');
      button.classList.toggle('wrong', current.marks[row]![column] === 'wrong');
      button.classList.toggle('hinted', current.hinted[row]![column] === true);
    }
  }

  function patchClues(): void {
    const word = activeWord(current);
    for (const item of clues.querySelectorAll<HTMLButtonElement>('.clue-item')) {
      const key = item.dataset.clue;
      const clueWord = current.words.find((entry) => entry.key === key);
      if (!clueWord) {
        continue;
      }

      const solved = wordSolved(current, clueWord);
      item.classList.toggle('is-active', word?.key === clueWord.key);
      item.classList.toggle('is-solved', solved);
      let mark = item.querySelector('.clue-check');
      if (solved && !mark) {
        mark = ownerDocument.createElement('span');
        mark.className = 'clue-check';
        mark.textContent = '✓';
        mark.setAttribute('aria-hidden', 'true');
        item.append(mark);
      } else if (!solved && mark) {
        mark.remove();
      }
    }
  }

  function syncLetterInput(scrollCursor = false): void {
    const button = boardWrap.querySelector<HTMLElement>(
      `.cell[data-row="${current.cursor.row}"][data-column="${current.cursor.column}"]`,
    );
    if (!button) {
      return;
    }

    input.style.left = `${button.offsetLeft}px`;
    input.style.top = `${button.offsetTop}px`;
    input.style.width = `${button.offsetWidth}px`;
    input.style.height = `${button.offsetHeight}px`;
    const clearance = Math.ceil(banner.getBoundingClientRect().height) + 8;
    button.style.scrollMarginTop = `${clearance}px`;
    if (!scrollCursor) {
      return;
    }

    if (typeof button.scrollIntoView === 'function') {
      button.scrollIntoView({ block: 'nearest', inline: 'nearest' });
      if (button.getBoundingClientRect().top < banner.getBoundingClientRect().bottom) {
        button.scrollIntoView({ block: 'start', inline: 'nearest' });
      }
    }

    const overlap = banner.getBoundingClientRect().bottom - button.getBoundingClientRect().top;
    if (overlap > 0) {
      globalThis.scrollBy(0, overlap + 8);
    }
  }

  return {
    dispose() {
      for (const item of pendingInserts) {
        globalThis.clearTimeout(item.timer);
      }
      pendingInserts.length = 0;
      resizeObserver?.disconnect();
      input.removeEventListener('keydown', onKeyDown);
      input.removeEventListener('beforeinput', onBeforeInput);
      input.removeEventListener('input', onInput);
      input.removeEventListener('pointerdown', onInputPointerDown);
      input.removeEventListener('click', onInputClick);
    },
    focus() {
      input.focus({ preventScroll: true });
      syncLetterInput(true);
    },
  };
}

export function renderCrosswordError(root: ShadowRoot, message: string): void {
  root.innerHTML = '';
  const style = root.ownerDocument.createElement('style');
  style.textContent = crosswordStyles;
  const status = root.ownerDocument.createElement('p');
  status.className = 'status error';
  status.textContent = message;
  const wrapper = root.ownerDocument.createElement('div');
  wrapper.className = 'crossword';
  wrapper.append(status);
  root.append(style, wrapper);
}

function renderBoard(
  ownerDocument: globalThis.Document,
  state: CrosswordPlayState,
  onCell: (row: number, column: number) => void,
): HTMLElement {
  const wrap = ownerDocument.createElement('div');
  wrap.className = 'board-wrap';
  const board = ownerDocument.createElement('div');
  board.className = 'board';
  board.style.setProperty('--cols', String(state.document.columns));

  for (let row = 0; row < state.document.rows; row += 1) {
    for (let column = 0; column < state.document.columns; column += 1) {
      const cell = state.cells[row]![column];
      const button = ownerDocument.createElement('button');
      button.type = 'button';
      button.className = 'cell';
      button.tabIndex = -1;
      button.dataset.row = String(row);
      button.dataset.column = String(column);
      if (!cell) {
        button.classList.add('block');
        button.disabled = true;
        board.append(button);
        continue;
      }

      if (cell.number !== null) {
        const number = ownerDocument.createElement('span');
        number.className = 'cell-number';
        number.textContent = String(cell.number);
        button.append(number);
      }

      const letter = ownerDocument.createElement('span');
      letter.className = 'cell-letter';
      button.append(letter);

      if (cell.hyphen) {
        button.classList.add('hyphen');
      }

      button.addEventListener('click', (event) => {
        event.preventDefault();
        onCell(row, column);
      });
      board.append(button);
    }
  }

  wrap.append(board);
  return wrap;
}

function renderClues(
  ownerDocument: globalThis.Document,
  state: CrosswordPlayState,
  onSelect: (direction: 'across' | 'down', number: number) => void,
): HTMLElement {
  const lists = ownerDocument.createElement('div');
  lists.className = 'clue-lists';
  lists.append(
    renderClueGroup(ownerDocument, state, 'across', 'По горизонтали', onSelect),
    renderClueGroup(ownerDocument, state, 'down', 'По вертикали', onSelect),
  );
  return lists;
}

function renderClueGroup(
  ownerDocument: globalThis.Document,
  state: CrosswordPlayState,
  direction: 'across' | 'down',
  heading: string,
  onSelect: (direction: 'across' | 'down', number: number) => void,
): HTMLElement {
  const group = ownerDocument.createElement('section');
  group.className = 'clue-group';
  const title = ownerDocument.createElement('h2');
  title.textContent = heading;
  group.append(title);

  for (const word of state.words.filter((item) => item.direction === direction)) {
    const item = ownerDocument.createElement('button');
    item.type = 'button';
    item.className = 'clue-item';
    item.dataset.clue = word.key;
    const number = ownerDocument.createElement('span');
    number.className = 'clue-number';
    number.textContent = String(word.number);
    item.append(number, createPrompt(ownerDocument, word.clue));
    item.addEventListener('click', (event) => {
      event.preventDefault();
      onSelect(word.direction, word.number);
    });
    group.append(item);
  }

  return group;
}

function actionButton(
  ownerDocument: globalThis.Document,
  action: string,
  label: string,
  secondary: boolean,
  onClick: () => void,
): HTMLButtonElement {
  const button = ownerDocument.createElement('button');
  button.type = 'button';
  button.dataset.action = action;
  button.textContent = label;
  if (secondary) {
    button.className = 'secondary';
  }

  button.addEventListener('click', (event) => {
    event.preventDefault();
    onClick();
  });
  return button;
}

function typeInto(state: CrosswordPlayState, raw: string): CrosswordPlayState {
  let next = state;
  for (const ch of raw) {
    next = typeLetter(next, ch);
  }

  return next;
}

function sameTypedText(left: string, right: string): boolean {
  const expected = typedText(left);
  return expected.length > 0 && expected === typedText(right);
}

function typedText(raw: string): string {
  return [...raw]
    .map((ch) => normalizeTypedChar(ch))
    .filter((ch): ch is string => ch !== null)
    .join('');
}

function handleKey(state: CrosswordPlayState, event: KeyboardEvent): CrosswordPlayState | null {
  if (event.altKey || event.ctrlKey || event.metaKey) {
    return null;
  }

  if (event.key === ' ') {
    return toggleDirection(state);
  }

  if (event.key === 'Backspace') {
    return backspace(state);
  }

  if (event.key === 'Tab') {
    return nextIncompleteWord(state, event.shiftKey);
  }

  if (
    event.key === 'ArrowLeft' ||
    event.key === 'ArrowRight' ||
    event.key === 'ArrowUp' ||
    event.key === 'ArrowDown'
  ) {
    return moveArrow(state, event.key);
  }

  return null;
}
