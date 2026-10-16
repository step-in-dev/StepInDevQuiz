# StepInDev Quiz

Cross-platform school knowledge-testing application.

- Product: **StepInDev Quiz**
- Code token: `StepInDev.Quiz`
- Online application: `tests.stepindev.com` (future)
- Local application: **StepInDev Quiz Desktop**

This repository currently contains the solution structure for local classroom mode. Online mode comes later.

## Modes

**Classroom mode:** The teacher runs the Avalonia desktop app, which hosts a local HTTP server in-process. Students open the URL shown in the desktop window and take the test in the vanilla TypeScript player.

**Online mode:** Teachers create and publish tests in the Angular web editor, then share assignment links. Students take those tests in the same player, hosted by the cloud API.

**Offline file / own website:** From a published version, the teacher compiles the player into a single HTML file. Students open that file from disk when there is no LAN and nothing can be installed. The same file can be uploaded as a page or iframed on the teacher’s own site. HTML is a compiled student runtime, not a test interchange format: the app is the source of truth and does not read tests back out of those files.

Teacher editors are separate implementations (Avalonia on desktop, Angular on the web). The student interface is the TypeScript player in every mode — not Angular.

## Core features

- Visual test editor
- Published, immutable test versions
- Classroom testing sessions
- Online assignments with expiration settings
- Automatic answer recovery after disconnections
- Attempt collection and results (classroom local collection; online assignments later)
- Optional synchronization between local and cloud storage
- One-way export of a published version to a self-contained HTML player (`file://`, hosted page, or iframe)

## Technologies

| Layer | Stack |
| --- | --- |
| Teacher web | Angular 22, Reactive Forms, CDK, IndexedDB, optional PWA, OpenAPI-generated API client. Vitest for unit tests. |
| Student player | Vanilla TypeScript, custom element, esbuild classic IIFE. Vitest for unit tests. |
| Backend | ASP.NET Core Web API (.NET 10), OpenAPI. Shared domain and application logic for local and cloud. |
| Desktop | Avalonia 12 app with the teacher editor (later) and an in-process Kestrel host for students. |
| Persistence | EF Core 10. SQLite locally, PostgreSQL when hosted. |
| .NET tests | NUnit 4.6 |

## Architecture

```text
Local classroom (one process)
────────────────────────────
Avalonia desktop
  teacher UI → Application services (in-process)
Kestrel
  student API + TypeScript player
        │
        ▼
      SQLite


Online
──────
Angular teacher editor
   │
   ▼
Hosted ASP.NET Core (StepInDev.Quiz.Api)
   │  serves API + TypeScript player
   ▼
PostgreSQL


Compiled HTML runtime (one-way from a published version)
────────────────────────────────────────────────────────
Application ExportTestAsHtml
   │  player.template.html + test JSON (classic <script>, no type=module)
   ▼
single .html file
   ├─ open from disk (no LAN / no install)
   ├─ upload as a page on the teacher’s site
   └─ iframe that URL on another page of theirs
```

The player is one `<stepindev-player>` custom element. Embedded JSON is used when the file is self-contained; an HTTP `src` is used when the app hosts a session. There is no second question UI in Angular.

## Repository layout

```text
/
├── backend/
│   ├── StepInDev.Quiz.Api/
│   ├── StepInDev.Quiz.Application/
│   ├── StepInDev.Quiz.Domain/
│   ├── StepInDev.Quiz.Hosting/
│   └── StepInDev.Quiz.Infrastructure/
│
├── frontend/
│   ├── stepindev-quiz-web/       Angular teacher editor
│   └── stepindev-quiz-player/    student player (TypeScript → IIFE)
│
├── desktop/
│   └── StepInDev.Quiz.Desktop/
│
├── tests/
│   ├── StepInDev.Quiz.Application.Tests/
│   └── StepInDev.Quiz.Api.Tests/
│
├── StepInDev.Quiz.sln
└── README.md
```

| Project | Role |
| --- | --- |
| `StepInDev.Quiz.Domain` | Entities and domain rules |
| `StepInDev.Quiz.Application` | Use cases, independent of storage and UI (including HTML export later) |
| `StepInDev.Quiz.Infrastructure` | EF Core, SQLite / PostgreSQL |
| `StepInDev.Quiz.Hosting` | Shared Kestrel composition (desktop and cloud) |
| `StepInDev.Quiz.Api` | Cloud HTTP entry point; serves the player in production |
| `stepindev-quiz-web` | Online teacher editor |
| `stepindev-quiz-player` | Student take-test UI; compiled into exported HTML |
| `StepInDev.Quiz.Desktop` | Classroom teacher app; hosts Kestrel in-process |
| `StepInDev.Quiz.Application.Tests` | NUnit tests for Domain and Application |
| `StepInDev.Quiz.Api.Tests` | NUnit HTTP/host integration tests |

## Prerequisites

- .NET 10 SDK
- Node.js 24+ (for the Angular editor and the student player)

## Commands

Restore and build .NET:

```bash
dotnet restore StepInDev.Quiz.sln
dotnet build StepInDev.Quiz.sln
dotnet test StepInDev.Quiz.sln
```

Teacher editor (Angular):

```bash
cd frontend/stepindev-quiz-web
npm start
```

Student player:

```bash
cd frontend/stepindev-quiz-player
corepack npm test
corepack npm run build
```

`npm run build` writes `dist/sample.html`, which can be opened from disk (no server).

Desktop (classroom host):

```bash
dotnet run --project desktop/StepInDev.Quiz.Desktop
```

The window shows the listen URL. Students open that URL to pick a quiz, answer every question on one page, and press **Submit**. The host grades answers and returns a score. From the library, **Take in browser** opens the selected quiz.

**Collect names and results (optional):** In **Настройки**, turn on **Собирать ФИО и результаты** (or override per quiz in the editor). When on, students enter their full name before the test; the attempt appears in the results panel under the editor when they open the quiz, and the score plus answers are stored in the local SQLite database on submit. When off, grading stays in memory only (nothing stored). A compiled offline HTML player still does not send or store results.

**Generate a quiz with an LLM:** In the library, open **Settings** and enter an OpenAI-compatible provider URL, API key, and DeepSeek V4.1 Flash model id. Then use **Generate**, describe the quiz, and review the result in the editor before students take it. Optionally pick a folder of text files (syllabus, notes). The model can search those files when writing questions. PDFs and other binaries are skipped. A root `AGENTS.md` sets generation rules and is not used as question source. The last folder is remembered the next time you open the app.

| Provider | Base URL | Model |
| --- | --- | --- |
| OpenCode Go | `https://opencode.ai/zen/go/v1` | `deepseek-v4.1-flash` or `deepseek-v4-flash` |
| OpenRouter | `https://openrouter.ai/api/v1` | `deepseek/deepseek-v4.1-flash` |
| DeepSeek API | `https://api.deepseek.com` | `deepseek-flash` |

App settings (UI, taking preferences, LLM, materials folder) are stored only on this machine in `%LocalAppData%/StepInDev/Quiz/settings.json`, not in the quiz database.

Build the student player before the desktop or API host so `player.iife.js` can be copied into `wwwroot`:

```bash
cd frontend/stepindev-quiz-player
corepack npm run build
```

API (cloud / local HTTP):

```bash
dotnet run --project backend/StepInDev.Quiz.Api
```
