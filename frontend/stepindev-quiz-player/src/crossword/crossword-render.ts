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
  state: CrosswordPlayState,
  onChange: (next: CrosswordPlayState) => void,
): RenderCrosswordHandle {
  root.innerHTML = '';
  const ownerDocument = root.ownerDocument;
  const style = ownerDocument.createElement('style');
  style.textContent = crosswordStyles;

  const host = ownerDocument.createElement('div');
  host.className = 'crossword';
  host.tabIndex = 0;

  const title = ownerDocument.createElement('h1');
  title.textContent = state.document.title;

  const progressHeader = ownerDocument.createElement('div');
  progressHeader.className = 'progress-header';
  const progressRow = ownerDocument.createElement('div');
  progressRow.className = 'progress-row';
  const progress = ownerDocument.createElement('p');
  progress.className = 'progress';
  const { solved, total } = solvedCount(state);
  progress.textContent = `${solved} из ${total} слов`;
  progressRow.append(progress);
  const track = ownerDocument.createElement('div');
  track.className = 'progress-track';
  const fill = ownerDocument.createElement('div');
  fill.className = 'progress-fill';
  fill.style.width = total === 0 ? '0%' : `${(solved / total) * 100}%`;
  track.append(fill);
  progressHeader.append(progressRow, track);

  const current = activeWord(state);
  const banner = ownerDocument.createElement('div');
  banner.className = 'clue-banner';
  const prev = ownerDocument.createElement('button');
  prev.type = 'button';
  prev.className = 'clue-nav';
  prev.textContent = '‹';
  prev.setAttribute('aria-label', 'Предыдущее слово');
  prev.addEventListener('click', (event) => {
    event.preventDefault();
    onChange(nextIncompleteWord(state, true));
  });
  const bannerText = ownerDocument.createElement('p');
  bannerText.className = 'clue-banner-text';
  if (current) {
    const meta = ownerDocument.createElement('span');
    meta.className = 'clue-banner-meta';
    meta.textContent = `${current.number} ${directionLabel(current.direction)} · `;
    bannerText.append(meta);
    appendChoiceText(ownerDocument, bannerText, current.clue);
    const length = ownerDocument.createElement('span');
    length.className = 'clue-banner-meta';
    length.textContent = ` (${current.answer.length})`;
    bannerText.append(length);
  }
  const next = ownerDocument.createElement('button');
  next.type = 'button';
  next.className = 'clue-nav';
  next.textContent = '›';
  next.setAttribute('aria-label', 'Следующее слово');
  next.addEventListener('click', (event) => {
    event.preventDefault();
    onChange(nextIncompleteWord(state, false));
  });
  banner.append(prev, bannerText, next);

  const layout = ownerDocument.createElement('div');
  layout.className = 'board-and-clues';
  layout.append(
    renderBoard(ownerDocument, state, onChange),
    renderClues(ownerDocument, state, onChange),
  );

  const actions = ownerDocument.createElement('div');
  actions.className = 'actions';
  const checkButton = actionButton(ownerDocument, 'check', 'Проверить', false, () =>
    onChange(check(state)),
  );
  const hintButton = actionButton(ownerDocument, 'hint', 'Подсказать букву', false, () =>
    onChange(hint(state)),
  );
  const clearButton = actionButton(ownerDocument, 'clear', 'Очистить', true, () =>
    onChange(clearPlay(state)),
  );
  actions.append(checkButton, hintButton, clearButton);

  const completion = ownerDocument.createElement('p');
  completion.className = 'status';
  completion.hidden = !isComplete(state);
  completion.textContent = 'Кроссворд разгадан!';

  host.append(title, progressHeader, banner, layout, actions, completion);

  const onKeyDown = (event: KeyboardEvent): void => {
    const nextState = handleKey(state, event);
    if (!nextState) {
      return;
    }

    event.preventDefault();
    onChange(nextState);
  };

  host.addEventListener('keydown', onKeyDown);
  root.append(style, host);

  return {
    dispose() {
      host.removeEventListener('keydown', onKeyDown);
    },
    focus() {
      host.focus({ preventScroll: true });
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
  onChange: (next: CrosswordPlayState) => void,
): HTMLElement {
  const wrap = ownerDocument.createElement('div');
  wrap.className = 'board-wrap';
  const board = ownerDocument.createElement('div');
  board.className = 'board';
  board.style.setProperty('--cols', String(state.document.columns));
  board.style.gridTemplateColumns = `repeat(${state.document.columns}, minmax(0, 1fr))`;
  const current = activeWord(state);
  const activeCells = new Set(current?.cells.map((cell) => `${cell.row},${cell.column}`) ?? []);

  for (let row = 0; row < state.document.rows; row += 1) {
    for (let column = 0; column < state.document.columns; column += 1) {
      const cell = state.cells[row]![column];
      const button = ownerDocument.createElement('button');
      button.type = 'button';
      button.className = 'cell';
      button.dataset.row = String(row);
      button.dataset.column = String(column);
      if (!cell) {
        button.classList.add('block');
        button.tabIndex = -1;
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
      letter.textContent = state.letters[row]![column]!;
      button.append(letter);

      if (cell.hyphen) {
        button.classList.add('hyphen');
      }

      if (activeCells.has(`${row},${column}`)) {
        button.classList.add('active-word');
      }

      if (state.cursor.row === row && state.cursor.column === column) {
        button.classList.add('cursor');
      }

      const mark = state.marks[row]![column];
      if (mark) {
        button.classList.add(mark);
      }

      if (state.hinted[row]![column]) {
        button.classList.add('hinted');
      }

      button.addEventListener('click', (event) => {
        event.preventDefault();
        onChange(clickCell(state, row, column));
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
  onChange: (next: CrosswordPlayState) => void,
): HTMLElement {
  const lists = ownerDocument.createElement('div');
  lists.className = 'clue-lists';
  lists.append(
    renderClueGroup(ownerDocument, state, 'across', 'По горизонтали', onChange),
    renderClueGroup(ownerDocument, state, 'down', 'По вертикали', onChange),
  );
  return lists;
}

function renderClueGroup(
  ownerDocument: globalThis.Document,
  state: CrosswordPlayState,
  direction: 'across' | 'down',
  heading: string,
  onChange: (next: CrosswordPlayState) => void,
): HTMLElement {
  const group = ownerDocument.createElement('section');
  group.className = 'clue-group';
  const title = ownerDocument.createElement('h2');
  title.textContent = heading;
  group.append(title);

  const current = activeWord(state);
  for (const word of state.words.filter((item) => item.direction === direction)) {
    const item = ownerDocument.createElement('button');
    item.type = 'button';
    item.className = 'clue-item';
    item.dataset.clue = word.key;
    if (current?.key === word.key) {
      item.classList.add('is-active');
    }

    const solved = wordSolved(state, word);
    if (solved) {
      item.classList.add('is-solved');
    }

    const number = ownerDocument.createElement('span');
    number.className = 'clue-number';
    number.textContent = String(word.number);
    item.append(number, createPrompt(ownerDocument, word.clue));
    if (solved) {
      const mark = ownerDocument.createElement('span');
      mark.className = 'clue-check';
      mark.textContent = '✓';
      mark.setAttribute('aria-hidden', 'true');
      item.append(mark);
    }

    item.addEventListener('click', (event) => {
      event.preventDefault();
      onChange(selectWord(state, word.direction, word.number));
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

  if (event.key.length === 1) {
    const next = typeLetter(state, event.key);
    return next === state ? null : next;
  }

  return null;
}
