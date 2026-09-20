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
  margin: 0 0 1.25rem;
}

ol {
  margin: 0;
  padding: 0;
  list-style: none;
  display: grid;
  gap: 1.25rem;
}

fieldset {
  border: 1px solid #d5dee6;
  border-radius: 0.75rem;
  margin: 0;
  padding: 0.9rem 1rem 1rem;
}

legend {
  padding: 0 0.35rem;
  font-weight: 600;
}

.choices {
  display: grid;
  gap: 0.45rem;
  margin-top: 0.35rem;
}

label {
  display: flex;
  gap: 0.55rem;
  align-items: flex-start;
  cursor: pointer;
}

button {
  margin-top: 1.25rem;
  background: #185fa5;
  color: #fff;
  border: 0;
  border-radius: 0.55rem;
  padding: 0.55rem 0.9rem;
  font: inherit;
  font-weight: 600;
  cursor: pointer;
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
