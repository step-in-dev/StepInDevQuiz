# Development & Architecture

Technical documentation for building, testing, and publishing **StepInDev Quiz**.

For the Russian product overview and teacher quick-start, see [README.md](../README.md). For domain vocabulary and canonical Russian UI labels, see [GLOSSARY.md](../GLOSSARY.md).

---

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Node.js 24+](https://nodejs.org/) with Corepack enabled (`corepack enable`)

## Quick start from source

The helper script builds the student player (if needed) and launches the desktop app:

```bash
./run.sh
```

Or run the steps manually. **Build the student player first** — `StepInDev.Quiz.Desktop` copies `dist/player.iife.js`, `dist/player.iife.js.gz`, `dist/shell.css`, and `dist/page-chrome.css` into `wwwroot` during the .NET build:

```bash
# 1. Build and test the student player
cd frontend/stepindev-quiz-player
corepack npm install
corepack npm run build
corepack npm test
corepack npm run typecheck
corepack npm run lint

# 2. Restore, build, and test the .NET solution (from repo root)
cd ../..
dotnet restore StepInDev.Quiz.sln
dotnet build StepInDev.Quiz.sln
dotnet test StepInDev.Quiz.sln

# 3. Launch the desktop app
dotnet run --project desktop/StepInDev.Quiz.Desktop
```

## Playwright E2E tests

Browser end-to-end tests in `StepInDev.Quiz.Hosting.Tests` (`PlayerTakeE2ETests`, `TypingTakeE2ETests`, `CrosswordTakeE2ETests`, `ReviewE2ETests`) require the student player build and a one-time Chromium install:

```bash
pwsh tests/StepInDev.Quiz.Hosting.Tests/bin/Debug/net10.0/playwright.ps1 install chromium
dotnet test tests/StepInDev.Quiz.Hosting.Tests --filter FullyQualifiedName~E2E
```

## Publishing release archives

Builds the student player and produces trimmed, ReadyToRun self-contained archives for `linux-x64` and `win-x64` under `artifacts/`:

```bash
./desktop/publish.sh
```

To smoke-test the trimmed Linux binary under `xvfb`:

```bash
./desktop/smoke-trimmed.sh
```

---

## Architecture

```text
Local classroom (single process)
────────────────────────────────
Avalonia 12 Desktop App
  Teacher UI ──► Application services (in-process)
Kestrel (embedded ASP.NET Core)
  LAN student API + TypeScript player (quizzes, crosswords, typing)
  Loopback teacher class-discussion host
        │
        ▼
      SQLite (EF Core 10)
```

| Layer | Stack |
| --- | --- |
| Desktop | Avalonia 12 (.NET 10), CommunityToolkit.Mvvm, embedded Kestrel host |
| Student player | Vanilla TypeScript, 7 Web Components compiled with esbuild to a classic IIFE (`player.iife.js`) |
| Backend | Shared Domain & Application layers (`.NET 10`), Minimal APIs, OpenXML (`.docx`), OpenAI-compatible LLM client |
| Persistence | EF Core 10 + SQLite |
| Testing & hygiene | NUnit 4.6, Avalonia Headless UI tests, Playwright, Vitest 4, Biome, Knip, SonarAnalyzer.CSharp |

## Repository layout

```text
/
├── backend/
│   ├── StepInDev.Quiz.Domain/           Entities, domain rules, readiness checks
│   ├── StepInDev.Quiz.Application/      Use cases, grading, built-in content, .docx & packages, LLM tools
│   ├── StepInDev.Quiz.Infrastructure/   EF Core DbContext, SQLite migrations, OpenAI client
│   └── StepInDev.Quiz.Hosting/          Embedded Kestrel student host & loopback review host
├── desktop/
│   ├── StepInDev.Quiz.Desktop/          Avalonia teacher app
│   ├── publish.sh                       Self-contained trimmed release packager (linux-x64, win-x64)
│   └── smoke-trimmed.sh                 Smoke test for the trimmed Linux build
├── frontend/
│   └── stepindev-quiz-player/           Student browser player (TypeScript → IIFE)
├── materials/                           Built-in curriculum text packs embedded for LLM generation
├── tests/
│   ├── StepInDev.Quiz.Application.Tests/    Domain, Application, and architecture/hygiene tests
│   ├── StepInDev.Quiz.Hosting.Tests/        HTTP integration tests & Playwright browser E2E
│   ├── StepInDev.Quiz.Desktop.Tests/        Desktop ViewModel and service tests
│   ├── StepInDev.Quiz.Desktop.TestSupport/  Shared fakes and editor test harness
│   ├── StepInDev.Quiz.Desktop.UITests/            Avalonia Headless attempts, generation & library tooltip UI tests
│   ├── StepInDev.Quiz.Desktop.EditorUITests/      Avalonia Headless quiz editor UI tests
│   ├── StepInDev.Quiz.Desktop.WorkspaceUITests/   Avalonia Headless shell, library & typing workspace UI tests
│   ├── StepInDev.Quiz.Desktop.ScreenshotUITests/  Avalonia Headless screenshot & visual evidence tests
│   └── fixtures/
├── tools/                               Standalone offline author scripts
├── docs/
│   ├── DEVELOPMENT.md                   Build, test, publish, and architecture guide
│   ├── releases/                        Release notes & checklist
│   └── screenshots/                     README screenshots
├── run.sh                               Build player (if needed) and launch desktop app
├── GLOSSARY.md                          Domain vocabulary and Russian UI copy reference
└── StepInDev.Quiz.sln
```

For student player internals, see [`frontend/stepindev-quiz-player/README.md`](../frontend/stepindev-quiz-player/README.md).
