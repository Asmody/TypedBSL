# Backlog TypedBSL

Актуально на: **v0.3.0-beta**. Приоритеты: **P1** — блокер, **P2** — система типов
(v0.4.0), **P3** — ergonomics (v0.5.0), **P4** — техдолг, **P5** — инструменты и
производительность, **P6** — опционально.

> **Пункты backlog'а — наброски, а не решения.** Формулировка и предложенное
> решение в каждой строке — это гипотеза, а не обязательство. Идея попадает в
> план только после двух барьеров: (1) сверка с аналогами в C#/TypeScript,
> (2) оценка влияния на развитие проекта в целом. Конкретный синтаксис/формат
> (например, `.d.tbsl`) фиксируется при реализации, а не в backlog'е.

## Дорожная карта

| Этап | Цель | Ключевые пункты |
|---|---|---|
| **v0.4.0** | Закрыть дыры в системе типов | P2-7, P2-3b, P2-1f+P2-2y, P2-4, P2-5, P2-6, P2-2b…f, P2-10, P2-8, E1–E3 |
| **v0.5.0** | Ergonomics, записи, interop | P3-2, P3-8, P3-7, P3-6, P3-5, P3-14, P3-13, P3-16, P3-1, P3-9, E4–E7 |
| **Tooling** | LSP, source map, VS Code | P4-3, P4-16, P4-19, P4-17, P4-18, P4-21c/d, P5-2, P5-3, P5-4, P5-5 |
| **Scale** | Производительность на больших проектах | P5-6…9, P5-14, P5-18, P6-2, P6-4 |

### Обоснование приоритетов

1. **P2-7** (generic-сигнатуры платформенных методов) — крупнейшая дыра в
   soundness: `M.Получить(k)` / `A.Получить(i)` / `A.Добавить(x)` возвращают
   `Любое`/`Unknown`, вынуждая к кастам. Затрагивает каждый `Соответствие` и
   `Массив` с generic-типом.
2. **P2-4** (методы Records в `&НаКлиенте`) — реальный блокер: клиентские модули
   1С повсеместны, а Records с методами сейчас эмитятся только в серверном
   контексте (работают лишь конструкторы).
3. **P2-1f/P2-2y** (narrowing платформенных типов) — `Запрос | Массив` и т.п.
   union'ы не сужаются, т.к. `ЭтоТипЗнч` смотрит маркер `__typedbsl_type`, который
   есть только у Records.
4. **P2-3b/P2-2b…f** — эргономика (intrinsics на `MapType`, guards/bind/destructuring
   в `Выбор`) — не блокеры, но сильно влияют на читаемость.
5. **P3-2** (async-лямбды) — `Ждать` централен для 1С; сейчас запрещён в
   escape-лямбдах.
6. **E1–E3** (внешние декларации `.d.tbsl`) — interop с легаси: сегодня любой вызов
   общего модуля конфигурации (`_JSON.ИзСтроки(...)`, `ОбщегоНазначения.…`) —
   `Unknown`, типизация затухает на границе с легаси.

## Вычеркнуто (реализовано в v0.2.0–v0.3.0)

Сверено с release-notes и кодом. Подробности — в `docs/release-notes/`.

- **P1-1** Bounds generics `<T: Число>` — v0.2.0.
- **P1-2** Leading-комментарии сохраняются — v0.2.0.
- **P1-3** Self-recursive методы (`A.M().M()`) — fixpoint, v0.3.0.
- **P1-4** Cross-module Records в полях — v0.2.0/v0.3.0.
- **P1-5** Qualified type names `A.Point` в аннотациях — v0.3.0.
- **P2-1/P2-1a** Union-типы + narrowing (`ЭтоТипЗнч`) — v0.3.0.
- **P2-1d** Narrowing в ternary — v0.3.0.
- **P2-1e** Narrowing `X <> Неопределено` / `X = Неопределено` / `X <> Null` / `X = Null` — v0.3.0.
- **P2-2** `Выбор`/`Когда`/`Иначе`/`КонецВыбора` + exhaustive checking — v0.3.0.
- **P2-2x** Reachability литералов (два `Когда 0` — ошибка) — v0.3.0.
- **P2-3** `Соответствие<K, V>` (парсинг, `MapType`, `Для Каждого Пара`) — v0.3.0.
- **P2-11** Platform type inference без метаданных (теперь через `PlatformType`,
  не `RecordType`; `HasUnknownFields` переехал на `PlatformType`) — v0.3.0.
- **P2-11a** Root completion `Справочники.` → имена (`KnownPlatformNames`) — v0.3.0.
- **P3-10** `ЭтоТипЗнч(p, A.Point)` (qualified guard) — v0.3.0.
- **P3-15** `Неопределено` / `Null` как имя типа — v0.3.0.
- **P4-21b** Dummy-preprocess для completion после `.` — v0.3.0.
- **P4-26** Debug-логи из LSP убраны — v0.3.0.
- **P5-17** Кэш `PlatformTypeFactory` (`ConcurrentDictionary`) — v0.3.0.

## P1 — блокеры

| # | Пункт | Комментарий |
|---|---|---|
| P1-3b | **Self-recursive field types** | `Record A(Inner: A)` — `Inner` резолвится в `NamedType("A")` вместо `RecordType(A, …)`: при построении полей A сам A ещё не готов. Нужен отдельный fixpoint для полей (по образцу P1-3 для методов). |

## P2 — система типов (v0.4.0)

| # | Пункт | Комментарий |
|---|---|---|
| P2-7 | **Generic-сигнатуры платформенных методов** | `M.Получить(k): V` на `Соответствие<K, V>`, `A.Получить(i): T` / `A.Добавить(x: T)` на `Массив<T>`. Требует расширения JSON (`"params": ["K"], "return": "V"`) и `TypeOfCall` с TypeVar-unification. Закрывает `Любое`. |
| P2-3b | **Intrinsics на `MapType`** | `.Преобразовать(pair => …)`, `.Фильтр(…)`, `.Свернуть(…)` на `Соответствие<K, V>` (сейчас — только `Для Каждого` + аккумулирование в `Массив`). |
| P2-1f | **Platform-type narrowing** | `ТипЗнч(X) = Тип("Запрос")` → `X: Запрос`. Требует распознавания `ТипЗнч`/`Тип` как guard (сейчас `MatchTypeGuard` принимает только `ЭтоТипЗнч` и `<> Неопределено`). |
| P2-2y | **Platform-types в patterns** | `Когда Запрос => …` для `X: Запрос \| Массив`. Требует `ТипЗнч(X) = Тип("Запрос")` в desugar. |
| P2-4 | **Client-context record methods** | Методы Records в `&НаКлиенте` (сейчас работают только конструкторы, helper'ы эмитятся в серверный контекст). Fixpoint по контекстам, per-context helpers. |
| P2-5 | **Cross-module field-functions** | `H.F(args)` где `H` — field из другого модуля. |
| P2-6 | **Spread сохраняет nominal identity** | `{...p, Z: 3}` где `p: Record` — компилятор теряет nominal, результат — `StructType` без маркера. |
| P2-10 | **`Record` с generic-полями** | `Record Pair<T>(First: T, Second: T)`. |
| P2-8 | **`ТаблицаЗначений` + overload** | По аналогии с `Соответствие`. |
| P2-2b | **Guards в `Выбор`** | `Когда X > 0 И X < 18 => …` — явное условие после паттерна (`when`/`if` в C#/Rust). |
| P2-2c | **Or-patterns** | `Когда A \| B => …`. |
| P2-2d | **Bind в `Выбор`** | `Когда Ok как V => V.Value` — сахар над narrowing. |
| P2-2e | **Destructuring** | `Когда Ok {Value: v} => v` (синтаксис без `{}` — открытый вопрос). |
| P2-2f | **Nested patterns** | `Когда Ok(Point p) => …`. |

## E — Внешние декларации (.d.tbsl) — interop с легаси

Декларации без тел для общих модулей конфигурации (аналог `.d.ts` из TypeScript).
Позволяют один раз описать сигнатуры легаси-модуля (`_JSON`, `ОбщегоНазначения`) и
проверять вызовы, не переписывая сам модуль. Сейчас любой вызов такого модуля —
`Unknown`, типизация «затухает» на границе с легаси.

> ⚠️ **Набросок.** Решение по формату и подходу не финальное. Направление —
> `.d.tbsl` (по аналогии с TypeScript `.d.ts`), а не `.tbsd`. Детали прогоняются
> через два барьера (см. AGENTS.md).

### MVP (v0.4.0) — декларации вручную

| # | Пункт | Комментарий |
|---|---|---|
| E1 | **Манифест: `external` / `target`** | В `ModuleEntry` (`Compilation/ProjectManifest.cs`) добавить `external: bool` и `target: string?`. `name` обязан совпадать с `<Name>` объекта (`CommonModule.<Name>` для MVP). Обратно совместимо: System.Text.Json уже игнорирует неизвестные поля. |
| E2 | **Модуль-декларация (`.d.tbsl`)** | Флаг external на модели модуля (`CompiledModule`/`ProjectContext`). Пустые тела уже парсятся (`subCodeBlock : subVars? codeBlock`, `codeBlock : (statement \| preprocessor)*`). Пропуск кодогенерации для external-модулей. Валидация: external-модуль не должен содержать тел/переменных. |
| E3 | **Резолвинг `#Использовать "_JSON"` → типизация `_JSON.Метод(...)`** | External-модуль регистрируется в `ProjectSymbolTable` с сигнатурами (как обычный модуль, но без тел). Модульный вызов `_JSON.ИзСтроки(...)` типизируется по объявленной сигнатуре. Без `#Использовать` — по-прежнему `Unknown` (осознанно). Точка интеграции — там же, где типизируются cross-module вызовы `.tbsl`; P2-5 — смежная задача. |

### Phase 2 (v0.5.0) — генератор из bsldoc

| # | Пункт | Комментарий |
|---|---|---|
| E4 | **CLI `gen-extern` + извлечение сигнатур** | Читает `CommonModules/<Name>/Ext/Module.bsl`, берёт только `Экспорт` функции/процедуры; параметры, `Знач`, default-значения — из сигнатуры. |
| E5 | **bsldoc-парсер (std453)** | `//Параметры:` / `//Parameters:`, `//Возвращаемое значение:` / `//Returns:`. Ведущие дефисы, табы, `,` и `\|`, `Массив из X`, `<Булево>`, `Дата (момент времени)`. |
| E6 | **Маппинг типов + словарь** | Расширяемый JSON-словарь платформенных типов. `Булево/Число/Строка/Дата/Неопределено/Null` → тот же тип; `Произвольный/Любое` → без аннотации; `A, B, A \| B` → union; `Массив из X` → `Массив<X>`; metadata-тип только с суффиксом (`СправочникСсылка.Номенклатура`), иначе — без аннотации. |
| E7 | **Эмиттер `.d.tbsl` + `typedbsl.json` + отчёт** | Генерация `.d.tbsl`; идемпотентное добавление `external: true` в манифест; отчёт о неизвестных типах для ручной доработки. |

## P3 — ergonomics и записи (v0.5.0)

| # | Пункт | Комментарий |
|---|---|---|
| P3-2 | **Async lambdas** | `асинх x => { … }` с `Ждать`. |
| P3-8 | **Void-методы Record (`Процедура`)** | Сейчас только `Функция`. |
| P3-7 | **Default-значения полей Record** | `Record Point(X: Число = 0)`. |
| P3-6 | **Generic methods в Records** | `<T>` на методе. |
| P3-5 | **Явный return type в лямбде** | `(x: T): R => …` (сейчас контекстный вывод). |
| P3-14 | **Синтаксический сахар `T?`** | `T?` → `Union([T, Undefined])` в `AstBuilder`. |
| P3-13 | **`TypeOfTernary` возвращает union** | `?(cond, 5, "hi")` → `Union([Number, String])` (сейчас `Unknown`). Имеет смысл вместе с narrowing. |
| P3-16 | **`Новый Соответствие<K, V>`** | Generic type args в `Новый` (сейчас — только `Новый Соответствие` + аннотация). |
| P3-1 | **`Ждать` вне `Асинх` — валидация** | Парсер не ловит, runtime падает молча. |
| P3-9 | **Bilingual platform functions** | `StrLen` и т.п. — сейчас только русские имена. |
| P3-3 | **Records в `&НаСервереБезКонтекста`** | Конструкторы работают, методы — нет. |
| P3-4 | **`--module-type=command`** | Модули команд. |

## P4 — техдолг и housekeeping

| # | Пункт | Комментарий |
|---|---|---|
| P4-3 | **Унификация `ResolveTypeRef`** | Четыре копии (`SemanticAnalyzer.ResolveTypeRef`, `ResolveTypeRefWithRecords`, `ProjectSymbolTable.Build.Resolve`, `TypeConversion.FromRef`). При правке одной — grep остальные. |
| P4-16 | **Унификация списков pass'ов** | `CreateDefault`, `CreateWithRecheck`, `ProjectPipeline.ProcessModule` — три списка. Вынести в `BuildDefaultPasses(...)` / `BuildProjectPasses(...)`. |
| P4-19 | **Унификация visitor'ов обхода AST** | `CheckStmt` (эмитит диагностики) и `Walk*ToPosition` (LSP) — параллельные visitor'ы с почти идентичной структурой. Общий visitor с `visitChildren` + callback. |
| P4-17 | **Валидация итерируемости в `Для Каждого`** | `Для Каждого X Из 5` → `X: Unknown` без диагностики (в 1С — runtime error). Ловить на compile time по списку iterable-типов. |
| P4-18 | **Span widening (пункт 3)** | `SpanOf(accessProperty)` = только `.Member`, `SpanOf(accessIndex)` = только `[i]`, без base. Фикс — `SpanOf(baseContext)` при `MemberAccess`/`IndexAccess`. |
| P4-20 | **Переменная цикла `Для X = A По B`** | В `CheckStmt` case `ForStmtAst` переменная не декларируется → `X: Unknown`. Фикс — `scope.TryDeclare(X, Type.Number, Variable)`. Проверить тесты. |
| P4-21c | **Diagnostics silent на incomplete** | `P.`, `F(`, `"` без `"` — не публиковать parse-error; debounce 300ms + эвристика «неполная последняя строка». |
| P4-21d | **Dummy для остальных incomplete** | `F(`, `Выбор` без веток, `"` без `"` — по жалобам. |
| P4-21a | **Tolerant AstBuilder при `Success=false`** | Hover/folding на `P.` без dummy. |
| P4-13 | **Дедупликация диагностик** | `SemanticAnalyzer` может выдавать одинаковые `(Span, Message)` дважды. Фильтровать в `Analyze` по `(Span, Message)` или на уровне коллектора. |
| P4-15 | **`ControlCommentApplyPass` в `ProjectPipeline.ProcessModule`** | Control comments (`//@…`) не применяются в multi-module. Проверить намеренность; синхронизировать списки (см. P4-16). |
| P4-4 | **Добить диагностики на русский** | В основном сделано; остались `[internal]`-сообщения на английском (by design) и единичные user-facing. Пройтись финально. |
| P4-1 | **Унификация free-vars** | 4 копии в `Defunctionalizer`, `LambdaMaterializer`, `BslCodeGenerator` → один `FreeVarCollector`. |
| P4-2 | **Унификация `Walk`/`WalkStmt`/`CollectFreeVars`** | ~400 строк в одном файле. |
| P4-5 | **`IntrinsicInlinePositions`** | Синхронизация таблицы в `EscapeAnalysis` + `Defunctionalizer`, рядом с регистрацией в `IntrinsicRegistry`. |
| P4-6 | **`--preserve-parens`** | Сохранять пользовательские скобки. |
| P4-7 | **`CompiledModule` в тестах** | Все `new CompiledModule(…)` с 4 аргументами (после `RelativePath`). |
| P4-8 | **`SemanticRecheck`** | Переосмыслить или удалить. |
| P4-9 | **`Новый Массив` + `Добавить(X)` → `ArrayType(X)`** | Flow analysis (сейчас `NamedType("Массив")`). |
| P4-10 | **Валидация `platform-functions.json` в CI** | Тест на каждое `return`/`params`. |
| P4-11 | **Список зарезервированных слов в README** | `Raise`, `Function`, `If`, … |
| P4-12 | **Multiline-строки в отдельный lexer mode** | Устранит ограничение union-через-перенос. |
| P4-14 | **Линтер-правила** | `Перем X: Неопределено;` и т.п. — вынести в `--lint`. |
| P4-22 | **LSP: API OmniSharp 0.19.x + union-типы** | Чеклист в `docs/lsp-api.md`. |
| P4-23 | **tmLanguage: Unicode word boundaries** | `\b` в Oniguruma — только ASCII. |

## P5 — инструменты и производительность

| # | Пункт | Комментарий |
|---|---|---|
| P5-2 | **Source map** (TBSL ↔ BSL ↔ runtime) | По образцу TS. |
| P5-3 | **DAP** (debug adapter поверх 1С) | VS Code ↔ DAP ↔ 1С. |
| P5-4 | **VS Code extension** | TextMate grammar для `.tbsl` + DAP клиент. |
| P5-5 | **Semantic tokens в playground** | Устраняет неоднозначность `Число` (тип vs функция). |
| P5-6 | **Incremental reparse** | Для 1000+ модулей. |
| P5-7 | **Инкрементальный `ProjectSymbolTable`** | Пересобирать только transitive closure по `#Использовать`. |
| P5-8/P5-18 | **Параллельная диагностика модулей** | `Parallel.ForEach` в `ProjectPipeline`. |
| P5-9 | **Персистентный кэш** | AST/diagnostics с диска при перезапуске LSP. |
| P5-10/P5-19 | **Кэш Scope по позиции** | `Dictionary<SourceSpan, Scope>` в `CheckBlock`/`CheckStmt`. |
| P5-12 | **Type table — завершить покрытие** | `ParamAst.DefaultValue`; `TypeRef` (аннотации) — P5-11. |
| P5-14 | **LSP: incremental ProjectSymbolTable + didChange** | Debounce + version-tracking. |
| P5-15 | **LSP: rich hover + `RecordType.ToString()` → имя** | Сейчас `Name{fields}` — громоздко. |
| P5-16 | **LSP: folding остальных multiline** | Multiline вызовы, `Новый X(…)`, литералы. |
| P5-1 | **Span hygiene** | `BuildSpecialization` → `call.Span`, `__cap_N` → span захвата. |

## P6 — опционально

| # | Пункт | Комментарий |
|---|---|---|
| P6-1 | **Iterable protocol** | `IEnumerable`-подобный для `ТаблицаЗначений`/`РезультатЗапроса`/`Соответствие`. |
| P6-2 | **DCE** | Удаление мёртвых runtime-версий HoF. |
| P6-3 | **Alias-анализ лямбд** | Extension INLINE. |
| P6-4 | **Chain-if → tree в диспетчере** | O(N) → O(log N). |

## Отложено

| # | Пункт | Почему |
|---|---|---|
| P2-9 | `Alias` (structural + functional) | `Record` покрывает; Alias нужен только для `(Структура) => Массив<Строка>`. |
| P3-12 | Alias generic | Только после unions. |
| P2-12 | **Metadata reading** | Пользовательские реквизиты, табличные части, измерения/ресурсы (`Configuration.xml` / `ConfigDumpInfo.xml`). ~2–3 месяца. Только если будет запрос от пользователей (после P2-11). |



