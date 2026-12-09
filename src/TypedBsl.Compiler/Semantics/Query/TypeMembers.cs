namespace TypedBsl.Compiler.Semantics.Query;

public enum MemberKind { Field, Property, Method }

/// <summary>Член типа для completion: имя, тип (для Method — <see cref="FunctionType"/>), вид.</summary>
public sealed record MemberInfo(string Name, Type Type, MemberKind Kind);

/// <summary>
/// Члены типа для completion после <c>.</c>.
/// Records → поля + методы; Struct → поля; Array/Map/Named → платформенные методы;
/// TypeVar с bound → члены bound.
///
/// <see cref="UnionType"/> → пусто (by design): пользователь должен сначала
/// сузить тип (narrowing через <c>ЭтоТипЗнч</c> / <c>Выбор</c>). Показывать
/// пересечение членов опасно — пользователь может вызвать метод, отсутствующий
/// у одной из альтернатив.
///
/// <see cref="PrimitiveType"/> → пусто: методы примитивов (Строка.Длина, Дата.Год)
/// в реестре не описаны. Отдельная задача.
/// </summary>
public static class TypeMembers
{
    public static IEnumerable<MemberInfo> MembersOf(Type type) => type switch
    {
        RecordType rt => RecordMembers(rt),
        StructType st => st.Fields.Select(kv =>
            new MemberInfo(kv.Key, kv.Value, MemberKind.Field)),
        ArrayType => PlatformMembersOf("Массив"),
        MapType => PlatformMembersOf("Соответствие"),
        NamedType nt => PlatformMembersOf(nt.QualifiedName),
        TypeVarType tv when tv.Bound is not null => MembersOf(tv.Bound),
        _ => Enumerable.Empty<MemberInfo>(),
    };

    private static IEnumerable<MemberInfo> RecordMembers(RecordType rt)
    {
        foreach (var f in rt.Fields)
            yield return new MemberInfo(f.Name, f.Type, MemberKind.Field);
        if (rt.Methods is not null)
            foreach (var (name, type) in rt.Methods)
                yield return new MemberInfo(name, type, MemberKind.Method);
    }

    private static IEnumerable<MemberInfo> PlatformMembersOf(string typeName)
    {
        if (!PlatformTypeRegistry.TryGet(typeName, out var pt)) yield break;
        foreach (var (name, type) in pt.Methods)
            yield return new MemberInfo(name, type, MemberKind.Method);
    }
}