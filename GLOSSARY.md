# Glossary

Shared vocabulary for StepInDev Quiz: maps English code concepts to their canonical Russian UI copy, names desktop/player surfaces, and disambiguates overloaded terms. Add entries here when a term collides or gets a canonical Russian label — skip obvious words.

## Domain & Russian UI copy

| Term (EN / code) | Russian UI copy | Meaning | Don’t confuse with |
| --- | --- | --- | --- |
| `Quiz` | тест | Teacher-authored test entity (use «тест», not «викторина» / «опрос») | automated NUnit / Vitest tests |
| `QuizVariant` (`QuizVariantService`) | вариант (Создать вариант…) | LLM-generated parallel quiz with different numbers/wording and the same difficulty and question types | `Choice` (вариант ответа) or `QuestionShuffle` |
| `Question` / `Prompt` | вопрос / текст вопроса | Question text supporting inline code, fenced code blocks, markdown tables, and one attached image | — |
| `QuestionType` | Один вариант (`SingleChoice`), Несколько вариантов (`MultipleChoice`), По порядку (`Order`), Соответствие (`Matching`), Открытый вопрос (`OpenText`) | Five supported question types | — |
| `Choice` | Варианты / Шаги / Пары | Stored in `Question.Choices`; labeled «Варианты» (choice questions), «Шаги» (`Order`), or «Пары» (`Matching`, left `Text` + right «Значение» `Match`) | `QuizVariant` |
| `OpenTextMode` | Текст (`Text`), Число (`Numeric`), Вывод программы (`ProgramOutput`) | Grading mode for open-text questions, with primary «Верный ответ» (`AcceptedAnswer`) + «Дополнительный ответ» variants | — |
| `QuizMode` | Контроль (`Control`), Практика (`Practice`) | Control collects attempts with timer/shuffle/mark scale and no going back; Practice is untimed, ungraded, repeatable check | «тренировка» (not used in UI) |
| `QuestionShuffle` | Как есть (`None`), По баллам (`ByPoints`), Все (`All`) | Control-mode question ordering; `ByPoints` shuffles only within equal-point groups | `QuizVariant` |
| `Points` (`Question.Points`) | баллы | Per-question weight (1–5) and attempt score (`Correct` из `Total`) | `Mark` («отметка») |
| `Mark` / `MarkScale` / `MarkScaleBand` | отметка / шкала отметок / диапазон | Maps attempt percentage (`От %` — `До %`) to a grade label (e.g. `10` or `A`) in Control mode. Use «отметка», not «оценка» | `Points` («баллы») |
| `JoinCode` (`Code`) | код | Short code students enter on the Join page or open via `/take/{code}`; applies to quizzes, crosswords, typing texts, and the free-practice catalog | — |
| `TypingText` | текст (раздел «Печать») | Teacher-authored or built-in passage for keyboard practice; languages `RU` / `EN` / `BE` | `Quiz` / `Crossword` |
| `TypingCatalog` | Каталог для учеников (desktop) / Каталог текстов (student page) | Persistent catalog `JoinCode` that lets students pick a language and any opened text for untimed practice | single-text assignment via that text’s own код |
| Typing speed | зн/мин | Characters per minute shown in the typing player HUD and summary | WPM (shown only as a secondary pill for `EN`) |
| Normalize for keyboard | Нормализовать для клавиатуры | One-click mapping of typographic characters (`«»`, `—`, `…`, NBSP) to keys available on the target layout | Save integrity (drafts may still contain those characters) |
| `QuizAttempt` / `QuizAttemptStatus` | результат / попытка; `Opened` = «Вопрос N/M» (fallback «В процессе»), `Submitted` = «Завершено» | A student’s Control-mode run; stores answers, score, live question position, computer name / IP («Компьютер»), timestamps, and focus-loss count | Practice runs (not stored as attempts) |
| `QuizRun` | группа; «Новая группа», «Все группы» | Teacher-only grouping of attempts of one quiz (e.g. a class or subgroup taken at different times). Implicit: the active group collects new attempts; students never see or pick it. The Results panel shows a top group chip strip (active dot ●, overflow «Ещё (N)», per-chip «Переименовать…» / «Сделать текущей» / «Удалить группу…», inline «Новая группа» popover), an archived-group banner («Просмотр прошлой группы», «Сделать текущей», «К текущей»). Selection scopes attempts table, «Разбор ошибок» and «Обсудить с классом» to one group or all groups | `QuizAttempt` (single student attempt) |
| Focus loss (`FocusLossCount`) | Уходы | Count of tab/app blur events during an attempt (soft signal, not proof of cheating) | — |
| Manual override / Promote to key | Зачесть / Поставить / Отменить; «Добавить … в ключ теста» | Per-attempt manual points override on an open-text answer; promoting adds that answer to the quiz key and regrades matching attempts | — |
| Save integrity vs. Readiness | «Готов к прохождению» (`QuizReadiness`) | Save integrity (`Quiz.EnsureIntegrity`) allows saving incomplete drafts; readiness gates whether students can take a quiz | Mixing readiness rules into save validation |
| Package vs. Word export | Пакет (`.sidquiz`, `.sidcross`) vs. Экспорт в Word (`.docx`) | Packages are lossless zip/JSON import-export archives (with images for quizzes); `.docx` is a printable sheet (`QuizDocxWriter`) | — |
| `Crossword` / `CrosswordEntry` | кроссворд / слова и описания | Grid generated from `WORD - clue` lines; students solve it in the browser without attempt collection | `Quiz` |
| Materials (`MaterialSelection` / `MaterialPickerViewModel`) | Материалы | Optional sources searched by LLM tools (`MaterialFolderTools`) during quiz/variant/crossword generation (text files only): built-in packs «StepInDev» and «Программы по инф-ке РБ 2026/2027» shipped in the app, plus custom folders/files attached as chips in the «+ Материалы» picker. Quiz and crossword selections persist separately (`QuizMaterials` / `CrosswordMaterials`); a root `AGENTS.md` in a custom folder feeds the system prompt | «Папка с материалами» (legacy single-folder field, migrated on load) |

## Hosts & player surfaces

| Term | Route / tag / class | Role |
| --- | --- | --- |
| Classroom student host | `QuizWebHost` (desktop in-process Kestrel, configurable port) | Serves student join/take/crossword/typing pages and `/api/quizzes/*`, `/api/crosswords/*`, `/api/typing/*` |
| Join page | `GET /` (`POST /join`) | Landing page where students type a `JoinCode` |
| Take page | `GET /take/{code}` | Hosts `<stepindev-quiz-session>` (quizzes), `<stepindev-crossword>` (crosswords), `<stepindev-typing>` (one typing text), or `<stepindev-typing-catalog>` (free-practice catalog) |
| Session gate | `<stepindev-quiz-session>` (`session/quiz-session-element.ts`) | Collects ФИО, creates/resumes a per-tab `sessionStorage` attempt, locks already-submitted tabs, then mounts `<stepindev-player>` |
| Student player | `<stepindev-player>` (`player/player-element.ts`) | Renders quiz questions, timer, practice checks, and answer recovery |
| Crossword player | `<stepindev-crossword>` (`crossword/crossword-element.ts`) | Renders interactive student crossword grid and clues |
| Typing player | `<stepindev-typing>` (`typing/typing-element.ts`) | Strict inline typing practice with speed (`зн/мин`), accuracy, wrong-layout banner, optional visual keyboard, and finger-zone palm diagrams |
| Typing catalog | `<stepindev-typing-catalog>` (`typing/typing-catalog-element.ts`) | Student catalog: language tabs, grouped category sections with a numeric progress count («N из M») and key-shaped row numbers, per-tab session progress (`sessionStorage`) with a quick reset action, and text rows that open `<stepindev-typing>` |
| Class-discussion host (review) | `ReviewWebHost`, `GET /review/{quizId}` + `<stepindev-quiz-review>` | Loopback-only browser view opened via «Обсудить с классом» for projector discussion; toggles «Частая ошибка» and «Верный ответ» overlays and sorts «По порядку» / «Сначала сложные» |

## Desktop UI regions

| Region | Russian UI label / context | View |
| --- | --- | --- |
| Top server bar | Window header (`HeaderBar`, merged into the title bar when extended client area is active): Запустить / Остановить веб-сервер, Порт, Адрес, save-status pill | `MainWindow.axaml` |
| Section rail | Left switcher: «Тесты» / «Кроссворды» / «Печать» (top card), «Настройки» button & flyout (bottom card), and app version label underneath | `MainWindow.axaml` |
| Library tree | Shared left folder/item pane (`LibraryTreeView`) for тесты, кроссворды, and тексты: collapsible section header «МОИ ТЕСТЫ» / «МОИ КРОССВОРДЫ» / «МОИ ТЕКСТЫ» with inline actions (Создать, Сгенерировать, Новая папка, Импорт) and item count; search box «Поиск…» (title, folder name, or код; empty state «Ничего не найдено» + «Сбросить поиск»); sort menu «По названию» / «Недавно изменённые» / «Недавно проведённые» (quizzes only). «По названию» keeps the folder tree with per-folder item counts; date sorts flatten items into collapsible groups «Сегодня», «Вчера», «За последние 7 дней», «За последние 30 дней», «Ранее» (plus «Не проводились» for untaken quizzes). Search still matches folder names; in date-grouped view row tooltips add «Папка: …». Item rows are a single line (icon, title, optional «ВN» / language pill); practice quizzes use the teal open-book icon. Drag-and-drop moves custom items between folders and the root drop zone. When a built-in catalog is present, a second collapsible «ВСТРОЕННЫЕ» section shares the same outer scroll. The row tooltip shows «Проведён» (quizzes), «Изменён», «Создан». A «… — вариант N» title shows as a «ВN» pill, and its base quiz gets «В1» | `LibraryTreeView.axaml` (inside `QuizWorkspaceView` / `CrosswordWorkspaceView` / `TypingWorkspaceView`) |
| Quiz editor header | Flush-left «Название теста», Add split-button (`+` / «Сгенерировать вопросы…» / «Вставить вопрос»), Undo/Redo, `JoinCodeStatusButton` (Join Code pill when ready; amber «Не готов» pill + issues flyout when not ready), Open in browser (disabled while not ready), `Ещё` menu | `QuizEditorHeaderBar.axaml` |
| Quiz editor tabs | «Вопросы» / «Результаты» | `QuizEditorView.axaml` |
| Taking settings strip | Right-aligned pill bar next to tabs: Mode, Time limit («Время на тест»), Question shuffle, Mark scale | `QuizTakingSettingsStrip.axaml` |
| Prompt editor | Framed question text box with toolbar (inline code, code block, table, image, «Предпросмотр») | `PromptEditorControl.axaml` |
| Results panel | Wrapping group chip strip above the sub-tabs (`QuizRunsStripView`: leading «+ Новая группа» inline flyout, then group chips with active dot, «Ещё (N) ▾» overflow, «Все (N)»; per-chip «Переименовать…» / «Сделать текущей» / «Удалить группу…»; archived-group banner), sub-tabs «По ученикам» (attempts table, grouped under clickable group headers in «Все группы»; row context menu has only «Переименовать…» / «Удалить…». Rows support hover multi-select checkboxes (Shift+click for a range, tri-state header checkbox, `Esc` to clear) with a contextual selection bar (`×` «Снять выбор», «Выбрано: N», «В группу ▾» opening the move popover, and «Удалить»), and student rows can be dragged onto group chips, group dividers in «Все», or «+ Новая группа» to move them (a multi-selection drags together)) and «Разбор ошибок» (per-question accuracy bars), plus «Обсудить с классом»; the far-right `⋯` overflow only clears results | `QuizAttemptsPanelView.axaml`, `QuizRunsStripView.axaml`, `QuizRunsController`, `QuizErrorAnalysisView.axaml` |
| Attempt answers window | Modal opened from a student row («Ответы»): shows answers, «Эталон», manual override, and promote-to-key banner | `QuizAttemptAnswersWindow.axaml` |
| Crossword details / editor | Right-pane preview (`CrosswordDetailsView`) vs. modal editor (`CrosswordWindow`) for editing words, clues, and regenerating layout | `CrosswordDetailsView.axaml`, `CrosswordWindow.axaml` |
| Typing workspace | Left pane: standalone «Каталог для учеников» card (subtitle «Ученики выбирают текст сами», trailing chevron, left accent bar when active) 12 px above shared `LibraryTreeView` (single-line card header «Отдельные тексты» above the search bar) with search and sort, collapsible «МОИ ТЕКСТЫ» (inline «Новый текст» / «Новая папка» / «Импорт .txt», empty state «Пока нет своих текстов» + «Создать», folder counts, drag-and-drop, amber dot on draft rows) and «ВСТРОЕННЫЕ»; right pane: text editor or catalog settings (live text counts, empty-catalog readiness pill and warning). Custom-text header: flush-left title, language combo, `JoinCodeStatusButton` (Join Code pill when ready; amber «Не готов» pill + issues flyout when not ready), Open in browser (disabled while not ready), `Ещё → Копировать адрес` (disabled while not ready). Custom-text context menu: «Экспорт в .txt…» / «Удалить…». Built-in context menu and editor flyout: «Дублировать в мои тексты» | `TypingWorkspaceView.axaml`, `TypingTextEditorView.axaml`, `TypingCatalogSettingsView.axaml` |

## Copy reminders

- Russian UI uses «кавычки-ёлочки», em-dash `—`, and ellipsis `…` on menu items that open a dialog.
- Prefer «тест» (not «викторина»), «отметка» (for mark-scale grade, not «оценка»), «баллы» (for points), and «Практика» / «Контроль» (not «тренировка»).
