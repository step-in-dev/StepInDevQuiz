# Agent guidelines

## Docs (read before large changes)

| When working on… | Read |
| --- | --- |
| Product modes / overall design | [README.md](README.md) |
| Terminology, Russian UI copy & UI regions | [GLOSSARY.md](GLOSSARY.md) |
| Student player | [frontend/stepindev-quiz-player/README.md](frontend/stepindev-quiz-player/README.md) |
| Releases / release notes | [docs/releases/README.md](docs/releases/README.md) |
| Icons / EF conflicts / trimming / build hygiene | this file (below) |

Prefer these over inventing architecture. Details live in code.

## Feature map

Entry files for the main features. `tools/` holds standalone offline author scripts (`pdf_to_llm.py`, `sid_tasks_to_llm.py`).

| Feature | Domain | Application | Hosting | Desktop | Player |
| --- | --- | --- | --- | --- | --- |
| Quiz editor | `Quizzes/Quiz.cs` | `Quizzes/QuizService.cs` | — | `ViewModels/Editor/QuizEditorViewModel.cs` | — |
| Quiz folders | `Quizzes/QuizFolder.cs` | `Quizzes/QuizFolderService.cs` | — | `ViewModels/QuizWorkspaceViewModel.cs` | — |
| Classroom take | `Attempts/QuizAttempt.cs` | `Quizzes/Attempts/QuizTakingService.cs`, `QuizAttemptService.cs` | `QuizWebHost.cs`, `Endpoints/QuizEndpoints.cs` | `Hosting/DesktopWebServer.cs` | `player/player-element.ts`, `session/quiz-session-element.ts` |
| Practice / control | `Quizzes/Quiz.cs` (`Mode`) | `Quizzes/TakingSettings.cs` | `StudentHost/` | `ViewModels/Editor/QuizEditorViewModel.cs` | `player/render.ts` |
| Results / attempts | — | `Quizzes/Attempts/QuizAttemptService.cs` | — | `ViewModels/Attempts/QuizAttemptsPanelViewModel.cs` | — |
| Error analysis | — | `Quizzes/Attempts/QuizAnalyticsService.cs` | `ReviewWebHost.cs`, `Endpoints/ReviewEndpoints.cs` | `ViewModels/Attempts/QuizErrorAnalysisViewModel.cs`, `Hosting/DesktopReviewServer.cs` | `review/review-element.ts` |
| Crosswords | `Crosswords/Crossword.cs` | `Crosswords/CrosswordService.cs`, `CrosswordTakingService.cs` | `Endpoints/QuizEndpoints.cs` | `ViewModels/Crosswords/CrosswordWorkspaceViewModel.cs` | `crossword/crossword-element.ts` |
| Quiz variants | — | `Quizzes/Generation/QuizVariantService.cs` | — | `ViewModels/Generation/CreateVariantViewModel.cs` | — |
| Mark scales | `Quizzes/MarkScale.cs` | `Quizzes/MarkScaleService.cs` | — | `ViewModels/Dialogs/MarkScaleSettingsViewModel.cs` | — |
| Packages / `.docx` | — | `Quizzes/Packages/QuizPackageService.cs`, `Quizzes/Docx/QuizDocxWriter.cs` | — | `ViewModels/QuizWorkspaceViewModel.cs` | — |
| Prompt images / code / tables | `Quizzes/Question.cs` | `Quizzes/Docx/QuizDocxWriter.cs` | `Endpoints/QuizEndpoints.cs` | `ViewModels/Editor/QuestionEditorViewModel.cs` | `player/prompt-dom.ts` |
| LLM generation | — | `Quizzes/Generation/QuizGenerationService.cs`, `Llm/MaterialFolderTools.cs` | — | `ViewModels/Generation/GenerateQuizViewModel.cs` | — |
| Crossword LLM | — | `Crosswords/CrosswordLlmService.cs` | — | `ViewModels/Generation/GenerateCrosswordViewModel.cs` | — |

Paths under Domain / Application are relative to `backend/StepInDev.Quiz.{Domain,Application}/`. Hosting paths are relative to `backend/StepInDev.Quiz.Hosting/`. Desktop paths are under `desktop/StepInDev.Quiz.Desktop/`. Player paths are under `frontend/stepindev-quiz-player/src/`.
Feature subfolders under Application/Quizzes, Desktop/{Views,ViewModels}, and test projects keep their parent C# namespace (e.g. StepInDev.Quiz.Application.Quizzes, StepInDev.Quiz.Desktop.Views) so file moves do not churn usings or Avalonia XAML.

## Save integrity vs. quiz readiness

Two separate layers — do not mix them:

- **Save integrity** (`Quiz.EnsureIntegrity` in `backend/StepInDev.Quiz.Domain/Quizzes/Quiz.cs`) runs when saving a quiz: non-empty GUIDs, max questions/choices, and valid field combinations per `QuestionType`. Incomplete quizzes are valid to save.
- **Quiz readiness** (`QuizReadiness` in `backend/StepInDev.Quiz.Domain/Quizzes/QuizReadiness.cs`) decides whether a saved quiz can be taken by students: non-empty prompts, required choice/pair counts, selected correct answers, and so on. Do not put readiness rules into save validation.

## Layer boundaries and minimal contracts

Keep responsibilities on the right side of each boundary (enforced structurally by `ArchitectureGuardTests`):

- **Backend owns domain logic (`Domain` / `Application`):** classification, grouping, sorting/ordering, readiness rules, and domain-derived labels/taxonomy belong in C#, not in TypeScript or Avalonia views.
- **Student player is a thin view/interaction layer (`frontend/stepindev-quiz-player`):** render backend-shaped DTOs and manage client-only interaction state. Do not duplicate backend categories, grouping, or business rules in TS.
- **Desktop ViewModels (`desktop/StepInDev.Quiz.Desktop/ViewModels/`):** depend on `Application` services/abstractions (and `Hosting` only for server lifecycle), never on `StepInDev.Quiz.Infrastructure` or EF Core directly.
- **Minimal HTTP contracts:** every property serialized on a Hosting/Application DTO must have an active consumer in the student player. When changing a contract, delete orphaned DTO properties, TS parser fields, and stale test fixtures in the same change.

## Student player and .NET contract sync

- `frontend/stepindev-quiz-player/src/attempt-limits.ts` is generated from `QuizAttemptLimits.cs` / `QuizLimits.cs` / `CrosswordLimits.cs`. After changing limits in C#, run `corepack npm run sync-limits` (or `corepack npm run build`, which runs it) in `frontend/stepindev-quiz-player`.
- Rebuild the player (`corepack npm run build`) before running or testing host/desktop static asset serving so `player.iife.js`, `shell.css`, and `page-chrome.css` are up to date.

## User-facing language and copy

UI labels and domain/application validation messages are in Russian. Use consistent typography: «кавычки-ёлочки» and the em-dash —.

## IL trimming & ReadyToRun (desktop publish)

`desktop/publish.sh` publishes with `PublishTrimmed=true` and `TrimMode=full`. That also disables reflection-based `System.Text.Json` for the whole process at runtime, and `StepInDev.Quiz.Desktop.csproj` turns off unused runtime feature switches (`DebuggerSupport`, `MetadataUpdaterSupport`, `EnableUnsafeBinaryFormatterSerialization`, `EventSourceSupport`, `MetricsSupport`, `HttpActivityPropagationSupport`, `StartupHookSupport`, `AutoreleasePoolSupport`) when `PublishTrimmed=true` while keeping globalization enabled for `ru-RU`.

- **Trimmable:** Domain, Application, Hosting, Desktop (`IsTrimmable=true` — trim analyzer runs on normal builds too).
- **Rooted / untrimmed:** Explicit `<TrimmerRootAssembly>` roots in `StepInDev.Quiz.Desktop.csproj` (`StepInDev.Quiz.Infrastructure`, `Microsoft.EntityFrameworkCore*`, `Microsoft.Data.Sqlite`, `SQLitePCLRaw.*`, and `Avalonia.Fonts.Inter`) so SQLite migrations, `DbContext`, and the Inter font keep working while unused ASP.NET Core subsystems (MVC, Razor, Components, SignalR, Localization) are trimmed.
- **ReadyToRun exclusions:** Cold non-startup assemblies are listed in `<PublishReadyToRunExclude>` in `StepInDev.Quiz.Desktop.csproj` — document export & LLM client (`DocumentFormat.OpenXml*`, `System.Private.Xml*`, `OpenAI.dll`, `System.ClientModel.dll`), outbound HTTPS/LLM networking & crypto (`System.Net.Http`, `System.Net.Security`, `System.Security.Cryptography` — LAN host is plain HTTP; RNG/SHA-256 only on user actions), on-demand packaging/diagnostics/process launch (`System.IO.Compression`, `System.IO.Packaging`, `System.Reflection.Metadata`, `System.Diagnostics.Process`), and unused Avalonia backends/fallback dialogs (`Avalonia.Dialogs`, `Avalonia.Vulkan`, `Avalonia.Metal`, `Avalonia.FreeDesktop.AtSpi`). `_ExcludeColdAssembliesFromCompositeR2R` marks them `ReferenceOnly="true"` for composite ReadyToRun (since the SDK skips `ExcludeList` when `PublishReadyToRunComposite=true`). They remain pure IL in the bundle and JIT on demand, while EF Core, SQLite, Avalonia (startup backends), Kestrel, `StepInDev.Quiz.*`, and `System.Text.RegularExpressions` stay in composite ReadyToRun. `PublishReadyToRunCrossgen2ExtraArgs=--optimize-space` shrinks the composite R2R image further (verified ~1.4 MB on linux-x64 vs the SDK default `-O`); `publish.sh` also runs `strip --strip-unneeded` on Linux `.so` files and zips with `zip -9`.
- Prefer source-generated `JsonSerializerContext` for every serialize/deserialize call site, Minimal APIs (no MVC), and compiled Avalonia bindings — no new reflection for views or JSON DTOs.
- Treat new trim-analyzer warnings (`IL2026`, etc.) in trimmable projects as failures for the work you just did.
- Trimmed `dotnet publish` may still emit ILLink warnings from EF Core / Avalonia framework surfaces even when our code is clean — that is expected. New warnings that name `StepInDev.Quiz.*` types (outside Infrastructure EF materialization) are not.
- After changing trim-sensitive code, run `./desktop/publish.sh` then `./desktop/smoke-trimmed.sh` (xvfb + published `linux-x64` binary: migrate, settings JSON, `/health`, student host).

## EF insert conflicts

Map duplicate-key races with catch `DbUpdateException` → existence check → app conflict. Do not sniff SQLite error codes in shared Infrastructure.

## Desktop icons

Avalonia UI icons use Fluent UI System Icons (regular). Search for the next icon at
https://github.com/microsoft/fluentui-system-icons/blob/main/icons_regular.md
and paste the SVG path into a `StreamGeometry` resource (shared in `desktop/StepInDev.Quiz.Desktop/Resources/Icons.axaml`, or local to a view).

## File size, complexity, and reuse guardrails

Automated limits (enforced in CI/local verification):

- File length (`FileSizeGuardTests` + Biome `noExcessiveLinesPerFile`): **500 lines** for production files (`.cs`, `.axaml`, `.ts`, `.css`, `.py`, `.mjs`), **600 lines** for test files (`tests/**/*.cs`, `**/*.spec.ts`). Existing oversized files are capped at their current line counts in `tests/StepInDev.Quiz.Application.Tests/Hygiene/file-size-baseline.json` (and mirrored in `frontend/stepindev-quiz-player/biome.json` for player files).
- Function/method complexity & size: C# methods `<= 100` LOC (`S138` via `SonarLint.xml`), cognitive complexity `<= 20` (`S3776` via `SonarLint.xml`), nesting depth `<= 3` (`S134`), `<= 3` conditional operators per expression (`S1067`), C# methods/constructors `<= 7` parameters (`S107`), frontend TS cognitive complexity `<= 25` (Biome `noExcessiveCognitiveComplexity`).
- Dead code: C# unused-code diagnostics (`IDE0051`, `IDE0052`, `IDE0060`, `S1144`, `S1172`, `S1481`, `S1854` via `.editorconfig`) and TS unused files/exports/dependencies (`knip`, run by `corepack npm run lint`).
- Layer boundaries: `ArchitectureGuardTests` in `tests/StepInDev.Quiz.Application.Tests/Hygiene/ArchitectureGuardTests.cs`.

Non-bypass rule:

- Never raise a ceiling, add a new file to `file-size-baseline.json` / `biome.json` overrides, or suppress `S138`, `S3776`, `S134`, `S1067`, `S107`, `IDE0051`, `IDE0052`, `IDE0060`, `S1144`, `S1172`, `S1481`, `S1854`, `noExcessiveLinesPerFile`, or `noExcessiveCognitiveComplexity`, add broad `knip.json` ignores, or weaken `ArchitectureGuardTests` without explicit user approval.
- When you shrink a baselined file below the default cap, remove it from `file-size-baseline.json` (and `biome.json` if frontend); when you significantly shrink one that remains above cap, lower its ceiling.

How to split cleanly:

- Production C# / TS: extract a cohesive collaborator, controller, or helper module (e.g., `WebServerController`, `player-storage.ts`) rather than mechanically splitting one class into arbitrary `partial` files. Reserve `partial` splits for distinct, cohesive sub-domains of one type (like `QuizDocxWriter.{CodeBlocks,Images,Tables}.cs`).
- Tests: split by scenario or sub-feature into sibling `*Tests.cs` / `*.spec.ts` files, and reuse shared fakes/harnesses in `StepInDev.Quiz.Desktop.TestSupport`, `tests/StepInDev.Quiz.Application.Tests/Support/`, or `frontend/stepindev-quiz-player/src/test/` instead of duplicating them.
- Shared desktop UI: before copying XAML, icons, or dialog scaffolding across Quiz and Crossword, check `desktop/StepInDev.Quiz.Desktop/Resources/` and shared base ViewModels (e.g., `GenerationDialogViewModelBase`).

## Verify before finishing

After implementing or changing code, leave the tree build-clean and warning-clean so we do not accumulate tech debt.

**Sandbox:** run `dotnet restore` / `dotnet build` / `dotnet test` (and Avalonia headless UITests) **outside the sandbox** (`required_permissions: ["all"]` on the Shell tool). The default sandbox cannot write `~/.local/share/NuGet/http-cache` or Avalonia build-service logs, which produces slow “Access … is denied / Failed to download package …” retry storms. Playwright E2E tests also need the host browser cache (`~/.cache/ms-playwright`) and Chromium launch permissions — run them outside the sandbox, and unset `PLAYWRIGHT_BROWSERS_PATH` if it points at a sandbox temp directory, instead of running `playwright.ps1 install chromium`. Prefer `--no-restore` when packages are already restored. The desktop project restores Avalonia developer tools only for Debug, and `project.assets.json` is shared across configurations — after `./desktop/publish.sh` or any `-c Release` build, run `dotnet restore` again so Debug builds get developer tools back.

1. Self-review `git diff` before the final build/test pass:
   - Remove dead leftovers (unused DTO fields, interface members, parameters, helpers, exports, or test fixtures).
   - Unify duplicated logic introduced or exposed across 2+ files (e.g., identical HTTP error parsing, retry loops, or mapping helpers) when a single shared helper is clearly simpler.
   - Check that no backend-owned domain rules or derived taxonomy leaked into TypeScript or Desktop ViewModels.
   - Trim speculative indirection, unused flags, or unnecessary abstractions not needed by current callers.
2. Build the solution successfully:
   `dotnet build StepInDev.Quiz.sln`
3. Run the solution tests when the change can affect covered behavior:
   `dotnet test StepInDev.Quiz.sln`
4. Treat new compiler and analyzer warnings as failures for the work you just did — fix them before you stop.
5. Do not leave TODOs, disabled analyzers, or suppressions unless the user explicitly asks for them.
6. If you touch frontend packages that have their own lint/build scripts, run those too and fix any new issues.
7. If a test fails intermittently (or fails once then passes on retry), report it explicitly by name — do not treat a green retry as enough. Fix the flake when the cause is clear and in scope; otherwise call it out before finishing.

Prefer fixing warnings in files you changed or that your change caused. If a pre-existing warning blocks a clean build and is quick to fix in place, fix it; otherwise call it out rather than suppressing it.

## Evidence of work

End with evidence a reviewer can't get from the diff alone. Keep it short; name what you couldn't verify.

- UI (desktop, player): screenshot(s) embedded in the reply; before/after for visual bugs.
  - Desktop: add or adjust a scenario in `tests/StepInDev.Quiz.Desktop.UITests/Screenshots/` (it uses `Support/Screenshot.cs`), then run
    `STEPINDEV_SCREENSHOT_DIR=/tmp/stepindev-shots dotnet test tests/StepInDev.Quiz.Desktop.UITests --filter "FullyQualifiedName~Screenshots"`.
  - Player: open the classroom Take page and capture via the browser tool.
- Bug fix: a regression test that failed before and passes after — name it.
- Domain rules: tests for accepted and rejected cases; quote the user-facing message.
- Student host: `curl -i` request/response excerpt against the in-process host.
- EF: SQLite migrations, key SQL lines, applied to an empty database.
- Refactor: existing tests unchanged and green; build warning-free.
- Never commit screenshots or captured output.
