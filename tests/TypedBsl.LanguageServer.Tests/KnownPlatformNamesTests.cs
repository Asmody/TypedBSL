using Xunit;

namespace TypedBsl.LanguageServer.Tests;

public class KnownPlatformNamesTests
{
    [Fact]
    public void GetTypePrefixNames_Maps_Prefix_To_Root()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ls_meta_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "Configuration.xml"), """
            <?xml version="1.0" encoding="UTF-8"?>
            <MetaDataObject xmlns="http://v8.1c.ru/8.3/MDClasses" version="2.18">
              <Configuration uuid="00000000-0000-0000-0000-000000000000">
                <ChildObjects>
                  <Catalog>Номенклатура</Catalog>
                  <Document>Заказ</Document>
                  <ChartOfCalculationTypes>Начисления</ChartOfCalculationTypes>
                  <AccountingRegister>Хозрасчетный</AccountingRegister>
                  <CalculationRegister>РасчетыСотрудников</CalculationRegister>
                </ChildObjects>
              </Configuration>
            </MetaDataObject>
            """);
        try
        {
            var known = new KnownPlatformNames();
            known.EnsureInitialized(dir);

            // Type-префикс → root → имена сущностей.
            Assert.Contains("Номенклатура", known.GetTypePrefixNames("СправочникСсылка")!);
            Assert.Contains("Номенклатура", known.GetTypePrefixNames("СправочникОбъект")!);
            Assert.Contains("Заказ", known.GetTypePrefixNames("ДокументСсылка")!);
            Assert.Contains("Заказ", known.GetTypePrefixNames("ДокументОбъект")!);

            // План видов расчёта — имеет Ссылка/Объект (это «план», как ПланСчетов).
            Assert.Contains("Начисления", known.GetTypePrefixNames("ПланВидовРасчетаСсылка")!);
            Assert.Contains("Начисления", known.GetTypePrefixNames("ПланВидовРасчетаОбъект")!);
            Assert.Contains("Начисления", known.GetTypePrefixNames("ПланВидовРасчетаМенеджер")!);

            // Регистры — Менеджер/НаборЗаписей/КлючЗаписи (Ссылка/Объект нет).
            Assert.Contains("Хозрасчетный", known.GetTypePrefixNames("РегистрБухгалтерииМенеджер")!);
            Assert.Contains("Хозрасчетный", known.GetTypePrefixNames("РегистрБухгалтерииНаборЗаписей")!);
            Assert.Contains("Хозрасчетный", known.GetTypePrefixNames("РегистрБухгалтерииКлючЗаписи")!);
            Assert.Contains("РасчетыСотрудников", known.GetTypePrefixNames("РегистрРасчетаМенеджер")!);
            Assert.Contains("РасчетыСотрудников", known.GetTypePrefixNames("РегистрРасчетаНаборЗаписей")!);
            Assert.Contains("РасчетыСотрудников", known.GetTypePrefixNames("РегистрРасчетаКлючЗаписи")!);

            // У регистров нет Ссылка/Объект → не type-префикс.
            Assert.Null(known.GetTypePrefixNames("РегистрБухгалтерииСсылка"));
            Assert.Null(known.GetTypePrefixNames("РегистрРасчетаОбъект"));

            // Не type-префикс → null.
            Assert.Null(known.GetTypePrefixNames("Массив"));
            Assert.Null(known.GetTypePrefixNames("Строка"));

            // Root — не type-префикс (IsTypePrefix false).
            Assert.True(known.IsTypePrefix("СправочникСсылка"));
            Assert.True(known.IsTypePrefix("РегистрБухгалтерииНаборЗаписей"));
            Assert.False(known.IsTypePrefix("Справочники"));
            Assert.False(known.IsTypePrefix("РегистрыРасчета"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ScanMode_Collects_TypePrefix_Usages()
    {
        // Fallback (без Configuration.xml): сканируем .tbsl на type-префиксы.
        var dir = Path.Combine(Path.GetTempPath(), "ls_scan_" + Guid.NewGuid().ToString("N"));
        var src = Path.Combine(dir, "src");
        Directory.CreateDirectory(src);
        File.WriteAllText(Path.Combine(src, "m.tbsl"), """
            Функция F(Б: СправочникСсылка.Номенклатура)
                Б2: ДокументОбъект.Заказ;
                Возврат Б;
            КонецФункции
            """);
        try
        {
            var known = new KnownPlatformNames();
            known.EnsureInitialized(dir);

            Assert.Contains("Номенклатура", known.GetTypePrefixNames("СправочникСсылка")!);
            Assert.Contains("Заказ", known.GetTypePrefixNames("ДокументОбъект")!);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
