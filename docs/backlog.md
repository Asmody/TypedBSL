## Текущий backlog

### P1 — важно для beta, не блокер

| # | Пункт | Комментарий |
|---|---|---|
| P1-1 | **Bounds generics** `<T: Число>` | ✅ Реализовано. Снимает `T + 1` в generic-телах |
| P1-2 | **Комментарии (leading)** | ✅ Реализовано. Для code review |
| P1-3 | **Self-recursive методы** | ✅ Реализовано: fixpoint в `SemanticAnalyzer.CollectModuleDeclarations` (Phase B.2) и `ProjectSymbolTable.Build` (Pass 2c). `N+1` итераций (N = число Records) для цепочек взаимной рекурсии. |
| P1-3b | **Self-recursive field types** | `Record A(Inner: A)` — `Inner` резолвится в `NamedType("A")` вместо `RecordType(A, ...)` (Phase A ещё не построила A при построении полей A). Требует отдельного fixpoint для полей. Отдельная задача. |
| P1-4 | **Cross-module Records в полях других Records** | ✅ Реализовано. `Record Container(Inner: Point) Экспорт` в A — `Inner: NamedType("Point")` |
| P1-5 | **Qualified type names в аннотациях** `Перем P: A.Point` | ✅ Реализовано: `A.Point` в `ResolveTypeRef` и `ProjectSymbolTable.Build.Resolve` резолвится через `ResolveQualified`. Работает в параметрах, возвратах, полях Record, union-альтернативах. `ЭтоТипЗнч(X, A.Point)` — P3-10. |

### P2 — после beta

| # | Пункт | Комментарий |
|---|---|---|
| P2-1 | **Union-типы** `T \| U` | ✅ Реализовано. Foundation без narrowing. |
| P2-1a | **Narrowing через `ЭтоТипЗнч`** | ✅ Реализовано. Базовый narrowing в `Если`/`ИначеЕсли`/`Иначе`/`Пока`, инверсия через `НЕ`, накопление негативов в цепочке. Limitations: ternary, `X <> Неопределено`, platform-types, `TypeVar`, multi-guard. |
| P2-1d | **Narrowing в ternary** | `?(ЭтоТипЗнч(X, A), X.Field, default)` — X.Field не сужается. Отдельная задача, другой AST-узел. |
| P2-1e | **Narrowing по `X <> Неопределено`** | Сужение union путём удаления `Undefined`-альтернатива. Отдельный паттерн, отдельная задача. |
| P2-1f | **Platform-type narrowing** | `ТипЗнч(X) = Тип("Запрос")` → X = `Запрос`. Требует `ТипЗнч`/`Тип` как распознаваемый guard. |
| P2-2 | **Pattern matching** | ✅ Реализовано: `Выбор`/`Когда`/`Иначе`/`КонецВыбора`. Expression-only, exhaustiveness через union, narrowing в ветках, mixed literal+type patterns, nested cases. Codegen — desugar в If-цепочку. |
| P2-2b | **Guards в `Выбор`** | `Когда X > 0 И X < 18 => ...` — явный condition после паттерна. В C#/Rust/Scala — `when`/`if`. Отдельный синтаксис (тип + `когда`). |
| P2-2c | **Or-patterns** | `Когда A \| B => ...` — группировка альтернатив. |
| P2-2d | **Bind в `Выбор`** | `Когда Ok как V => V.Value` — синтаксический сахар над narrowing. Позволяет короче, чем `R.Value` при длинных именах. |
| P2-2e | **Destructuring** | `Когда Ok {Value: v} => v` — извлечение полей. Синтаксис без `{}` — открытый вопрос. |
| P2-2f | **Nested patterns** | `Когда Ok(Point p) => ...` — паттерн внутри паттерна. |
| P2-2x | **Reachability literals** | Два `Когда 0` — второй недостижим. Сейчас не диагностируется (только type-patterns). |
| P2-2y | **Platform-types в patterns** | `Когда Запрос => ...` для `X: Запрос \| Массив`. Требует `ТипЗнч(X) = Тип("Запрос")` в desugar. |
| P2-3 | **`Соответствие<K, V>`** | ✅ Реализовано: `MapType(Key, Value)`, парсинг `Соответствие<K, V>`, совместимость (ковариантность), `Для Каждого Пара` → `{Ключ: K, Значение: V}`, платформенные методы через реестр (`.Количество()`, `.Вставить()`, `.Получить()` → `Любое`). |
| P2-3b | **Intrinsic'и на `MapType`** | `.Преобразовать(pair => ...)`, `.Фильтр(...)`, `.Свернуть(...)` на `Соответствие<K, V>`. Сейчас — только через `Для Каждого` + аккумулирование в Array. Отдельная задача. |
| P2-4 | **Client-context record methods** | Fixpoint по контекстам, per-context helpers |
| P2-5 | **Cross-module field-functions** | `H.F(args)` где H из другого модуля |
| P2-6 | **Spread сохраняет nominal identity** | `{...p, Z: 3}` где `p: Record` — компилятор теряет nominal |
| P2-7 | **Методы платформенных объектов с generics** | `PlatformTypeRegistry` с parameterized-сигнатурами: `M.Получить(k): V` на `Соответствие<K, V>`, `A.Получить(i): T` на `Массив<T>`, `.Добавить(x: T)`. Требует расширения JSON-формата (`"params": ["K"], "return": "V"`) и `TypeOfCall` с `TypeVar`-unification. |
| P2-8 | **`ТаблицаЗначений` + overload** | Аналогично `Соответствие` |
| P2-9 | **`Alias` (structural + functional)** | Отложен — `Record` покрывает, Alias нужен только для `(Структура) => Массив<Строка>` |
| P2-10 | **`Record` с generic-полями** | `Record Pair<T>(First: T, Second: T)` |

### P3 — v1.x или «если понадобится»

| # | Пункт | Комментарий |
|---|---|---|
| P3-1 | **`Ждать` вне `Асинх`** — валидация | Парсер не ловит, runtime падает молча |
| P3-2 | **Async lambdas** | `асинх x => { ... }` с `Ждать` |
| P3-3 | **Records в `&НаСервереБезКонтекста`** — методы | Конструкторы работают, методы — нет |
| P3-4 | **`--module-type=command`** | Модули команд |
| P3-5 | **Явный return type в лямбде** `(x: T): R => ...` | Сейчас контекстный вывод |
| P3-6 | **Generic methods в Records** | `<T>` на методе |
| P3-7 | **Default-значения полей Record** | `Record Point(X: Число = 0)` |
| P3-8 | **Void-методы Record** (`Процедура`) | Сейчас только `Функция` |
| P3-9 | **Bilingual platform functions** (`StrLen`) | Только русские имена |
| P3-10 | **`ЭтоТипЗнч(p, A.Point)`** — qualified identifier | Сейчас только литерал или unqualified через `#Использовать` |
| P3-12 | **Alias generic** `Alias Pair<T>` | Только после unions |
| P3-13 | **`TypeOfTernary` возвращает union** | `?(cond, 5, "hi")` → `Union([Number, String])`. Сейчас возвращает `Unknown` (permissive). Имеет смысл только вместе с narrowing (P2-1a): без narrowing union из ternary фактически хуже `Unknown`. |
| P3-14 | **Синтаксический сахар `T?`** | `T?` → `Union([T, Undefined])` в `AstBuilder`. Без изменений в семантике. |
| P3-15 | **`Неопределено` / `Null` как имя типа** | Расширить `qualifiedName` до `typeNamePart (DOT typeNamePart)*` где `typeNamePart : IDENTIFIER \| UNDEFINED \| NULL`. Требует регенерации `VisitQualifiedName` в `AstBuilder` (сейчас `qn.IDENTIFIER()` возвращает массив) и синхронизации `ProjectSymbolTable.Build.Resolve`. Разблокирует `T \| Неопределено`, `X: Неопределено` в аннотациях. |

### P4 — долги и housekeeping

| # | Пункт | Комментарий |
|---|---|---|
| P4-1 | **Унификация free-vars** (4 копии в `Defunctionalizer`, `LambdaMaterializer`, `BslCodeGenerator`) | `Semantics/FreeVarCollector.cs` — один файл вместо трёх |
| P4-2 | **Унификация `Walk`/`WalkStmt`/`CollectFreeVars`** | То же, ~400 строк в одном файле |
| P4-3 | **Унификация `ResolveTypeRef`** (`SemanticAnalyzer.ResolveTypeRef`, `SemanticAnalyzer.ResolveTypeRefWithRecords`, `ProjectSymbolTable.Build.Resolve`, `TypeConversion.FromRef`) | **Четыре** копии логики «резолвинг TypeRef → Type». При правке одной — grep остальные. `UnionTypeRef`-case добавлен во все четыре; при следующей правке синхронизировать. |
| P4-4 | **Формат диагностик** — смешаны русский/английский | Аудитория русскоязычная → все пользовательские сообщения на русском. Имена типов, API и концепций (`union`, `TypeVar`, `generic`) — как есть, без перевода. Внутренние сообщения (`[internal]`) — на английском. Пройтись по всей кодовой базе: `SemanticAnalyzer`, `TypeCompat`, `TypeUnifier`, `BslCodeGenerator`. |
| P4-5 | **`IntrinsicInlinePositions`** — синхронизация таблицы в `EscapeAnalysis` + `Defunctionalizer` | В `IntrinsicRegistry` — рядом с регистрацией |
| P4-6 | **`--preserve-parens`** — опция сохранять пользовательские скобки | Обсуждаемо, сейчас дропаются |
| P4-7 | **`CompiledModule` в тестах** — проверить, что все `new CompiledModule(...)` используют 4 аргумента | После добавления `RelativePath` |
| P4-8 | **`SemanticRecheck`** — переосмыслить или удалить | False positives на lowered AST, `CreateWithRecheck()` только |
| P4-9 | **`Новый Массив` + `Добавить(X)` → `ArrayType(X)`** — flow analysis | Сейчас `NamedType("Массив")` |
| P4-10 | **Валидация `platform-functions.json` в CI** | Тест на каждое `return`/`params` |
| P4-11 | **Список зарезервированных слов** в README | `Raise`, `Function`, `If`, ... — для пользователей |
| P4-12 | **Multiline-строки в отдельный lexer mode** | `STRINGSTART` → `pushMode(MULTILINE_MODE)`, `STRINGTAIL` → `popMode`. Внутри режима — `STRINGPART`/`STRINGTAIL` без предиката `atLineStart`. Вне режима — `\|` всегда `BAR`. Устранит ограничение union-через-перенос. Потребует синхронизации с preprocessor-правилами (они сейчас работают в default mode и участвуют в `multilineString` парсера). |
| P4-13 | **Системная дедупликация диагностик** | `SemanticAnalyzer` может выдавать одинаковые `(Span, Message)` дважды: `ResolveTypeRef` для params вызывается из `CollectModuleDeclarations` и `CheckFunction`, плюс рекурсивно из `UnionTypeRef`/`ArrayType`/`FunctionTypeRef`. Сейчас точечные дедупы через `.Any()` — костыль. Унифицировать: либо в `Analyze` в конце фильтровать по `(Span, Message)`, либо на уровне `Diagnostic`-коллектора. Связано с P4-3 (унификация `ResolveTypeRef`). |
| P4-14 | **Линтер-правила** | Компилятор проверяет soundness, не осмысленность. `Перем X: Неопределено;` / `Переменная: Null` / `Функция F(): Неопределено` — валидны, но бессмысленны. Вынести в отдельный `--lint`-режим с набором правил (по образцу ESLint/Clippy). Не блокер, но улучшает UX для новых пользователей. |
| P4-15 | **`ControlCommentApplyPass` отсутствует в `ProjectPipeline.ProcessModule`** | Расхождение с `CreateDefault`: control comments (`//@...`) не применяются в multi-module компиляции. Проверить намеренность; если баг — синхронизировать списки pass'ов (или унифицировать их — см. P4-16). |
| P4-16 | **Унификация списков pass'ов** | `CreateDefault`, `CreateWithRecheck`, `ProjectPipeline.ProcessModule` — три списка, легко расходятся. Вынести в `static IAstPass[] BuildDefaultPasses(...)` и `BuildProjectPasses(...)`; `CreateWithRecheck` = `BuildDefaultPasses().Append(SemanticRecheckPass)`. |
| P4-17 | **Валидация итерируемости в `Для Каждого`** | Сейчас `Для Каждого X Из 5` → `X: Unknown`, без диагностики. В 1С — runtime error. Ловить на compile time: определить iterable-типы (`ArrayType`, `MapType`, `NamedType("Структура")`, `NamedType("ТаблицаЗначений")`, коллекции объектов), для не-iterable (`PrimitiveType`, `FunctionType`) — `Error`. Edge cases: `RecordType` (runtime итерируется, но элементы не typed), `NamedType` неизвестных платформенных типов, `TypeVarType`. Требует списка iterable-типов (возможно — расширить `platform-types.json`). |
| P4-18 | **`AstBuilder.Span` — widening bug** | (1) `IdentifierExprAst` в `VisitComplexIdentifier` / `VisitGlobalMethodCall` получает `SpanOf(context)` всего выражения (`R.Field`, `G(args)`) вместо `SpanOf(IDENTIFIER())`. (2) `SpanOf(accessProperty)` покрывает только `.Member`, `SpanOf(accessIndex)` — только `[i]`, не включая base (`R` в `R.Field`, `A` в `A[i]`). Влияет на hover: `NodeAtPosition` на базовом идентификаторе compound-выражения возвращает `StmtAst` (не Expr) → `GetTypeAtPosition` → `null`. В `AstQuery.NodeAtPosition` частично компенсируется «smallest span wins», но для базового идентификатора — нет. Тесты `QueryTests` обходят (hover на member/index, не на base). Правильный фикс: `SpanOf(context.IDENTIFIER())` + `SpanOf(baseContext)` при `MemberAccess`/`IndexAccess`; проверить регрессии в `Diagnostic.Span` (много тестов проверяют точные позиции). |
| P4-19 | **Унификация visitor'ов обхода AST** | `CheckStmt`/`CheckBlock`/`CheckFunction` в `SemanticAnalyzer` (эмитят диагностики, обходят весь блок) и `WalkToPosition`/`WalkStmtToPosition`/`Walk*ToPosition` (не эмитят, останавливаются на нужном statement) — параллельные visitor'ы с почти идентичной структурой ветвления. При добавлении нового `StmtAst`-подтипа надо править в двух местах; при расхождении — subtle bugs (hover не видит narrowing, который семантика применила). Унифицировать: общий visitor с `visitChildren` + `Func<StmtAst, Scope, Scope>` callback (diagnostic vs narrowing). Или: `Walk*ToPosition` как частный случай `CheckStmt` с early-exit и suppress-diagnostics. |
| P4-20 | **Переменная цикла `Для X = A По B` не декларируется в scope** | В `CheckStmt` case `ForStmtAst` переменная `X` не попадает в scope — `X` в теле всегда `Unknown`. В `WalkForToPosition` (LSP) я shadowing'ю её как `Число`, но это **рассинхронизация** с семантикой: hover показывает `Number`, а `TypeOf` в `CheckStmt` — `Unknown`. Fix: добавить `scope.TryDeclare(X, Type.Number, Variable)` в `CheckStmt` case `ForStmtAst`. Одна строка, но **проверить тесты** — могут появиться новые диагностики в существующем коде (`Для X = 1 По 10 Цикл X * 2` раньше давало `Unknown * Number → Unknown`, теперь `Number * Number → Number`). |
| P4-21 | **Error recovery для incomplete code в LSP** | `P.` (без member), `R.` (незакрытая скобка), `Выбор X Когда` (без веток) — не парсятся, completion/hover не работает. ANTLR `DefaultErrorStrategy` вставляет missing tokens, но `parse.Success=false` → `MakeProvider` падает в тесте. Для LSP нужен partial AST: либо принять `parse.Tree` даже при `Success=false` (с проверкой, что AST валиден для запроса), либо preprocess: дописать `DUMMY` в конец buffer'а перед parse, отфильтровать результаты. Отдельная задача, не блокер для MVP (completion работает на complete member-access). |
| P4-22 | **LSP: API OmniSharp 0.19.x + namespace collisions + union-типы** | (1) API-отличия 0.19.x: `CreateRegistrationOptions` вместо `GetRegistrationOptions`; `TextDocumentSyncRegistrationOptions`; `TextDocumentSelector`; abstract `Handle(DidSaveTextDocumentParams)`, `Handle(CompletionItem)`; `Change` не virtual. (2) **Namespace collisions**: `Diagnostic`, `DiagnosticSeverity` — алиасы `BslDiagnostic`, `BslSeverity`, `BslSpan`. (3) **Union-типы** OmniSharp: `MarkedStringsOrMarkupContent`, `StringOrMarkupContent`, `LocationOrLocationLink` — явный конструктор `new MarkedStringsOrMarkupContent(markup)`, неявной конверсии нет. (4) `docs/lsp-api.md` — чеклист «как написать handler». |

### P5 — финальная цепочка

| # | Пункт | Комментарий |
|---|---|---|
| P5-1 | **Span hygiene** | `BuildSpecialization` → `call.Span`, `__cap_N` → span захвата |
| P5-2 | **Source map** (TBSL ↔ BSL ↔ runtime) | По образцу TS |
| P5-3 | **DAP (debug adapter) поверх 1С** | VS Code ↔ DAP ↔ 1С |
| P5-4 | **VS Code extension** (подсветка + отладка) | TextMate grammar для `.tbsl` + DAP клиент |
| P5-5 | **Semantic tokens в playground** | Blazor WASM даёт доступ к AST на C#-стороне. Пробежать по AST, эмитить (span, kind) для типов / функций / переменных / Records. В Monaco — через JS-interop или свой рендер. Устраняет неоднозначность `Число` (тип vs функция). Не блокер, но улучшает UX. |
| P5-6 | **Incremental reparse** | Полный reparse при изменении документа. Для 1000+ модулей нужен incremental (по крайней мере по функциям). Требует пересмотра `BslParserService.Parse` — либо diff-based, либо reparse только изменённого `FuncDeclAst`. |
| P5-7 | **Инкрементальный `ProjectSymbolTable`** | `Build` строит всё с нуля при любом изменении. Для больших проектов — пересобирать только затронутые модули (transitive closure по `#Использовать`). |
| P5-8 | **Параллельная диагностика модулей** | `ProjectPipeline` обрабатывает модули последовательно. Можно `Parallel.ForEach` — каждый модуль независим (кроме `ProjectSymbolTable`). Ускорение ×N-core. |
| P5-9 | **Персистентный кэш** | При перезапуске LSP — восстановить AST/diagnostics из диска. Сейчас — всё заново. |
| P5-10 | **Рефакторинг `SemanticAnalyzer` для кэширования scope** | `Scope` по позиции строится заново каждый запрос (фасад B). Для больших файлов — кэшировать scope per-function при analyze, отдавать через `Query`. Это «A» из моего вопроса. |

### P6 — опциональное, не блокер

| # | Пункт | Комментарий |
|---|---|---|
| P6-1 | **Iterable protocol** | `IEnumerable`-подобный, для `ТаблицаЗначений`/`РезультатЗапроса`/`Соответствие` |
| P6-2 | **DCE** — удаление мёртвых runtime-версий HoF | оптимизация |
| P6-3 | **Alias-анализ лямбд** — extension INLINE | оптимизация |
| P6-4 | **Chain-if → tree в диспетчере** | O(N) → O(log N) |
