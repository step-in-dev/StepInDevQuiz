# Student player

Vanilla TypeScript runtime for **taking** a test. It is the only student UI.

The teacher editor is the Avalonia desktop app. It does not render questions for students.

Product modes and overall design: [root README](../../README.md).

## Why this package exists

The same program has to run behind the desktop app’s in-process Kestrel host when students join a classroom session.

A second framework would duplicate the question UI. This player is TypeScript compiled to **one classic IIFE** so the Take page can load it with a classic `<script>` tag.

## Host

| Host | How the player gets the test |
| --- | --- |
| Classroom Take page | `<stepindev-quiz-session src="/api/quizzes/{code}">` plus `player.iife.js`. The session element collects ФИО / resumes an attempt, then mounts `<stepindev-player>`. |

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
- `dist/page-chrome.css` — cream page chrome for the Take page

Start reading at `src/main.ts` (registers `<stepindev-player>` then `<stepindev-quiz-session>`) and `src/player/player-element.ts`.
