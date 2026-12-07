using TypedBsl.Compiler.Ast;

namespace TypedBsl.Compiler.Semantics;

public abstract record Type
{
    public static readonly PrimitiveType Number = new(PrimitiveKind.Number);
    public static readonly PrimitiveType String = new(PrimitiveKind.String);
    public static readonly PrimitiveType Boolean = new(PrimitiveKind.Boolean);
    public static readonly PrimitiveType Date = new(PrimitiveKind.Date);
    public static readonly PrimitiveType Undefined = new(PrimitiveKind.Undefined);
    public static readonly PrimitiveType Null = new(PrimitiveKind.Null);
    public static readonly UnknownType Unknown = new();
    public static Type Array(Type element) => new ArrayType(element);
}

public enum PrimitiveKind { Number, String, Boolean, Date, Undefined, Null }

public sealed record PrimitiveType(PrimitiveKind Kind) : Type
{
    public override string ToString() => Kind.ToString();
}

public sealed record FunctionType(IReadOnlyList<Type> Parameters, Type Return) : Type
{
    public override string ToString()
        => $"({string.Join(", ", Parameters)}) => {Return}";
}

public sealed record NamedType(string QualifiedName) : Type
{
    public override string ToString() => QualifiedName;
}

public sealed record UnknownType : Type
{
    public override string ToString() => "?";
}

public static class TypeConversion
{
    public static Type FromRef(TypeRef? tref)
        => tref switch
        {
            null => Type.Unknown,
            NamedTypeRef n => MapNamedWithArgs(n),
            FunctionTypeRef f => new FunctionType(
                f.Parameters.Select(FromRef).ToArray(),
                FromRef(f.Return)),
            StructTypeRef s => new StructType(
                s.Fields.ToDictionary(
                    kv => kv.Key,
                    kv => FromRef(kv.Value),
                    StringComparer.Ordinal)),
            _ => Type.Unknown,
        };

    /// <summary>
    /// Как <see cref="FromRef"/>, но с учётом generic-параметров функции:
    /// имя из <paramref name="typeVars"/> трактуется как <see cref="TypeVarType"/>.
    /// Используется в <c>SemanticAnalyzer.CollectModuleDeclarations</c> для
    /// generic-функций и в проверке их тел.
    /// </summary>
    public static Type FromRefWithTypeVars(TypeRef? tref, IReadOnlySet<string> typeVars)
        => tref switch
        {
            null => Type.Unknown,
            NamedTypeRef n => MapNamedWithTypeVars(n, typeVars),
            FunctionTypeRef f => new FunctionType(
                f.Parameters.Select(p => FromRefWithTypeVars(p, typeVars)).ToArray(),
                FromRefWithTypeVars(f.Return, typeVars)),
            StructTypeRef s => new StructType(
                s.Fields.ToDictionary(
                    kv => kv.Key,
                    kv => FromRefWithTypeVars(kv.Value, typeVars),
                    StringComparer.Ordinal)),
            _ => Type.Unknown,
        };

    private static Type MapNamedWithArgs(NamedTypeRef n)
    {
        var name = n.Name.ToString();
        var args = n.TypeArgsOrEmpty;

        // Массив<T> — единственный параметризованный тип в MVP
        if (name == "Массив" && args.Count == 1)
            return new ArrayType(FromRef(args[0]));

        return MapNamed(name);
    }

    private static Type MapNamedWithTypeVars(NamedTypeRef n, IReadOnlySet<string> typeVars)
    {
        var name = n.Name.ToString();
        if (typeVars.Contains(name))
            return new TypeVarType(name);

        var args = n.TypeArgsOrEmpty;
        if (name == "Массив" && args.Count == 1)
            return new ArrayType(FromRefWithTypeVars(args[0], typeVars));

        return MapNamed(name);
    }

    private static Type MapNamed(string name) => name switch
    {
        "Число" or "Number" => Type.Number,
        "Строка" or "String" => Type.String,
        "Булево" or "Boolean" => Type.Boolean,
        "Дата" or "Date" => Type.Date,
        "Неопределено" or "Undefined" => Type.Undefined,
        "Null" => Type.Null,
        _ => new NamedType(name),
    };

    /// <summary>
    /// Парсит имя типа из JSON-таблицы (или любого внешнего источника).
    /// "Любое" / "Any" → <see cref="Type.Unknown"/> (нет проверки).
    /// Остальные имена — как в <see cref="MapNamed"/>.
    /// </summary>
    public static Type FromName(string name)
    {
        if (name == "Любое" || name == "Any")
            return Type.Unknown;
        return MapNamed(name);
    }
}