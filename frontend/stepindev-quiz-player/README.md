# Student player

Vanilla TypeScript runtime for **taking** a test. It is the only student UI.

Angular (`stepindev-quiz-web`) is the online **teacher editor**. It does not render questions for students.

Product modes and overall design: [root README](../../README.md).

## Why this package exists

The same program has to run:

1. From a local file (`file://`) when the classroom has no LAN and nothing can be installed
2. Behind Kestrel / the cloud API when students join a session
3. In an iframe on a teacher’s own website

ES modules fail on `file://`. A second framework would duplicate the question UI. This player is TypeScript compiled to **one classic IIFE**.

HTML is a **compiled runtime**, not a test format. The app is the source of truth and does not parse exported HTML to recover a test. Export again from a published version if you need the file.

## Hosts

| Host | How the player gets the test |
| --- | --- |
| Compiled `.html` (USB, disk, or uploaded page) | `<script type="application/json" id="test-document">` in the same file |
| Classroom Take page | `<stepindev-quiz-session src="/api/quizzes/{code}">` plus `player.iife.js`. The session element collects ФИО / resumes an attempt, then mounts `<stepindev-player>`. |
| Direct online embed | `<stepindev-player src="/api/quizzes/{code}">` plus `player.iife.js`. Submit posts to `{src}/submit`. |
| Teacher’s own web page | Host the compiled HTML, then iframe that URL |

Embed snippet (after the file is on a real HTTP origin):

```html
<iframe
  src="https://school.example/algebra-v3.html"
  title="Algebra test"
  style="width:100%;border:0"
  sandbox="allow-scripts allow-same-origin allow-downloads allow-forms">
</iframe>
```

When iframed, the player sends `{ type: "stepindev-player:height", height }` to `window.parent`.

Do not paste the IIFE into a CMS HTML block. That puts the runtime on the host page.

## Commands

```bash
cd frontend/stepindev-quiz-player
corepack npm install
corepack npm test
corepack npm run typecheck
corepack npm run lint
corepack npm run build
```

`packageManager` is `npm@11.16.0` (same as the Angular editor). Use Corepack so installs match.

`npm run build` writes:

- `dist/player.iife.js` — browser bundle (`format: iife`, no `import`)
- `dist/player.template.html` — envelope with `__STEPINDEV_TEST_DOCUMENT__`
- `dist/sample.html` — compiled sample you can open from disk
- `dist/shell.css` — join page + session gate shell (copied into host `wwwroot`)
- `dist/page-chrome.css` — cream page chrome for the Take page (offline HTML inlines the same file)

Teacher export (later, in Application) injects a published version into `player.template.html`. That is one-way.

Start reading at `src/main.ts` (registers `<stepindev-player>` then `<stepindev-quiz-session>`) and `src/player/player-element.ts`.
