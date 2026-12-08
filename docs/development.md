# Правила разработки

Внутренний документ для code review. Автоматизированные правила — в
Roslyn analyzers и тестах; здесь только то, что требует внимания человека.

## Полная замена метода

Если метод > 30 строк — не заменять целиком. Сначала перечислить все
`if`-guard'ы с семантикой, потом код. `git diff` после — визуальная сверка.

**За сессию 2024-12 — 9 регрессий.** Причины в `git log --grep="fix regression"`.

## Дублирование логики

`TypeRef` → `Type` маппинг живёт в **4** местах:

| Место | Стратегия |
|-------|-----------|
| `SemanticAnalyzer.ResolveTypeRef` | scope + records через `ProjectContext` |
| `SemanticAnalyzer.ResolveTypeRefWithRecords` | records из локального `recordMap` |
| `ProjectSymbolTable.Build.Resolve` | cross-module records через `recordsByQualified` |
| `TypeConversion.FromRef` / `FromRefWithTypeVars` | fallback без scope (только примитивы и `ArrayType`) |

При правке одной — grep остальные четыре. Каждый `TypeRef`-подтип (`NamedTypeRef`,
`FunctionTypeRef`, `StructTypeRef`, `UnionTypeRef`) должен обрабатываться во всех
четырёх. Пропуск в одной копии даёт тихую потерю типа (например, `UnionTypeRef`
без union-case в `FromRef` вернул бы `Unknown`).

P4: унифицировать в единый `TypeResolver` с конфигурируемой стратегией
(scope / records-map / project-context).

## Порядок ветвей в `TypeOfCall`

Порядок: интринсики → Record-call guard → TypeVar-expand → **union-guard** →
Record → платформа → StructType. Новая ветка вставляется, не ломая порядок.
Покрыто `TypeOfCallTests.Branch_Order` (TODO: написать).

**Union-guard** (диагностика на union-target) стоит **после** TypeVar-expand
(чтобы `T: A | B` развернулся в union) и **до** Record/платформа (чтобы union
не ушёл в fall-through). Симметричное правило — в `TypeOfMemberAccess` и
`TypeOfIndex`.

## Flow-analysis (narrowing)

Narrowing реализован через **shadowing в дочернем scope**, а не через
передачу `narrowing`-словаря через сигнатуры методов. Это ключевое решение:

- `NarrowScope : Scope` — дочерний scope, где `TryDeclare` идёт в parent
  (сохраняет function-scoped семантику 1С).
- `Shadow(name, type, kind)` — перезаписывает символ в **своём** словаре
  (в отличие от `TryDeclare`, который не перезаписывает).
- `Lookup` идёт по цепочке: сначала shadow'енный тип, потом parent.

Расширение на другие guard'ы (`X <> Неопределено`, `ТипЗнч`) — **не через
новые поля в `CheckStmt`**, а через:
1. Новый матчер (`MatchXxxGuard`) — возвращает `(VarName, Type, Negated)`.
2. Переиспользование `ApplyGuard`/`AccumulateNegative` — они не зависят от
   конкретного вида guard'а.

**Не передавать `narrowing` через сигнатуры `TypeOf*`/`CheckStmt*`.** Это
потребует правки ~18 методов, и один пропущенный вызов тихо потеряет
narrowing в лямбде/аргументе. Shadowing через `NarrowScope` работает
автоматически для всех вложенных выражений.

## Не удалять тесты

Если тест «стал неправильным» после смены политики — переписать с комментарием,
почему. Удалённый тест — потерянная память о том, что было сломано.

## Не оставлять `// TODO: fix later`

Или issue, или пункт в `docs/backlog.md` с оценкой.

## Десугар `CaseExprAst`

`MatchDesugarPass` — единственный десугар expression → statement в pipeline.
Ключевые решения:

- **Позиция pass'а** — после `SemanticAnalyzePass`, до `RecordResolvePass`.
  Это позволяет новым `ЭтоТипЗнч(X, Ok)` попасть в `RecordResolvePass` (cross-module).
- **Temp-переменные** — `__match_N`, `__sel_N`. Nested cases нумеруются глобально.
- **Без `Перем` и без `init = Неопределено`.** Exhaustive check — `Error`, не
  `Warning`, поэтому не-exhaustive код до codegen'а не доходит. В 1С `__match_0 = ...`
  внутри функции auto-создаёт local — как и в других helpers (`__res`, `__acc`,
  `__cap_N`). Защитный init был бы мёртвым кодом и шумом в output'е.
- **`LocalVars` функции не расширяются** для temp'ов. Если когда-нибудь
  понадобится `Перем` (например, для shadow module var в редком коллизионном
  случае), это будет **осознанным** решением с диагностикой потенциальной коллизии.
- **Только в `X = Case` и `Возврат Case`** — другие позиции дают Error. Это осознанно:
  If-цепочка в expression-позицию не вставить без CPS-трансформации.
- **`ResolveRecordArg`** — для local Record → identifier (codegen развернёт в строку);
  для cross-module → литерал `"A.Ok"` (identifier уже не пройдёт `RecordResolvePass`,
  т.к. он создан после).

**При добавлении нового pass'а, изменяющего AST-узлы (`InlineArray`, `InlineStruct`)**
— проверить, что `MatchDesugarPass` не конфликтует. Порядок:
`Case → If-цепочка → InlineArray/InlineStruct → Defunctionalize → Codegen`.
Если Case body содержит array/struct-литерал, десугар идёт первым — артефакты
остаются в телах веток и обрабатываются обычным путём.

**При расширении паттернов (guards, or, bind)** — не менять `DesugarCaseCore`,
а расширять `BuildCondition` (guards → `И condition`, or → `ИЛИ условий`,
bind → дополнительный `V = R` в body). Temp-переменные и If-структура общие.

## Pass'ы после SemanticAnalyzePass и cross-module Records

`RecordResolvePass` разворачивает `ЭтоТипЗнч(X, Ok)` в `ЭтоТипЗнч(X, "A.Ok")`
только для identifier'ов, чьи spans записаны в
`_crossModuleRecords.EtoTipZnchIdentifiers` (заполняется `SemanticAnalyzePass`).

Если pass **после** `SemanticAnalyzePass` создаёт новые `IdentifierExprAst`
для cross-module Records (например, `MatchDesugarPass` создаёт `Ok` из pattern'а)
— `RecordResolvePass` их **не увидит**. Pass обязан резолвить qualified name
сам, через `ProjectContext.Symbols.ResolveUnqualified(...)` + `.Name`
(без `ToString()`, который включает `{fields}`).

## Порядок правил в `TypeCompat.IsCompatible`

Порядок важен и неочевиден:

1. `Unknown` — шорткат `true` (в любой позиции)
2. `target == value` — record equality
3. **`TypeVar` unwrap** — если `value` имеет bound, `IsCompatible(target, bound)`
4. **Union-правила** — value-strict (`All`), target-permissive (`Any`)
5. **`TypeVar` guard** — `target is TypeVarType || value is TypeVarType → false`
6. Function / Array / Map / Record / Struct

**Почему union до TypeVar-guard:** `IsCompatible(T | Undefined, T)` — это
`Возврат X` из `F<T>(): T | Undefined`, где `X: T`. TypeVar-guard до union
вернул бы `false` (TypeVar в value), но `T` покрыт альтернативой `T`. Правильный
ответ — `true`. TypeVar-guard остаётся после union, чтобы ловить `IsCompatible(T, X)`
(target TypeVar) — там union-правила не срабатывают (не union), и guard нужен.

**Не сдвигать union-правила выше TypeVar-unwrap** — сломается `IsCompatible(A, T: A)`.
**Не сдвигать ниже TypeVar-guard** — сломается `F<T>(): T | U`.