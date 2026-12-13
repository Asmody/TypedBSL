using System.Text;
using TypedBsl.Compiler.Ast;

namespace TypedBsl.Compiler.Extern;

/// <summary>
/// Генератор <c>.d.tbsl</c> из BSL-модуля: берёт <c>Экспорт</c>-функции/процедуры,
/// сигнатуры — из их bsldoc-комментариев (std453). Тела не переносятся.
/// </summary>
public sealed class ExternDeclarationGenerator
{
    public sealed record Result(string Declaration, IReadOnlyList<string> UnknownTypes);

    public Result Generate(string bslSource, string moduleName)
    {
        var parse = new BslParserService().Parse(bslSource);
        if (!parse.Success)
            throw new InvalidOperationException(
                "BSL parse failed: " + string.Join("; ", parse.Errors));

        var module = new AstBuilder().Build(parse.Tree);
        var sourceLines = bslSource.Replace("\r\n", "\n").Split('\n');
        var unknownTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sb = new StringBuilder();

        sb.AppendLine($"// Внешняя декларация общего модуля {moduleName}.");

        foreach (var f in module.Declarations)
        {
            if (!f.IsExport) continue;
            sb.AppendLine();
            EmitDeclaration(sb, f, sourceLines, unknownTypes);
        }

        return new Result(sb.ToString(), unknownTypes.ToList());
    }

    private static void EmitDeclaration(
        StringBuilder sb, FuncDeclAst f, string[] sourceLines, HashSet<string> unknownTypes)
    {
        var bsldoc = BslDocParser.Extract(sourceLines, f.Span.Line);

        if (bsldoc.Description is not null)
            sb.AppendLine($"// {bsldoc.Description}");

        var keyword = f.IsFunction ? "Функция" : "Процедура";
        var endKeyword = f.IsFunction ? "КонецФункции" : "КонецПроцедуры";
        var paramsStr = string.Join(", ", f.Params.Select(p => FormatParam(p, bsldoc, unknownTypes)));

        string returnStr = "";
        if (f.IsFunction && bsldoc.ReturnType is not null)
        {
            var mapped = MapType(bsldoc.ReturnType, unknownTypes);
            if (mapped is not null) returnStr = ": " + mapped;
        }

        sb.AppendLine($"{keyword} {f.Name}({paramsStr}){returnStr} Экспорт");
        sb.AppendLine(endKeyword);
    }

    private static string FormatParam(
        ParamAst p, BslDocParser.BslDoc bsldoc, HashSet<string> unknownTypes)
    {
        var sb = new StringBuilder();
        if (p.ByVal) sb.Append("Знач ");
        sb.Append(p.Name);

        if (bsldoc.ParamTypes.TryGetValue(p.Name, out var typeName))
        {
            var mapped = MapType(typeName, unknownTypes);
            if (mapped is not null) sb.Append(": ").Append(mapped);
        }

        if (p.DefaultValue is not null)
            sb.Append(" = ").Append(FormatDefault(p.DefaultValue));
        return sb.ToString();
    }

    private static string? MapType(string typeName, HashSet<string> unknownTypes)
    {
        var mapped = BslDocTypeMapper.Map(typeName, out var unknown);
        if (unknown) unknownTypes.Add(typeName);
        return mapped;
    }

    private static string FormatDefault(ExprAst expr) => expr switch
    {
        LiteralExprAst { Kind: LiteralKind.Boolean, Value: true } => "Истина",
        LiteralExprAst { Kind: LiteralKind.Boolean, Value: false } => "Ложь",
        LiteralExprAst { Kind: LiteralKind.Undefined } => "Неопределено",
        LiteralExprAst { Kind: LiteralKind.Null } => "Null",
        LiteralExprAst lit => lit.Value?.ToString() ?? "Неопределено",
        _ => "Неопределено",
    };
}
