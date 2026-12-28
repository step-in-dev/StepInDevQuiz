import { createPrompt } from '../player/prompt-dom';
import { activeWord, type CrosswordPlayState, wordSolved } from './crossword-state';

export interface CluesPanel {
  panel: HTMLElement;
  patch: (state: CrosswordPlayState) => void;
}

export function createCluesPanel(
  ownerDocument: globalThis.Document,
  initial: CrosswordPlayState,
  onSelect: (direction: 'across' | 'down', number: number) => void,
): CluesPanel {
  const panel = ownerDocument.createElement('div');
  panel.className = 'clues-panel';

  const list = renderClues(ownerDocument, initial, onSelect);
  list.id = 'crossword-clues';

  const toggle = ownerDocument.createElement('button');
  toggle.type = 'button';
  toggle.className = 'clues-toggle';
  toggle.setAttribute('aria-expanded', 'false');
  toggle.setAttribute('aria-controls', list.id);

  const label = ownerDocument.createElement('span');
  label.textContent = 'Вопросы';
  const chevron = ownerDocument.createElement('span');
  chevron.className = 'clues-toggle-chevron';
  chevron.textContent = '▾';
  chevron.setAttribute('aria-hidden', 'true');
  toggle.append(label, chevron);

  toggle.addEventListener('click', (event) => {
    event.preventDefault();
    const expanded = panel.classList.toggle('is-open');
    toggle.setAttribute('aria-expanded', String(expanded));
  });

  panel.append(toggle, list);

  let scrolledClueKey: string | null = null;

  function patch(state: CrosswordPlayState): void {
    const word = activeWord(state);
    let activeItem: HTMLButtonElement | undefined;
    for (const item of list.querySelectorAll<HTMLButtonElement>('.clue-item')) {
      const key = item.dataset.clue;
      const clueWord = state.words.find((entry) => entry.key === key);
      if (!clueWord) {
        continue;
      }

      const solved = wordSolved(state, clueWord);
      const isActive = word?.key === clueWord.key;
      item.classList.toggle('is-active', isActive);
      item.classList.toggle('is-solved', solved);
      if (isActive) {
        activeItem = item;
      }

      syncClueCheck(ownerDocument, item, solved);
    }

    scrolledClueKey = scrollActiveClue(list, activeItem, word?.key, scrolledClueKey);
  }

  return { panel, patch };
}

function syncClueCheck(
  ownerDocument: globalThis.Document,
  item: HTMLButtonElement,
  solved: boolean,
): void {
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

function scrollActiveClue(
  clues: HTMLElement,
  item: HTMLButtonElement | undefined,
  key: string | undefined,
  scrolledClueKey: string | null,
): string | null {
  if (!item || !key || key === scrolledClueKey) {
    return scrolledClueKey;
  }

  if (clues.scrollHeight <= clues.clientHeight) {
    return scrolledClueKey;
  }

  const listRect = clues.getBoundingClientRect();
  const itemRect = item.getBoundingClientRect();
  if (itemRect.top < listRect.top) {
    clues.scrollTop -= listRect.top - itemRect.top;
  } else if (itemRect.bottom > listRect.bottom) {
    clues.scrollTop += Math.min(itemRect.bottom - listRect.bottom, itemRect.top - listRect.top);
  }

  return key;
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
    item.append(number, createPrompt(ownerDocument, word.clue, { tables: false }));
    item.addEventListener('click', (event) => {
      event.preventDefault();
      onSelect(word.direction, word.number);
    });
    group.append(item);
  }

  return group;
}
