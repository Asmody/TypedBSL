namespace TypedBsl.Compiler.Semantics;

/// <summary>
/// Унификация generic-типа (pattern с <see cref="TypeVarType"/>) против
/// конкретного типа (actual). Работает в рамках одного вызова функции:
/// substitution никогда не сохраняется в scope, каждый вызов — чистый.
/// </summary>
public static class TypeUnifier
{
    /// <summary>
    /// Дописать в <paramref name="subst"/> биндинги, необходимые для унификации.
    /// Возвращает <c>false</c> при конфликте (например, <c>T</c> уже связан с
    /// <c>Число</c>, а actual — <c>Строка</c>).
    /// </summary>
    public static bool TryUnifyInto(
        Dictionary<string, Type> subst, Type pattern, Type actual)
    {
        switch (pattern)
        {
            case TypeVarType tv:
                if (subst.TryGetValue(tv.Name, out var existing))
                    return TryUnifyInto(subst, existing, actual);
                subst[tv.Name] = actual;
                return true;

            case UnknownType:
                return true;

            case ArrayType ap when actual is ArrayType aa:
                return TryUnifyInto(subst, ap.Element, aa.Element);

            case FunctionType fp when actual is FunctionType fa:
                if (fp.Parameters.Count != fa.Parameters.Count) return false;
                for (int i = 0; i < fp.Parameters.Count; i++)
                    if (!TryUnifyInto(subst, fp.Parameters[i], fa.Parameters[i]))
                        return false;
                return TryUnifyInto(subst, fp.Return, fa.Return);

            case StructType sp when actual is StructType sa:
                foreach (var (k, pt) in sp.Fields)
                {
                    if (!sa.Fields.TryGetValue(k, out var at)) return false;
                    if (!TryUnifyInto(subst, pt, at)) return false;
                }
                return true;

            default:
                return TypeCompat.IsCompatible(pattern, actual);
        }
    }

    /// <summary>Подстановка известных TypeVar'ов в тип.</summary>
    public static Type Substitute(Type t, IReadOnlyDictionary<string, Type> subst)
        => t switch
        {
            TypeVarType tv when subst.TryGetValue(tv.Name, out var r) => r,
            ArrayType at => new ArrayType(Substitute(at.Element, subst)),
            FunctionType ft => new FunctionType(
                ft.Parameters.Select(p => Substitute(p, subst)).ToArray(),
                Substitute(ft.Return, subst)),
            StructType st => new StructType(
                st.Fields.ToDictionary(
                    kv => kv.Key,
                    kv => Substitute(kv.Value, subst),
                    StringComparer.Ordinal),
                st.HasUnknownFields),
            _ => t,
        };

    /// <summary>Есть ли хоть один <see cref="TypeVarType"/> внутри типа.</summary>
    public static bool HasTypeVars(Type t) => t switch
    {
        TypeVarType => true,
        ArrayType at => HasTypeVars(at.Element),
        FunctionType ft => ft.Parameters.Any(HasTypeVars) || HasTypeVars(ft.Return),
        StructType st => st.Fields.Values.Any(HasTypeVars),
        _ => false,
    };
}