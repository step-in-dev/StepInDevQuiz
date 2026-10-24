# StepInDev Quiz

Cross-platform school knowledge-testing application.

- Product: **StepInDev Quiz**
- Code token: `StepInDev.Quiz`
- Online application: `tests.stepindev.com` (future)
- Local application: **StepInDev Quiz Desktop**

Classroom mode (desktop teacher editor + in-process student host) is implemented. Online mode (Angular editor + cloud API) comes later; `stepindev-quiz-web` is currently a scaffold.

## Modes

**Classroom mode:** The teacher runs the Avalonia desktop app, which hosts a local HTTP server in-process. Students open the URL shown in the desktop window and take the test in the vanilla TypeScript player.

**Online mode:** Teachers create and publish tests in the Angular web editor, then share assignment links. Students take those tests in the same player, hosted by the cloud API.

**Offline file / own website:** From a published version, the teacher compiles the player into a single HTML file. Students open that file from disk when there is no LAN and nothing can be installed. The same file can be uploaded as a page or iframed on the teacher’s own site. HTML is a compiled student runtime, not a test interchange format: the app is the source of truth and does not read tests back out of those files.

Teacher editors are separate implementations (Avalonia on desktop, Angular on the web). The student interface is the TypeScript player in every mode — not Angular.

## Core features

- Visual test editor (desktop; five question types: single choice, multiple choice, open text, order, matching)
- Folder organization for quizzes
- Classroom testing sessions with attempt collection and results
- Quiz package import/export and printable `.docx` export
- Optional LLM-assisted quiz generation
- Automatic answer recovery after disconnections
- One-way export of a published version to a self-contained HTML player (`file://`, hosted page, or iframe)
- Published immutable versions, online assignments, and local↔cloud sync (later)

## Technologies

| Layer | Stack |
| --- | --- |
| Teacher web | Angular 22 scaffold for the upcoming online editor (Reactive Forms, CDK, IndexedDB, optional PWA, OpenAPI client planned). Vitest for unit tests. |
| Student player | Vanilla TypeScript, custom element, esbuild classic IIFE. Vitest for unit tests. |
| Backend | ASP.NET Core Web API (.NET 10), OpenAPI. Shared domain and application logic for local and cloud. |
| Desktop | Avalonia 12 teacher editor and in-process Kestrel host for students. |
| Persistence | EF Core 10. SQLite locally (`Infrastructure`), PostgreSQL when hosted (`Infrastructure.PostgreSql`). |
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
│   ├── StepInDev.Quiz.Infrastructure/
│   └── StepInDev.Quiz.Infrastructure.PostgreSql/
│
├── frontend/
│   ├── stepindev-quiz-web/       Angular teacher editor (scaffold)
│   └── stepindev-quiz-player/    student player (TypeScript → IIFE)
│
├── desktop/
│   ├── StepInDev.Quiz.Desktop/
│   └── publish.sh
│
├── tests/
│   ├── StepInDev.Quiz.Application.Tests/
│   ├── StepInDev.Quiz.Api.Tests/
│   ├── StepInDev.Quiz.Desktop.Tests/
│   └── StepInDev.Quiz.Desktop.UITests/
│
├── StepInDev.Quiz.sln
└── README.md
```

| Project | Role |
| --- | --- |
| `StepInDev.Quiz.Domain` | Entities and domain rules |
| `StepInDev.Quiz.Application` | Use cases, independent of storage and UI (including HTML export later) |
| `StepInDev.Quiz.Infrastructure` | EF Core shared model and SQLite |
| `StepInDev.Quiz.Infrastructure.PostgreSql` | PostgreSQL EF Core context and migrations for cloud hosting |
| `StepInDev.Quiz.Hosting` | Shared Kestrel composition (desktop and cloud) |
| `StepInDev.Quiz.Api` | Cloud HTTP entry point; serves the player in production |
| `stepindev-quiz-web` | Online teacher editor (scaffold) |
| `stepindev-quiz-player` | Student take-test UI; compiled into exported HTML |
| `StepInDev.Quiz.Desktop` | Classroom teacher app; hosts Kestrel in-process |
| `StepInDev.Quiz.Application.Tests` | NUnit tests for Domain and Application |
| `StepInDev.Quiz.Api.Tests` | NUnit HTTP/host integration tests |
| `StepInDev.Quiz.Desktop.Tests` | NUnit tests for the Avalonia desktop app and view models |
| `StepInDev.Quiz.Desktop.UITests` | Avalonia Headless UI tests for the desktop editor |

Package intent: [`frontend/stepindev-quiz-web/README.md`](frontend/stepindev-quiz-web/README.md), [`frontend/stepindev-quiz-player/README.md`](frontend/stepindev-quiz-player/README.md).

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

Teacher editor (Angular scaffold):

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

Build the student player before the desktop or API host so `player.iife.js`, `shell.css`, and `page-chrome.css` can be copied into `wwwroot`.

Desktop (classroom host):

```bash
dotnet run --project desktop/StepInDev.Quiz.Desktop
```

Publish self-contained desktop archives (`linux-x64` and `win-x64`; builds and bundles the student player):

```bash
./desktop/publish.sh
```

API (cloud / local HTTP):

```bash
dotnet run --project backend/StepInDev.Quiz.Api
```
