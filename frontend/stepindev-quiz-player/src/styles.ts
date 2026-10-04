export const playerStyles = `
:host {
  display: block;
  font-family: system-ui, sans-serif;
  color: #12202b;
  line-height: 1.45;
}

.player {
  box-sizing: border-box;
  max-width: 44rem;
  margin: 0 auto;
  padding: 1.25rem 1rem 2rem;
}

h1 {
  font-size: 1.5rem;
  font-weight: 650;
  margin: 0 0 0.5rem;
}

.progress {
  margin: 0 0 1rem;
  color: #4a5d6a;
}

fieldset {
  border: 1px solid #d5dee6;
  border-radius: 0.75rem;
  margin: 0;
  padding: 0.9rem 1rem 1rem;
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
  font-weight: 600;
  white-space: pre-wrap;
}

.prompt p {
  margin: 0;
  white-space: pre-wrap;
}

.prompt pre,
.choices pre {
  margin: 0.5rem 0 0;
  padding: 0.65rem 0.75rem;
  font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace;
  font-weight: 400;
  font-size: 0.95em;
  background: #eef2f5;
  border-radius: 0.45rem;
  overflow-x: auto;
  white-space: pre;
}

.prompt pre:first-child,
.choices pre:first-child {
  margin-top: 0;
}

.choices {
  display: grid;
  gap: 0.45rem;
  margin-top: 0.35rem;
}

.choices pre {
  flex: 1;
  min-width: 0;
}

.choices span {
  white-space: pre-wrap;
}

.inline {
  font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace;
  font-weight: 400;
  font-size: 0.95em;
  background: #eef2f5;
  border-radius: 0.25rem;
  padding: 0.05em 0.3em;
}

label {
  display: flex;
  gap: 0.55rem;
  align-items: flex-start;
  cursor: pointer;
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
  padding: 0.55rem 0.9rem;
  font: inherit;
  font-weight: 600;
  cursor: pointer;
}

button:disabled {
  opacity: 0.65;
  cursor: default;
}

input[type="text"] {
  width: 100%;
  box-sizing: border-box;
  margin-top: 0.35rem;
  padding: 0.45rem 0.55rem;
  font: inherit;
  border: 1px solid #d5dee6;
  border-radius: 0.45rem;
}

fieldset.correct {
  border-color: #2f7d32;
}

fieldset.incorrect {
  border-color: #b42318;
}

button:focus-visible,
input:focus-visible {
  outline: 2px solid #185fa5;
  outline-offset: 2px;
}

.status {
  margin: 0.9rem 0 0;
  padding: 0.75rem 0.85rem;
  background: #eef6ee;
  border-radius: 0.55rem;
}

.status[hidden] {
  display: none;
}

.error {
  background: #fdecec;
}
`;
