# Student player

Vanilla TypeScript runtime for **taking** a test. It is the only student UI.

The teacher editor is the Avalonia desktop app. It does not render questions for students.

Product modes and overall design: [root README](../../README.md).

## Why this package exists

The same program has to run behind the desktop app’s in-process Kestrel host when students join a classroom session.

A second framework would duplicate the question UI. This player is TypeScript compiled to **one classic IIFE** so the Take page can load it with a classic `<script>` tag.

## Hosts

| Host | How the player gets the test |
| --- | --- |
| Classroom Take page | `<stepindev-quiz-session src="/api/quizzes/{code}">` plus `player.iife.js`. The session element collects ФИО / resumes an attempt, then mounts `<stepindev-player>`. |
| Classroom crossword page | `<stepindev-crossword src="/api/crosswords/{code}">` plus the same `player.iife.js`. |
| Loopback class-discussion host | `<stepindev-quiz-review src="..." token="...">` plus the same `player.iife.js`. Served by `ReviewWebHost` on loopback for the teacher. |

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

`npm run build` writes:

- `dist/player.iife.js` — browser bundle (`format: iife`, no `import`)
- `dist/shell.css` — join page + session gate shell (copied into host `wwwroot`)
- `dist/page-chrome.css` — cream page chrome for the Take and crossword pages

Start reading at `src/main.ts` (registers `<stepindev-player>`, `<stepindev-quiz-session>`, `<stepindev-crossword>`, then `<stepindev-quiz-review>`).

`src/` layout:

| Directory | Role |
| --- | --- |
| `player/` | `<stepindev-player>`: render, answers, practice check, storage |
| `session/` | `<stepindev-quiz-session>` gate and join-page CSS |
| `crossword/` | `<stepindev-crossword>` document, state, render |
| `review/` | `<stepindev-quiz-review>` class-discussion overlay |
| `test/` | Vitest harness (`mountEmbedded` and helpers) |
