# Agent guidelines

## Docs (read before large changes)

| When working on… | Read |
| --- | --- |
| Product modes / overall design | [README.md](README.md) |
| Student player / HTML export | [frontend/stepindev-quiz-player/README.md](frontend/stepindev-quiz-player/README.md) |
| Online teacher editor | [frontend/stepindev-quiz-web/README.md](frontend/stepindev-quiz-web/README.md) |
| Icons / EF conflicts / build hygiene | this file (below) |

Prefer these over inventing architecture. Details live in code.

## EF insert conflicts

Map duplicate-key races with catch `DbUpdateException` → existence check → app conflict. Do not sniff SQLite/Postgres error codes in shared Infrastructure.

## Desktop icons

Avalonia UI icons use Fluent UI System Icons (regular). Search for the next icon at
https://github.com/microsoft/fluentui-system-icons/blob/main/icons_regular.md
and paste the SVG path into a `StreamGeometry` resource (shared in `App.axaml`, or local to a view).

## Verify before finishing

After implementing or changing code, leave the tree build-clean and warning-clean so we do not accumulate tech debt.

1. Build the solution successfully:
   `dotnet build StepInDev.Quiz.sln`
2. Treat new compiler and analyzer warnings as failures for the work you just did — fix them before you stop.
3. Do not leave TODOs, disabled analyzers, or suppressions unless the user explicitly asks for them.
4. If you touch frontend packages that have their own lint/build scripts, run those too and fix any new issues.

Prefer fixing warnings in files you changed or that your change caused. If a pre-existing warning blocks a clean build and is quick to fix in place, fix it; otherwise call it out rather than suppressing it.
