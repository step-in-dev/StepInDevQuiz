# Student player

Vanilla TypeScript runtime for the student browser experience (quizzes, crosswords, touch-typing, and teacher class discussion). It is the only student UI.

The teacher editor is the Avalonia desktop app. It does not render student-facing tests or exercises.

Product overview (Russian): [root README](../../README.md). Full build, test, and architecture guide: [docs/DEVELOPMENT.md](../../docs/DEVELOPMENT.md).

## Why this package exists

The player runs behind the desktop app's in-process Kestrel host when students join a classroom session over LAN.

To avoid duplicating UI across frameworks or needing a separate frontend server, the player is vanilla TypeScript compiled to **one classic IIFE** so every host page loads it with a single `<script>` tag.

## Hosts

| Host | Custom element & purpose |
| --- | --- |
| Classroom quiz page (`/take/{code}`) | `<stepindev-quiz-session src="/api/quizzes/{code}">` collects ФИО / resumes an attempt, then mounts `<stepindev-player>`. |
| Classroom crossword page (`/take/{code}`) | `<stepindev-crossword src="/api/crosswords/{code}">` renders the interactive crossword grid and clues. |
| Classroom typing page (`/take/{code}`) | `<stepindev-typing-session src="/api/typing/texts/{code}">` mounts `<stepindev-typing>` directly in Practice mode or collects ФИО / submits attempts in Control mode. |
| Classroom typing catalog (`/take/{code}`) | `<stepindev-typing-catalog src="/api/typing/catalog/{code}">` lets students browse languages/categories and launch `<stepindev-typing>` for free practice. |
| Loopback class-discussion host (`/review/{quizId}`) | `<stepindev-quiz-review src="..." token="...">` served by `ReviewWebHost` on loopback for projector error review. |

## Commands

```bash
cd frontend/stepindev-quiz-player
corepack npm install
corepack npm test
corepack npm run typecheck
corepack npm run lint
corepack npm run build
```

`packageManager` is `npm@11.16.0`. Use Corepack so installs match.

`npm run build` syncs limit constants from C# (`src/attempt-limits.ts`) and writes:

- `dist/player.iife.js` — browser bundle (`format: iife`, no `import`)
- `dist/player.iife.js.gz` — pre-compressed level-9 gzip sibling served when the client accepts `gzip`
- `dist/shell.css` — join page and session gate styles (copied into host `wwwroot`)
- `dist/page-chrome.css` — page chrome for Take, crossword, typing, and review pages

Start reading at `src/main.ts`, which registers all seven custom elements: `<stepindev-player>`, `<stepindev-quiz-session>`, `<stepindev-crossword>`, `<stepindev-quiz-review>`, `<stepindev-typing>`, `<stepindev-typing-session>`, and `<stepindev-typing-catalog>`.

`src/` layout:

| Directory | Role |
| --- | --- |
| `player/` | `<stepindev-player>`: render, answers, practice check, timer, recovery storage |
| `session/` | `<stepindev-quiz-session>` gate and join-page CSS |
| `crossword/` | `<stepindev-crossword>` document, state, render |
| `typing/` | `<stepindev-typing>`, `<stepindev-typing-session>`, `<stepindev-typing-catalog>`, visual keyboard, and finger-zone guides |
| `review/` | `<stepindev-quiz-review>` class-discussion overlay |
| `test/` | Vitest harness (`mountEmbedded` and helpers) |
