# TypedBSL for VS Code

Language support для `.tbsl` файлов: hover, completion, diagnostics.

## Требования

- .NET 8 Runtime (для Language Server)
- Компилятор в `bin/`: `dotnet publish ../src/TypedBsl.LanguageServer -c Release -o bin`

## Возможности

- Hover: тип выражения под cursor
- Completion: после `.` — члены типа; в expression — locals/params/functions
- Diagnostics: ошибки компиляции (type mismatch, exhaustive, etc.)