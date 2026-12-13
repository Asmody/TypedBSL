// Глобальные импорты компилятора.
//
// Семантический тип `Type` (TypedBsl.Compiler.Semantics.Types.Type) конфликтует
// с `System.Type` из неявного `using System;`. Алиас закрепляет простое имя
// `Type` за семантическим типом; `System.Type` по-прежнему доступен по полному
// имени (например, в PassContext для ключей-типов).
global using TypedBsl.Compiler.Semantics.Types;
global using Type = TypedBsl.Compiler.Semantics.Types.Type;
