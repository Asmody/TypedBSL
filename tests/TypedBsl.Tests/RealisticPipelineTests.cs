using TypedBsl.Compiler;
using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Compilation;
using TypedBsl.Compiler.Semantics;
using Xunit;
using TypedBsl.Compiler.Semantics.Types;
using TypedBsl.Compiler.Semantics.Analysis;

public class RealisticPipelineTests
{
    private static IReadOnlyList<Diagnostic> Analyze(string source, bool strict = true)
    {
        var parse = new BslParserService().Parse(source);
        Assert.True(parse.Success, string.Join("; ", parse.Errors));
        var module = new AstBuilder().Build(parse.Tree);
        return CompilationPipeline.CreateDefault()
            .Run(module, isStrict: strict).Diagnostics;
    }

    [Fact]
    public void Playground_Example_Compiles()
    {
        var diags = Analyze("""
        Record Sale(Product: Строка, Quantity: Число, Price: Число) Экспорт
            Функция Total(): Число
                Возврат this.Quantity * this.Price;
            КонецФункции

            Функция IsExpensive(): Булево
                Возврат this.Price > 1000;
            КонецФункции
        КонецРекорда

        Функция ЗагрузитьПродажи(): Массив<Sale>
            Запрос = Новый Запрос(
                "ВЫБРАТЬ Продукт, Количество, Цена ИЗ РегистрНакопления.Продажи");
            Результат = Запрос.Выполнить();

            Если Результат.Пустой Тогда
                Возврат [];
            КонецЕсли;

            Выборка = Результат.Выбрать();
            Продажи = Новый Массив;
            Пока Выборка.Следующий() Цикл
                Продажи.Добавить(Новый Sale(
                    Выборка.Продукт,
                    Выборка.Количество,
                    Выборка.Цена));
            КонецЦикла;

            Возврат Продажи;
        КонецФункции

        Функция ОбщаяСумма(Продажи: Массив<Sale>): Число
            Возврат Продажи.Свернуть((Acc, S) => Acc + S.Total(), 0);
        КонецФункции

        Функция ДорогиеТовары(Продажи: Массив<Sale>): Массив<Строка>
            Возврат Продажи
                .Фильтр(s => s.IsExpensive())
                .Преобразовать(s => s.Product);
        КонецФункции

        Функция Отчёт(): Структура
            Продажи = ЗагрузитьПродажи();
            Возврат {
                Количество: Продажи.Количество(),
                Сумма: ОбщаяСумма(Продажи),
                Дорогие: ДорогиеТовары(Продажи)
            };
        КонецФункции
        """);
        Assert.Empty(diags);
    }

    // ───────────── Точечно: каждый слой отдельно ─────────────

    [Fact]
    public void Record_With_Methods_This_Works()
    {
        var diags = Analyze("""
        Record Sale(Quantity: Число, Price: Число) Экспорт
            Функция Total(): Число
                Возврат this.Quantity * this.Price;
            КонецФункции
        КонецРекорда
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Ufcs_Chain_Filter_Then_Map()
    {
        var diags = Analyze("""
        Record Sale(Product: Строка, Price: Число) Экспорт
            Функция IsExpensive(): Булево
                Возврат this.Price > 1000;
            КонецФункции
        КонецРекорда

        Функция Дорогие(Продажи: Массив<Sale>): Массив<Строка>
            Возврат Продажи
                .Фильтр(s => s.IsExpensive())
                .Преобразовать(s => s.Product);
        КонецФункции
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Ufcs_Reduce_With_Method_Call()
    {
        var diags = Analyze("""
        Record Sale(Quantity: Число, Price: Число) Экспорт
            Функция Total(): Число
                Возврат this.Quantity * this.Price;
            КонецФункции
        КонецРекорда

        Функция Общая(Продажи: Массив<Sale>): Число
            Возврат Продажи.Свернуть((Acc, S) => Acc + S.Total(), 0);
        КонецФункции
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Empty_Array_Return_As_Array_Type()
    {
        // Возврат [] в функции с сигнатурой Массив<Sale>
        // IsCompatible(ArrayType(Sale), ArrayType(Unknown)) → true
        var diags = Analyze("""
        Record Sale(Product: Строка) Экспорт

        Функция F(): Массив<Sale>
            Возврат [];
        КонецФункции
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void New_Massive_Without_Generic_Returns_NamedType()
    {
        // Продажи = Новый Массив → NamedType("Массив"),
        // Возврат Продажи где return type ArrayType(Sale) — совместимо
        // (правило target=ArrayType, value=NamedType("Массив") → true)
        var diags = Analyze("""
        Record Sale(Product: Строка) Экспорт

        Функция F(): Массив<Sale>
            Продажи = Новый Массив;
            Продажи.Добавить(Новый Sale("x"));
            Возврат Продажи;
        КонецФункции
        """);
        Assert.Empty(diags);
    }

    [Fact]
    public void Struct_Literal_To_Struct_Return()
    {
        var diags = Analyze("""
        Функция Отчёт(): Структура
            Возврат {
                Количество: 5,
                Сумма: 100
            };
        КонецФункции
        """);
        Assert.Empty(diags);
    }
}
