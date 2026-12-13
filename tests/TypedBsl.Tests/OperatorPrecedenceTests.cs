using TypedBsl.Compiler;
using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Codegen;
using TypedBsl.Compiler.Compilation;
using Xunit;
using TypedBsl.Compiler.Semantics.Types;
using TypedBsl.Compiler.Semantics.Analysis;

public class OperatorPrecedenceTests
{
    private static BinaryExprAst FirstBinary(string expression)
    {
        var parse = new BslParserService().Parse(
            "Функция Т() Возврат " + expression + "; КонецФункции");
        Assert.True(parse.Success, string.Join("; ", parse.Errors));
        var m = new AstBuilder().Build(parse.Tree);
        var f = m.Declarations.Single();
        var ret = (ReturnStmtAst)f.Body.Statements.Single();
        return (BinaryExprAst)ret.Value!;
    }

    private static CodegenResult RunCode(string source, bool strict = true)
    {
        var parse = new BslParserService().Parse(source);
        Assert.True(parse.Success, string.Join("; ", parse.Errors));
        var module = new AstBuilder().Build(parse.Tree);
        var pipeline = CompilationPipeline.CreateDefault().Run(module, isStrict: strict);
        if (pipeline.HasErrors)
            return new CodegenResult("", pipeline.Diagnostics);
        var cg = new BslCodeGenerator().Generate(pipeline.FinalModule);
        return new CodegenResult(cg.Code,
            pipeline.Diagnostics.Concat(cg.Diagnostics).ToList());
    }

    private static string N(string s) => s.Replace("\r\n", "\n");

    // ───────────── AST shape ─────────────

    [Fact]
    public void Mul_Has_Higher_Precedence_Than_Add()
    {
        // 1 + 2 * 3  →  Add(1, Mul(2, 3))
        var tree = FirstBinary("1 + 2 * 3");
        Assert.Equal(BinaryOp.Add, tree.Op);
        Assert.IsType<LiteralExprAst>(tree.Left);
        var right = Assert.IsType<BinaryExprAst>(tree.Right);
        Assert.Equal(BinaryOp.Mul, right.Op);
    }

    [Fact]
    public void Sub_Has_Higher_Precedence_Than_Comparison()
    {
        // A < B - 1  →  Lt(A, Sub(B, 1))
        var tree = FirstBinary("A < B - 1");
        Assert.Equal(BinaryOp.Lt, tree.Op);
        Assert.IsType<IdentifierExprAst>(tree.Left);
        var right = Assert.IsType<BinaryExprAst>(tree.Right);
        Assert.Equal(BinaryOp.Sub, right.Op);
    }

    [Fact]
    public void And_Has_Higher_Precedence_Than_Or()
    {
        // A И B ИЛИ C  →  Or(And(A, B), C)
        var tree = FirstBinary("A И B ИЛИ C");
        Assert.Equal(BinaryOp.Or, tree.Op);
        var left = Assert.IsType<BinaryExprAst>(tree.Left);
        Assert.Equal(BinaryOp.And, left.Op);
    }

    [Fact]
    public void Left_Associativity_For_Sub()
    {
        // 1 - 2 - 3  →  Sub(Sub(1, 2), 3)
        var tree = FirstBinary("1 - 2 - 3");
        Assert.Equal(BinaryOp.Sub, tree.Op);
        var left = Assert.IsType<BinaryExprAst>(tree.Left);
        Assert.Equal(BinaryOp.Sub, left.Op);
        Assert.IsType<LiteralExprAst>(tree.Right);
    }

    [Fact]
    public void Comparison_Higher_Than_And()
    {
        // A < B И C < D  →  And(Lt(A, B), Lt(C, D))
        var tree = FirstBinary("A < B И C < D");
        Assert.Equal(BinaryOp.And, tree.Op);
        var left = Assert.IsType<BinaryExprAst>(tree.Left);
        var right = Assert.IsType<BinaryExprAst>(tree.Right);
        Assert.Equal(BinaryOp.Lt, left.Op);
        Assert.Equal(BinaryOp.Lt, right.Op);
    }

    [Fact]
    public void Mixed_Mul_Add_Sub_Left_Associative()
    {
        // 1 + 2 * 3 - 4  →  Sub(Add(1, Mul(2, 3)), 4)
        var tree = FirstBinary("1 + 2 * 3 - 4");
        Assert.Equal(BinaryOp.Sub, tree.Op);
        var left = Assert.IsType<BinaryExprAst>(tree.Left);
        Assert.Equal(BinaryOp.Add, left.Op);
        var mul = Assert.IsType<BinaryExprAst>(left.Right);
        Assert.Equal(BinaryOp.Mul, mul.Op);
    }

    // ───────────── Codegen: скобки восстанавливают приоритет ─────────────

    [Fact]
    public void Codegen_No_Parens_When_Precedence_Matches()
    {
        var r = RunCode("""
        Функция Т(): Число
            Возврат 1 + 2 * 3;
        КонецФункции
        """);
        Assert.True(r.Success, string.Join("; ", r.Diagnostics));
        Assert.Contains("Возврат 1 + 2 * 3;", N(r.Code));
    }

    [Fact]
    public void Codegen_Adds_Parens_For_Lower_Left()
    {
        // (A + B) * C — левый ребёнок ниже по приоритету — скобки обязательны
        var r = RunCode("""
        Функция Т(A: Число, B: Число, C: Число): Число
            Возврат (A + B) * C;
        КонецФункции
        """);
        Assert.True(r.Success, string.Join("; ", r.Diagnostics));
        Assert.Contains("Возврат (A + B) * C;", N(r.Code));
    }

    [Fact]
    public void Codegen_Adds_Parens_For_Right_Same_Precedence()
    {
        // A - (B - C) — правый ребёнок того же приоритета — скобки
        var r = RunCode("""
        Функция Т(A: Число, B: Число, C: Число): Число
            Возврат A - (B - C);
        КонецФункции
        """);
        Assert.True(r.Success, string.Join("; ", r.Diagnostics));
        Assert.Contains("Возврат A - (B - C);", N(r.Code));
    }

    [Fact]
    public void Codegen_No_Parens_For_Right_Higher_Precedence()
    {
        var r = RunCode("""
        Функция Т(A: Число, B: Число, C: Число): Число
            Возврат A + B * C;
        КонецФункции
        """);
        Assert.True(r.Success, string.Join("; ", r.Diagnostics));
        Assert.Contains("Возврат A + B * C;", N(r.Code));
        Assert.DoesNotContain("(B * C)", N(r.Code));
    }

    [Fact]
    public void Codegen_Parens_Inside_Comparison_When_Needed()
    {
        // (A И B) = C — левый ребёнок ниже по приоритету (И = 2, = 3),
        // скобки обязательны, иначе A И B = C распарсится как A И (B = C).
        var r = RunCode("""
    Функция Т(A: Булево, B: Булево, C: Булево): Булево
        Возврат (A И B) = C;
    КонецФункции
    """);
        Assert.True(r.Success, string.Join("; ", r.Diagnostics));
        Assert.Contains("Возврат (A И B) = C;", N(r.Code));
    }

    [Fact]
    public void Codegen_Drops_Redundant_Parens()
    {
        // (A + B) < C — скобки не нужны: аддитивный приоритет (4)
        // выше сравнения (3), AST Lt(Add(A,B), C) эмитится без скобок,
        // runtime-семантика та же.
        var r = RunCode("""
    Функция Т(A: Число, B: Число, C: Число): Булево
        Возврат (A + B) < C;
    КонецФункции
    """);
        Assert.True(r.Success, string.Join("; ", r.Diagnostics));
        Assert.Contains("Возврат A + B < C;", N(r.Code));
        Assert.DoesNotContain("(A + B)", N(r.Code));
    }

    // ───────────── Regression: не ломаем типизацию ─────────────

    [Fact]
    public void Precedence_Does_Not_Break_Type_Inference()
    {
        var r = RunCode("""
        Функция Т(): Число
            Возврат 1 + 2 * 3;
        КонецФункции
        """);
        Assert.True(r.Success, string.Join("; ", r.Diagnostics));
    }

    [Fact]
    public void Comparison_Plus_Subtract_No_False_Error()
    {
        // То, из-за чего всё началось: I < N - 1
        var parse = new BslParserService().Parse("""
        Процедура Тест(N: Число)
            Перем I: Число;
            I = 0;
            Пока I < N - 1 Цикл
                I = I + 1;
            КонецЦикла;
        КонецПроцедуры
        """);
        Assert.True(parse.Success, string.Join("; ", parse.Errors));
        var module = new AstBuilder().Build(parse.Tree);
        var result = CompilationPipeline.CreateDefault().Run(module, isStrict: true);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void Logical_And_Or_No_False_Error()
    {
        var parse = new BslParserService().Parse("""
        Функция Т(A: Булево, B: Булево, C: Булево): Булево
            Возврат A И B ИЛИ C;
        КонецФункции
        """);
        Assert.True(parse.Success, string.Join("; ", parse.Errors));
        var module = new AstBuilder().Build(parse.Tree);
        var result = CompilationPipeline.CreateDefault().Run(module, isStrict: true);
        Assert.Empty(result.Diagnostics);
    }
}
