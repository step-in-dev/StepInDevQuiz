export const playerStyles = `
:host {
  --bg: #f7f4ee;
  --ink: #0a3d38;
  --muted: #5a6f6c;
  --teal: #0d5c56;
  --mustard: #e0a825;
  --surface: #fffefb;
  --border: #c5d4d1;
  --border-strong: #9bb8b3;
  --wash: #e6f2f0;
  --track: #e4e0d8;
  --code-bg: #1a2e2c;
  --code-fg: #e7efed;
  --inline-bg: #e6f0ee;
  --code-inline-bg: #2a403c;
  --disabled-fg: #8a9a97;
  --disabled-border: #d0d8d5;
  --disabled-bg: #f3f1ec;
  --match-bg: #f3f6f4;
  --placeholder-bg: #eef3f1;
  --shadow: rgba(10, 61, 56, 0.08);
  --shadow-strong: rgba(10, 61, 56, 0.16);
  --radius-card: 0.45rem;
  --radius-control: 0.35rem;
  --radius-code: 0.35rem;
  --radius-chip: 0.2rem;

  display: block;
  box-sizing: border-box;
  min-height: 100vh;
  font-family: system-ui, sans-serif;
  color: var(--ink);
  line-height: 1.5;
  background: var(--bg);
}

.player {
  box-sizing: border-box;
  max-width: 44rem;
  margin: 0 auto;
  padding: 1.5rem 1.1rem 2.25rem;
}

@media (max-width: 40rem) {
  .player {
    padding-inline: 4px;
  }
}

h1 {
  font-size: 1.55rem;
  font-weight: 650;
  margin: 0 0 0.85rem;
  letter-spacing: -0.02em;
}

.progress-header {
  display: grid;
  gap: 0.45rem;
  margin: 0 0 1rem;
}

.progress {
  margin: 0;
  color: var(--muted);
  font-size: 0.95rem;
}

.progress-track {
  height: 0.4rem;
  background: var(--track);
  border-radius: 999px;
  overflow: hidden;
}

.progress-fill {
  height: 100%;
  width: 0;
  background: var(--mustard);
  border-radius: inherit;
}

fieldset {
  border: 1px solid var(--border);
  border-radius: var(--radius-card);
  margin: 0;
  padding: 1.25rem 1.2rem 1.3rem;
  background: var(--surface);
  box-shadow: 0 1px 2px var(--shadow), 0 10px 28px var(--shadow);
}

.visually-hidden {
  position: absolute;
  width: 1px;
  height: 1px;
  padding: 0;
  margin: -1px;
  overflow: hidden;
  clip: rect(0, 0, 0, 0);
  white-space: nowrap;
  border: 0;
}

.prompt {
  margin: 0;
  font-weight: 400;
  white-space: pre-wrap;
}

.prompt p {
  margin: 0;
  white-space: pre-wrap;
}

.prompt-ask {
  margin-top: 0.9rem;
  font-size: 1.05rem;
  line-height: 1.5;
}

.prompt pre,
.choices pre,
.steps pre,
.matches pre {
  margin: 0.75rem 0 0;
  padding: 0.9rem 1rem;
  font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace;
  font-weight: 400;
  font-size: 0.98em;
  line-height: 1.5;
  background: var(--code-bg);
  color: var(--code-fg);
  border-radius: var(--radius-code);
  overflow-x: auto;
  white-space: pre;
}

.prompt pre:first-child,
.choices pre:first-child,
.steps pre:first-child,
.matches pre:first-child {
  margin-top: 0;
}

.choices,
.steps,
.matches {
  display: grid;
  gap: 0.5rem;
  margin-top: 0.85rem;
}

.matches {
  position: relative;
  gap: 0.5rem;
}

.steps {
  position: relative;
}

.step {
  display: flex;
  gap: 0.65rem;
  align-items: flex-start;
  padding: 0.7rem 0.8rem;
  border: 1px solid var(--border);
  border-radius: var(--radius-control);
  background: var(--surface);
  cursor: grab;
  touch-action: none;
  user-select: none;
}

.step:hover {
  background: var(--wash);
  border-color: var(--border-strong);
}

.step.is-dragging {
  z-index: 2;
  cursor: grabbing;
  pointer-events: none;
  background: var(--wash);
  border-color: var(--teal);
  box-shadow: 0 8px 22px var(--shadow-strong);
}

.step-placeholder {
  box-sizing: border-box;
  border: 1px dashed var(--border-strong);
  border-radius: var(--radius-control);
  background: var(--placeholder-bg);
  pointer-events: none;
}

.step-rail {
  display: flex;
  align-items: center;
  gap: 0.4rem;
  flex: 0 0 auto;
  align-self: center;
  color: var(--muted);
}

.step-grip {
  font-size: 1.05rem;
  line-height: 1;
  letter-spacing: 0.02em;
  color: var(--mustard);
}

.choices pre,
.steps pre,
.matches pre {
  flex: 1;
  min-width: 0;
}

.choice-text {
  flex: 1;
  min-width: 0;
  white-space: pre-wrap;
}

.choices span,
.steps span,
.matches span {
  white-space: pre-wrap;
}

.inline {
  font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace;
  font-weight: 400;
  font-size: 0.95em;
  background: var(--inline-bg);
  color: var(--ink);
  border-radius: var(--radius-chip);
  padding: 0.08em 0.35em;
}

.prompt pre .inline,
.choices pre .inline,
.steps pre .inline,
.matches pre .inline {
  background: var(--code-inline-bg);
  color: var(--code-fg);
}

label {
  display: flex;
  gap: 0.65rem;
  align-items: center;
  cursor: pointer;
  padding: 0.7rem 0.8rem;
  border: 1px solid var(--border);
  border-radius: var(--radius-control);
  background: var(--surface);
}

label > input {
  flex-shrink: 0;
  margin: 0;
}

label:hover {
  background: var(--wash);
  border-color: var(--border-strong);
}

label:has(input:checked) {
  background: var(--wash);
  border-color: var(--teal);
}

.actions {
  display: flex;
  flex-wrap: wrap;
  gap: 0.55rem;
  margin-top: 1.25rem;
}

button {
  background: var(--mustard);
  color: var(--ink);
  border: 0;
  border-radius: var(--radius-control);
  padding: 0.6rem 1rem;
  font: inherit;
  font-weight: 600;
  cursor: pointer;
}

.previous,
.next {
  background: var(--surface);
  color: var(--teal);
  border: 1.5px solid var(--teal);
}

button:disabled {
  opacity: 0.65;
  cursor: default;
}

.previous:disabled,
.next:disabled {
  color: var(--disabled-fg);
  border-color: var(--disabled-border);
  background: var(--disabled-bg);
  opacity: 1;
}

.match {
  display: grid;
  grid-template-columns: minmax(0, 1fr);
  gap: 0.25rem;
  padding: 0.45rem 0.7rem;
  border: 1px solid var(--border);
  border-radius: var(--radius-control);
  background: var(--match-bg);
}

.match-term {
  font-weight: 600;
}

.match-slot,
.match-pool {
  box-sizing: border-box;
  min-height: 2.35rem;
  border: 1.5px dashed var(--border-strong);
  border-radius: var(--radius-control);
  background: var(--placeholder-bg);
}

.match-slot {
  padding: 0.15rem;
  margin-left: 0.75rem;
}

.match-slot:has(.match-meaning) {
  border-style: solid;
  border-color: var(--border);
  background: var(--surface);
}

.match-pool {
  display: flex;
  flex-direction: column;
  gap: 0.4rem;
  padding: 0.4rem;
}

.match-slot.is-drop-target,
.match-pool.is-drop-target {
  border-color: var(--teal);
  background: var(--wash);
}

.match-meaning {
  display: flex;
  gap: 0.65rem;
  align-items: flex-start;
  padding: 0.45rem 0.7rem;
  border: 1px solid var(--border);
  border-radius: var(--radius-control);
  background: var(--surface);
  cursor: grab;
  touch-action: none;
  user-select: none;
}

.match-slot .match-meaning,
.match-pool .match-meaning {
  width: 100%;
  box-sizing: border-box;
}

.match-meaning:hover {
  background: var(--wash);
  border-color: var(--border-strong);
}

.match-meaning.is-dragging {
  z-index: 2;
  cursor: grabbing;
  pointer-events: none;
  background: var(--wash);
  border-color: var(--teal);
  box-shadow: 0 8px 22px var(--shadow-strong);
}

.match-placeholder {
  box-sizing: border-box;
  border: 1px dashed var(--border-strong);
  border-radius: var(--radius-control);
  background: var(--placeholder-bg);
  pointer-events: none;
}

select,
input[type="text"] {
  width: 100%;
  box-sizing: border-box;
  min-height: 2.75rem;
  padding: 0.7rem 0.8rem;
  font: inherit;
  border: 1px solid var(--border);
  border-radius: var(--radius-control);
  background: var(--surface);
}

input[type="text"] {
  margin-top: 0.85rem;
}

fieldset.correct {
  border-color: #2f7d32;
}

fieldset.incorrect {
  border-color: #b42318;
}

button:focus-visible,
input:focus-visible,
select:focus-visible,
.step:focus-visible,
.match-meaning:focus-visible {
  outline: 2px solid var(--teal);
  outline-offset: 2px;
}

input[type="text"]:focus-visible,
select:focus-visible {
  border-color: var(--teal);
}

.status {
  margin: 1rem 0 0;
  padding: 0.9rem 1rem;
  background: #e8f5e9;
  border: 1px solid #c8e6c9;
  border-radius: var(--radius-control);
  font-weight: 600;
}

.status[hidden] {
  display: none;
}

.error {
  background: #fdecec;
  border-color: #f5c2c0;
}
`;
