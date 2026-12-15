using TypedBsl.Compiler;
using TypedBsl.Compiler.Ast;
using Xunit;
using TypedBsl.Compiler.Semantics.Types;
using TypedBsl.Compiler.Semantics.Analysis;

public class AstBuilderTests
{
    private static ModuleAst Build(string source)
    {
        var parseResult = new BslParserService().Parse(source);
        Assert.True(parseResult.Success, string.Join("; ", parseResult.Errors));
        return new AstBuilder().Build(parseResult.Tree);
    }

    [Fact]
    public void Builds_Module_With_Var_And_Type()
    {
        var ast = Build("Перем X: Число;");
        var decl = Assert.Single(ast.Variables);
        Assert.Equal("X", decl.Name);
        Assert.IsType<NamedTypeRef>(decl.Type);
        Assert.Equal("Число", ((NamedTypeRef)decl.Type!).Name.ToString());
    }

    [Fact]
    public void Builds_Function_With_Params_And_Return_Type()
    {
        var ast = Build("Функция F(A: Число, B: Строка): Булево Возврат Истина; КонецФункции");
        var f = Assert.Single(ast.Declarations);
        Assert.Equal("F", f.Name);
        Assert.Equal(2, f.Params.Count);
        Assert.Equal("A", f.Params[0].Name);
        Assert.NotNull(f.ReturnType);
        Assert.True(f.IsFunction);
    }

    [Fact]
    public void Builds_Lambda_As_Expr()
    {
        var ast = Build("Ф = (x: Число, y: Число) => x + y;");
        var stmt = Assert.IsType<AssignmentStmtAst>(Assert.Single(ast.TopLevelStatements.Statements));
        var lam = Assert.IsType<LambdaExprAst>(stmt.Value);
        Assert.Equal(2, lam.Params.Count);
        Assert.Equal("x", lam.Params[0].Name);
        Assert.IsType<NamedTypeRef>(lam.Params[0].Type);
    }

    [Fact]
    public void Builds_Binary_Expression_Left_Associative()
    {
        var ast = Build("Ф = 1 + 2 + 3;");
        var assign = Assert.IsType<AssignmentStmtAst>(Assert.Single(ast.TopLevelStatements.Statements));
        var outer = Assert.IsType<BinaryExprAst>(assign.Value);
        Assert.Equal(BinaryOp.Add, outer.Op);
        Assert.IsType<BinaryExprAst>(outer.Left);
        Assert.IsType<LiteralExprAst>(outer.Right);
    }

    [Fact]
    public void Builds_If_With_ElseIf_And_Else()
    {
        var ast = Build("""
            Если A > 1 Тогда
                B = 1;
            ИначеЕсли A > 0 Тогда
                B = 2;
            Иначе
                B = 3;
            КонецЕсли;
            """);
        var ifStmt = Assert.IsType<IfStmtAst>(Assert.Single(ast.TopLevelStatements.Statements));
        Assert.Single(ifStmt.ElseIfs);
        Assert.NotNull(ifStmt.ElseBody);
    }

    [Fact]
    public void Builds_Function_Type_As_Var_Type()
    {
        var ast = Build("Перем F: (Число, Число) => Число;");
        var decl = Assert.Single(ast.Variables);
        var ft = Assert.IsType<FunctionTypeRef>(decl.Type);
        Assert.Equal(2, ft.Parameters.Count);
        Assert.IsType<NamedTypeRef>(ft.Return);
    }

    [Fact]
    public void Lambda_Without_Types_Still_Builds_Ast()
    {
        var ast = Build("Ф = x => x * 2;");
        var assign = Assert.IsType<AssignmentStmtAst>(Assert.Single(ast.TopLevelStatements.Statements));
        var lam = Assert.IsType<LambdaExprAst>(assign.Value);
        Assert.Single(lam.Params);
        Assert.Null(lam.Params[0].Type);  // тип уточняется на этапе анализа
    }

    [Fact]
    public void Builds_Procedure_Without_Params()
    {
        var ast = Build("Процедура Тест() КонецПроцедуры");
        var p = Assert.Single(ast.Declarations);
        Assert.Equal("Тест", p.Name);
        Assert.Empty(p.Params);
        Assert.False(p.IsFunction);
    }

    [Fact]
    public void Builds_Multiline_String_Preserving_Line_Breaks()
    {
        var ast = Build("Ф = \"\n|Первая\n|\tВторая\";");
        var assign = Assert.IsType<AssignmentStmtAst>(Assert.Single(ast.TopLevelStatements.Statements));
        var lit = Assert.IsType<LiteralExprAst>(assign.Value);
        Assert.Equal(LiteralKind.String, lit.Kind);
        Assert.Equal("\"\n|Первая\n|\tВторая\"", lit.Value);
    }
}
