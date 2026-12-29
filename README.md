# StepInDev Quiz

Offline-first classroom assessment, crossword, and touch-typing desktop app for schools.

The teacher runs a single cross-platform desktop application that embeds a local HTTP server. Students open the LAN address in any browser, enter a short join code, and complete quizzes, crosswords, or typing exercises — with no student accounts, cloud services, or internet connection required.

> **UI language:** Both the teacher desktop app and the student web UI are currently in **Russian**. The built-in typing tutor includes courses and passages in **Russian (RU)**, **English (EN)**, and **Belarusian (BE)**.

---

## Screenshots

### Teacher Quiz Editor & Student Player

![Teacher Quiz Editor](docs/screenshots/desktop-quiz-editor.webp)
*Desktop quiz editor with folders, variant badges, Markdown code blocks, and Control-mode settings.*

![Student Quiz Player](docs/screenshots/student-quiz-player.webp)
*Student browser view served over the classroom LAN — syntax-highlighted code, timer, and automatic answer recovery.*

### Crosswords & Touch-Typing Tutor

![Informatics Crosswords Library](docs/screenshots/desktop-crossword.webp)
*Crossword library with folders, interactive grid preview, and ready-to-import packs.*

![Student Typing Tutor](docs/screenshots/student-typing-tutor.webp)
*Strict inline typing tutor with live speed (chars/min), accuracy, wrong-layout detection, finger-zone keyboard, and hand guides.*

![Control-Mode Typing Results](docs/screenshots/desktop-typing-results.webp)
*Live Control-mode results grouped by class, showing real-time student progress alongside completed speed and accuracy.*

---

## Features

### Quizzes
- **Five question types:** single choice, multiple choice (with integer partial credit on multi-point questions), ordering, matching, and open text.
- **Flexible open-text grading:** text, numeric (with tolerance), and multi-line program output modes, plus additional accepted answers, manual per-attempt score overrides, and one-click *promote to key* with automatic regrading.
- **Rich question prompts:** inline code, syntax-highlighted fenced code blocks, Markdown tables (with a visual table editor and spreadsheet paste), attached images, and student-style preview.
- **Practice & Control modes:** untimed repeatable practice vs. timed Control mode with question shuffling, custom mark scales, live question progress, focus-loss tracking, and automatic answer recovery after disconnects.
- **Class groups & error analysis:** organize attempts by class or subgroup, review per-question accuracy, and open a projector-ready class-discussion view on loopback.
- **Variants, packages & printing:** generate parallel quiz variants, import/export lossless `.sidquiz` packages, and export printable `.docx` sheets with answer keys.
- **Ready-to-import packs:** download `.sidquiz` and `.sidcross` curriculum packs from [StepInDevQuizData Releases](https://github.com/step-in-dev/StepInDevQuizData/releases).

### Crosswords
- **Visual crossword builder:** enter `WORD - clue` lines, auto-generate compact grids, and share via join code for browser solving.
- **Import/export & ready-to-import packs:** `.sidcross` packages (including Grade 6–8 informatics packs on [StepInDevQuizData Releases](https://github.com/step-in-dev/StepInDevQuizData/releases)) and printable `.docx` export.

### Touch-Typing Tutor
- **Built-in courses:** 95 texts across **RU**, **EN**, and **BE**, including a progressive 10-finger touch-typing track.
- **Student catalog & Control assignments:** share a single persistent join code for free practice by language and category, or assign custom texts in Control mode to collect speed (chars/min), accuracy, and live progress per class group.
- **Custom texts:** `.txt` import, one-click keyboard-layout normalization, folders, and optional keyboard/hand hints.

### Optional LLM Assistance
- Generate quizzes, parallel variants, and crosswords using any **OpenAI-compatible** Chat Completions API (bring your own endpoint and API key).
- Attach built-in curriculum packs or your own local folders/text files as source materials searched by the model during generation.

---

## Download & Run

Pre-built self-contained archives for **Linux (`linux-x64`)** and **Windows (`win-x64`)** are published on the [Releases](https://github.com/step-in-dev/StepInDevQuiz/releases) page — no .NET runtime installation required.

1. Download `StepInDev.Quiz-<version>-linux-x64.zip` or `StepInDev.Quiz-<version>-win-x64.zip` from [Releases](https://github.com/step-in-dev/StepInDevQuiz/releases).
2. Extract the archive and launch `stepindev-quiz` (Linux) or `stepindev-quiz.exe` (Windows).
3. Click **Запустить веб-сервер** in the top bar and share the displayed LAN address and join code with students.

---

## Development

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Node.js 24+](https://nodejs.org/) with Corepack enabled (`corepack enable`)

### Quick start from source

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

### Playwright E2E tests

Browser end-to-end tests in `StepInDev.Quiz.Hosting.Tests` (`PlayerTakeE2ETests`, `TypingTakeE2ETests`, `CrosswordTakeE2ETests`, `ReviewE2ETests`) require the student player build and a one-time Chromium install:

```bash
pwsh tests/StepInDev.Quiz.Hosting.Tests/bin/Debug/net10.0/playwright.ps1 install chromium
dotnet test tests/StepInDev.Quiz.Hosting.Tests --filter FullyQualifiedName~E2E
```

### Publishing release archives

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

### Repository layout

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
│   ├── StepInDev.Quiz.Desktop.UITests/      Avalonia Headless UI & screenshot tests
│   └── fixtures/
├── tools/                               Standalone offline author scripts
├── docs/screenshots/                    README screenshots
├── run.sh                               Build player (if needed) and launch desktop app
├── GLOSSARY.md                          Domain vocabulary and Russian UI copy reference
└── StepInDev.Quiz.sln
```

For student player internals, see [`frontend/stepindev-quiz-player/README.md`](frontend/stepindev-quiz-player/README.md).

---

## License

MIT — see [LICENSE](LICENSE).
