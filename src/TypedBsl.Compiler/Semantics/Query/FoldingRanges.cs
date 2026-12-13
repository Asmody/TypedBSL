using TypedBsl.Compiler.Semantics.Analysis;
namespace TypedBsl.Compiler.Semantics.Query;

/// <summary>Вид foldable-блока. Совпадает с LSP FoldingRangeKind по смыслу.</summary>
public enum FoldKind { Region, Comment, Imports }

/// <summary>Пара строк для folding. Координаты 1-based (как SourceSpan) —
/// конвертация в 0-based LSP — в handler'е.</summary>
public sealed record FoldRange(int StartLine, int EndLine, FoldKind? Kind);

/// <summary>
/// Folding ranges из AST. Сейчас — только <c>#Область</c> / <c>#КонецОбласти</c>.
/// Функции/Record/If/While/For сворачиваются VS Code через indent-based
/// heuristic — не дублируем. Если indent-based не устроит — расширить здесь
/// и в backlog (P5-16).
///
/// Обход — DFS в порядке исходника. Пара областей — через стек: каждая
/// <see cref="RegionStmtAst"/> push, каждый <see cref="EndRegionStmtAst"/> pop.
/// Непарные (#КонецОбласти без #Область) — пропускаем.
/// </summary>
public static class FoldingRanges
{
    public static IReadOnlyList<FoldRange> Compute(Ast.ModuleAst module)
    {
        var result = new List<FoldRange>();
        var stack = new Stack<int>();
        Walk(module, stack, result);
        return result;
    }

    private static void Walk(Ast.AstNode node, Stack<int> stack, List<FoldRange> result)
    {
        switch (node)
        {
            case Ast.RegionStmtAst r:
                stack.Push(r.Span.Line);
                return;
            case Ast.EndRegionStmtAst e:
                if (stack.Count > 0)
                {
                    var start = stack.Pop();
                    var end = e.Span.Line;
                    if (end > start)
                        result.Add(new FoldRange(start, end, FoldKind.Region));
                }
                return;

            // VS Code при наличии LSP-folding отключает indent-based
            // heuristic. Значит, все foldable-блоки должны быть здесь.
            // Kind = null — обычный fold (без спец-иконки region).
            case Ast.FuncDeclAst f:
                AddBlock(result, f.Span);
                break;  // walk внутрь — для вложенных #Область
            case Ast.RecordDeclAst rd:
                AddBlock(result, rd.Span);
                break;
            case Ast.IfStmtAst i:
                AddBlock(result, i.Span);
                break;
            case Ast.WhileStmtAst w:
                AddBlock(result, w.Span);
                break;
            case Ast.ForStmtAst fo:
                AddBlock(result, fo.Span);
                break;
            case Ast.ForEachStmtAst fe:
                AddBlock(result, fe.Span);
                break;
            case Ast.TryStmtAst t:
                AddBlock(result, t.Span);
                break;
            case Ast.CaseExprAst c:
                AddBlock(result, c.Span);
                break;
            case Ast.LambdaExprAst lam:
                // Block-form (`x => { ... }`) — fold. Expression-form
                // (`x => x * 2`) — AddBlock фильтрует по EndLine > Line.
                AddBlock(result, lam.Span);
                break;
        }

        foreach (var child in AstQuery.ChildrenOf(node))
            Walk(child, stack, result);
    }

    private static void AddBlock(List<FoldRange> result, Ast.SourceSpan span)
    {
        if (span.EndLine > span.Line)
            result.Add(new FoldRange(span.Line, span.EndLine, Kind: null));
    }
}
