# Release notes & release checklist

Each release tag `vX.Y.Z` must have a matching committed file at `docs/releases/vX.Y.Z.md`. The [release workflow](../../.github/workflows/release.yml) verifies that the file exists and is non-empty, then publishes its contents directly as the GitHub Release body (auto-generated notes are disabled).

## Writing rules

- **Language:** Russian only.
- **Audience:** teachers using the desktop app — describe user-visible outcomes, not internal refactors, test suites, CI changes, or code identifiers.
- **Terminology & typography:** follow canonical Russian UI labels from [GLOSSARY.md](../../GLOSSARY.md) (e.g. «тест», «отметка», «группа», «Клавиатурный тренажёр»). Quote UI labels with «кавычки-ёлочки» and use the em-dash —.
- **No duplicate H1 heading:** GitHub already displays the tag/title above the release body. Start with a 1–2 sentence summary or the first `##` section.
- **Concise bullets:** one user-visible outcome per bullet, with an optional bold area prefix (e.g. `**Кроссворды:** …`).
- **Skip empty sections:** omit `## Новое`, `## Улучшено`, `## Исправлено`, or `## Примечания` when there is nothing to list. Always include `## Загрузка`.
- **Omit internal noise:** skip refactors, hygiene/lint updates, test-only changes, and documentation tweaks unless they affect users.
- **Ground every claim:** derive notes from `git log <previous-tag>..HEAD --no-merges` (or a feature overview for the first public release) and verify against actual diffs. Do not invent features.

## Template

```markdown
Краткое описание релиза в 1–2 предложениях.

## Новое
- **Раздел:** что добавлено для учителя или учеников.

## Улучшено
- **Раздел:** что стало удобнее или понятнее.

## Исправлено
- **Раздел:** какая проблема была и как теперь работает.

## Примечания
- Важные замечания по обновлению, миграциям базы данных или форматам файлов (`.sidquiz`, `.sidcross`).

## Загрузка
- **Linux:** `StepInDev.Quiz-X.Y.Z-linux-x64.zip` — распаковать и запустить `stepindev-quiz`.
- **Windows:** `StepInDev.Quiz-X.Y.Z-win-x64.zip` — распаковать и запустить `stepindev-quiz.exe`.
- Контрольные суммы: `SHA256SUMS.txt`.
```

## Release checklist

1. Update `<Version>` in `desktop/StepInDev.Quiz.Desktop/StepInDev.Quiz.Desktop.csproj`.
2. Write and review `docs/releases/vX.Y.Z.md` following the rules and template above (replace `X.Y.Z` with the exact version).
3. Commit both files and push to `main`.
4. Create and push the matching tag:
   ```bash
   git tag vX.Y.Z
   git push origin vX.Y.Z
   ```
5. Check the **Actions** tab and the resulting GitHub Release (tags containing `-`, e.g. `v0.4.0-rc.1`, are marked as prereleases).

> If C# limits changed, ensure `frontend/stepindev-quiz-player/src/attempt-limits.ts` is synced (`npm run sync-limits`) before tagging — the workflow checks it before building.
