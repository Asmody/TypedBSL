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