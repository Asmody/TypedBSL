using TypedBsl.Compiler.Ast;

namespace TypedBsl.Compiler.Compilation;

/// <summary>
/// Тип модуля, влияющий на контекст по умолчанию, эмит директив и правила
/// валидации контекстов.
///
/// <see cref="Server"/> и <see cref="Client"/> — legacy-режимы с эмитом директив,
/// сохраняют обратную совместимость (существующие тесты и пользовательские
/// сборки не заметят нового поведения).
///
/// <see cref="ServerCommon"/> и <see cref="ClientCommon"/> — реальные общие
/// модули: директивы не эмитятся (платформа их не принимает), валидируется
/// единственный разрешённый контекст.
/// </summary>
public enum ModuleKind
{
    /// <summary>Модуль формы (или серверный с эмитом директив — legacy). Все контексты разрешены.</summary>
    Server,

    /// <summary>Клиентский модуль с эмитом директив (legacy). Все контексты разрешены.</summary>
    Client,

    /// <summary>Серверный общий модуль. Директивы не эмитятся, разрешён только Server.</summary>
    ServerCommon,

    /// <summary>Клиентский общий модуль. Директивы не эмитятся, разрешён только Client.</summary>
    ClientCommon,
}

public static class ModuleKindExtensions
{
    public static MethodContext DefaultContext(this ModuleKind kind) => kind switch
    {
        ModuleKind.Client or ModuleKind.ClientCommon => MethodContext.Client,
        _ => MethodContext.Server,
    };

    /// <summary>Эмитить ли директивы (&amp;НаСервере/&amp;НаКлиенте).</summary>
    public static bool EmitsDirectives(this ModuleKind kind) => kind switch
    {
        ModuleKind.ServerCommon or ModuleKind.ClientCommon => false,
        _ => true,
    };

    /// <summary>
    /// Проверка, разрешён ли контекст в этом типе модуля. Server/Client (legacy) —
    /// все разрешены. Общие модули — только свой единственный.
    /// </summary>
    public static bool IsContextAllowed(this ModuleKind kind, MethodContext ctx) => kind switch
    {
        ModuleKind.ServerCommon => ctx == MethodContext.Server,
        ModuleKind.ClientCommon => ctx == MethodContext.Client,
        _ => true,
    };
}