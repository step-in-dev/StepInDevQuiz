# StepInDev Quiz

Cross-platform school knowledge-testing application.

- Product: **StepInDev Quiz**
- Code token: `StepInDev.Quiz`
- Application: **StepInDev Quiz Desktop**

Classroom mode (desktop teacher editor + in-process student host) is implemented.

## Modes

**Classroom mode:** The teacher runs the Avalonia desktop app, which hosts a local HTTP server in-process. Students open the URL shown in the desktop window and take the test in the vanilla TypeScript player.

The teacher editor is Avalonia on desktop. The student interface is the TypeScript player.

## Core features

- Visual quiz editor (desktop; five question types: single choice, multiple choice, open text, order, matching)
- Crossword editor and student crossword player
- Folder organization for quizzes and crosswords
- Classroom sessions: practice and control modes, attempt collection, results
- Error analysis with a loopback class-discussion host (`ReviewWebHost`)
- Quiz variants
- Mark scales
- Prompt images, fenced code, and markdown tables
- Quiz and crossword package import/export and printable `.docx` export
- Optional LLM-assisted quiz/crossword generation from a materials folder (`AGENTS.md` tools)
- Automatic answer recovery after disconnections

## Later

Optional cloud storage so a teacher can sync tests between their own devices. Optional online LLM service: a signed-in account can generate quizzes without bringing their own API keys. Neither has schema, API, or UI yet.

## Technologies

| Layer | Stack |
| --- | --- |
| Student player | Vanilla TypeScript, custom elements, esbuild classic IIFE. Vitest for unit tests. |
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
  loopback teacher review host
        │
        ▼
      SQLite
```

The player registers four custom elements: `<stepindev-player>`, `<stepindev-quiz-session>`, `<stepindev-crossword>`, and `<stepindev-quiz-review>`. An HTTP `src` is used when the app hosts a session.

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
│   ├── StepInDev.Quiz.Desktop.TestSupport/
│   ├── StepInDev.Quiz.Desktop.UITests/
│   └── fixtures/
│
├── tools/                        standalone offline author scripts
├── StepInDev.Quiz.sln
└── README.md
```

| Project | Role |
| --- | --- |
| `StepInDev.Quiz.Domain` | Entities and domain rules |
| `StepInDev.Quiz.Application` | Use cases, independent of storage and UI |
| `StepInDev.Quiz.Infrastructure` | EF Core model and SQLite |
| `StepInDev.Quiz.Hosting` | In-process Kestrel student host and loopback teacher review host |
| `stepindev-quiz-player` | Student take-test UI served by the classroom host |
| `StepInDev.Quiz.Desktop` | Classroom teacher app; hosts Kestrel in-process |
| `StepInDev.Quiz.Application.Tests` | NUnit tests for Domain and Application |
| `StepInDev.Quiz.Hosting.Tests` | NUnit HTTP/host integration tests for the student host |
| `StepInDev.Quiz.Desktop.Tests` | NUnit tests for the Avalonia desktop app and view models |
| `StepInDev.Quiz.Desktop.TestSupport` | Shared fakes and editor host for Desktop tests and UITests |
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

Build the student player before the desktop host so `player.iife.js`, `shell.css`, and `page-chrome.css` can be copied into `wwwroot`.

Student take e2e (Playwright Chromium in `StepInDev.Quiz.Hosting.Tests`) needs that player build and a one-time browser install. Without them the tests fail, with the command to run in the message:

```bash
pwsh tests/StepInDev.Quiz.Hosting.Tests/bin/Debug/net10.0/playwright.ps1 install chromium
dotnet test tests/StepInDev.Quiz.Hosting.Tests --filter FullyQualifiedName~E2E
```

There are 3 Playwright E2E fixtures and 7 tests (`PlayerTakeE2E`, `CrosswordTakeE2E`, `ReviewE2E`).

Desktop (classroom host):

```bash
dotnet run --project desktop/StepInDev.Quiz.Desktop
```

Publish self-contained desktop archives (`linux-x64` and `win-x64`; builds and bundles the student player):

```bash
./desktop/publish.sh
```
