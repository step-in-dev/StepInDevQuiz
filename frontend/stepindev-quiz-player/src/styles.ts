export const playerStyles = `
:host {
  display: block;
  font-family: system-ui, sans-serif;
  color: #12202b;
  line-height: 1.5;
  background: #f3f6f9;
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
  color: #4a5d6a;
  font-size: 0.95rem;
}

.progress-track {
  height: 0.4rem;
  background: #dce4eb;
  border-radius: 999px;
  overflow: hidden;
}

.progress-fill {
  height: 100%;
  width: 0;
  background: #185fa5;
  border-radius: inherit;
}

fieldset {
  border: 1px solid #d5dee6;
  border-radius: 1rem;
  margin: 0;
  padding: 1.25rem 1.2rem 1.3rem;
  background: #fff;
  box-shadow: 0 1px 2px rgba(18, 32, 43, 0.05), 0 10px 28px rgba(18, 32, 43, 0.07);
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
  background: #1c2832;
  color: #e7eef4;
  border-radius: 0.65rem;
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
  border: 1px solid #d5dee6;
  border-radius: 0.65rem;
  background: #fff;
  cursor: grab;
  touch-action: none;
  user-select: none;
}

.step:hover {
  background: #f4f8fb;
  border-color: #bcd0e0;
}

.step.is-dragging {
  z-index: 2;
  cursor: grabbing;
  pointer-events: none;
  background: #e8f1fa;
  border-color: #185fa5;
  box-shadow: 0 8px 22px rgba(18, 32, 43, 0.16);
}

.step-placeholder {
  box-sizing: border-box;
  border: 1px dashed #bcd0e0;
  border-radius: 0.65rem;
  background: #eef3f7;
  pointer-events: none;
}

.step pre,
.step code {
  touch-action: auto;
  user-select: text;
}

.step-rail {
  display: flex;
  align-items: center;
  gap: 0.4rem;
  flex: 0 0 auto;
  align-self: center;
  color: #4a5d6a;
}

.step-grip {
  font-size: 1.05rem;
  line-height: 1;
  letter-spacing: 0.02em;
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
  background: #e8eef4;
  color: #12202b;
  border-radius: 0.3rem;
  padding: 0.08em 0.35em;
}

.prompt pre .inline,
.choices pre .inline,
.steps pre .inline,
.matches pre .inline {
  background: #2c3d4a;
  color: #e7eef4;
}

label {
  display: flex;
  gap: 0.65rem;
  align-items: flex-start;
  cursor: pointer;
  padding: 0.7rem 0.8rem;
  border: 1px solid #d5dee6;
  border-radius: 0.65rem;
  background: #fff;
}

label:hover {
  background: #f4f8fb;
  border-color: #bcd0e0;
}

label:has(input:checked) {
  background: #e8f1fa;
  border-color: #185fa5;
}

.actions {
  display: flex;
  flex-wrap: wrap;
  gap: 0.55rem;
  margin-top: 1.25rem;
}

button {
  background: #185fa5;
  color: #fff;
  border: 0;
  border-radius: 0.55rem;
  padding: 0.6rem 1rem;
  font: inherit;
  font-weight: 600;
  cursor: pointer;
}

.previous,
.next {
  background: #fff;
  color: #185fa5;
  border: 1.5px solid #185fa5;
}

button:disabled {
  opacity: 0.65;
  cursor: default;
}

.previous:disabled,
.next:disabled {
  color: #7a8b97;
  border-color: #c5d0d9;
  background: #f7f9fb;
  opacity: 1;
}

.match {
  display: grid;
  grid-template-columns: minmax(0, 1fr);
  gap: 0.25rem;
  padding: 0.45rem 0.7rem;
  border: 1px solid #d5dee6;
  border-radius: 0.65rem;
  background: #f7fafc;
}

.match-term {
  font-weight: 600;
}

.match-slot,
.match-pool {
  box-sizing: border-box;
  min-height: 2.35rem;
  border: 1.5px dashed #bcd0e0;
  border-radius: 0.55rem;
  background: #eef3f7;
}

.match-slot {
  padding: 0.15rem;
  margin-left: 0.75rem;
}

.match-slot:has(.match-meaning) {
  border-style: solid;
  border-color: #d5dee6;
  background: #fff;
}

.match-pool {
  display: flex;
  flex-direction: column;
  gap: 0.4rem;
  padding: 0.4rem;
}

.match-slot.is-drop-target,
.match-pool.is-drop-target {
  border-color: #185fa5;
  background: #e8f1fa;
}

.match-meaning {
  display: flex;
  gap: 0.65rem;
  align-items: flex-start;
  padding: 0.45rem 0.7rem;
  border: 1px solid #d5dee6;
  border-radius: 0.55rem;
  background: #fff;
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
  background: #f4f8fb;
  border-color: #bcd0e0;
}

.match-meaning.is-dragging {
  z-index: 2;
  cursor: grabbing;
  pointer-events: none;
  background: #e8f1fa;
  border-color: #185fa5;
  box-shadow: 0 8px 22px rgba(18, 32, 43, 0.16);
}

.match-placeholder {
  box-sizing: border-box;
  border: 1px dashed #bcd0e0;
  border-radius: 0.65rem;
  background: #eef3f7;
  pointer-events: none;
}

.match-meaning pre,
.match-meaning code {
  touch-action: auto;
  user-select: text;
}

select,
input[type="text"] {
  width: 100%;
  box-sizing: border-box;
  min-height: 2.75rem;
  padding: 0.7rem 0.8rem;
  font: inherit;
  border: 1px solid #d5dee6;
  border-radius: 0.65rem;
  background: #fff;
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
  outline: 2px solid #185fa5;
  outline-offset: 2px;
}

input[type="text"]:focus-visible,
select:focus-visible {
  border-color: #185fa5;
}

.status {
  margin: 1rem 0 0;
  padding: 0.9rem 1rem;
  background: #e8f5e9;
  border: 1px solid #c8e6c9;
  border-radius: 0.7rem;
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
