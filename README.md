# StepInDev Quiz

Cross-platform school knowledge-testing application.

- Product: **StepInDev Quiz**
- Code token: `StepInDev.Quiz`
- Application: **StepInDev Quiz Desktop**

Classroom mode (desktop teacher editor + in-process student host) is implemented. Teachers can also compile a test into a single HTML file for use without a LAN.

## Modes

**Classroom mode:** The teacher runs the Avalonia desktop app, which hosts a local HTTP server in-process. Students open the URL shown in the desktop window and take the test in the vanilla TypeScript player.

**Offline file / own website:** From a published version, the teacher compiles the player into a single HTML file. Students open that file from disk when there is no LAN and nothing can be installed. The same file can be uploaded as a page or iframed on the teacher’s own site. HTML is a compiled student runtime, not a test interchange format: the app is the source of truth and does not read tests back out of those files.

The teacher editor is Avalonia on desktop. The student interface is the TypeScript player in every mode.

## Core features

- Visual test editor (desktop; five question types: single choice, multiple choice, open text, order, matching)
- Folder organization for quizzes
- Classroom testing sessions with attempt collection and results
- Quiz package import/export and printable `.docx` export
- Optional LLM-assisted quiz generation
- Automatic answer recovery after disconnections
- One-way export of a published version to a self-contained HTML player (`file://`, hosted page, or iframe)

## Later

Optional cloud storage so a teacher can sync tests between their own devices. Optional online LLM service: a signed-in account can generate quizzes without bringing their own API keys. Neither has schema, API, or UI yet.

## Technologies

| Layer | Stack |
| --- | --- |
| Student player | Vanilla TypeScript, custom element, esbuild classic IIFE. Vitest for unit tests. |
| Backend | Shared domain and application logic used in-process by desktop. Student HTTP is ASP.NET Core (.NET 10) hosted inside the desktop app. |
| Desktop | Avalonia 12 teacher editor and in-process Kestrel host for students. |
| Persistence | EF Core 10 SQLite (`Infrastructure`). |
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

The player is one `<stepindev-player>` custom element. Embedded JSON is used when the file is self-contained; an HTTP `src` is used when the app hosts a session.

## Repository layout

```text
/
├── backend/
│   ├── StepInDev.Quiz.Application/
│   ├── StepInDev.Quiz.Domain/
│   ├── StepInDev.Quiz.Hosting/
│   └── StepInDev.Quiz.Infrastructure/
│
├── frontend/
│   └── stepindev-quiz-player/    student player (TypeScript → IIFE)
│
├── desktop/
│   ├── StepInDev.Quiz.Desktop/
│   └── publish.sh
│
├── tests/
│   ├── StepInDev.Quiz.Application.Tests/
│   ├── StepInDev.Quiz.Hosting.Tests/
│   ├── StepInDev.Quiz.Desktop.Tests/
│   └── StepInDev.Quiz.Desktop.UITests/
│
├── StepInDev.Quiz.sln
└── README.md
```

| Project | Role |
| --- | --- |
| `StepInDev.Quiz.Domain` | Entities and domain rules |
| `StepInDev.Quiz.Application` | Use cases, independent of storage and UI |
| `StepInDev.Quiz.Infrastructure` | EF Core model and SQLite |
| `StepInDev.Quiz.Hosting` | In-process Kestrel student host |
| `stepindev-quiz-player` | Student take-test UI; compiled into exported HTML |
| `StepInDev.Quiz.Desktop` | Classroom teacher app; hosts Kestrel in-process |
| `StepInDev.Quiz.Application.Tests` | NUnit tests for Domain and Application |
| `StepInDev.Quiz.Hosting.Tests` | NUnit HTTP/host integration tests for the student host |
| `StepInDev.Quiz.Desktop.Tests` | NUnit tests for the Avalonia desktop app and view models |
| `StepInDev.Quiz.Desktop.UITests` | Avalonia Headless UI tests for the desktop editor |

Package intent: [`frontend/stepindev-quiz-player/README.md`](frontend/stepindev-quiz-player/README.md).

## Prerequisites

- .NET 10 SDK
- Node.js 24+ (for the student player)

## Commands

Restore and build .NET:

```bash
dotnet restore StepInDev.Quiz.sln
dotnet build StepInDev.Quiz.sln
dotnet test StepInDev.Quiz.sln
```

Student player:

```bash
cd frontend/stepindev-quiz-player
corepack npm test
corepack npm run build
```

`npm run build` writes `dist/sample.html`, which can be opened from disk (no server).

Build the student player before the desktop host so `player.iife.js`, `shell.css`, and `page-chrome.css` can be copied into `wwwroot`.

Desktop (classroom host):

```bash
dotnet run --project desktop/StepInDev.Quiz.Desktop
```

Publish self-contained desktop archives (`linux-x64` and `win-x64`; builds and bundles the student player):

```bash
./desktop/publish.sh
```
