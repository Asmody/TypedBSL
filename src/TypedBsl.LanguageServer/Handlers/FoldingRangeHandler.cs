using OmniSharp.Extensions.LanguageServer.Protocol.Client.Capabilities;
using OmniSharp.Extensions.LanguageServer.Protocol.Document;
using OmniSharp.Extensions.LanguageServer.Protocol.Models;
using TypedBsl.Compiler.Semantics.Query;
using LspFoldingRange = OmniSharp.Extensions.LanguageServer.Protocol.Models.FoldingRange;
using LspFoldingRangeKind = OmniSharp.Extensions.LanguageServer.Protocol.Models.FoldingRangeKind;
using TypedBsl.Compiler.Semantics.Types;
using TypedBsl.Compiler.Semantics.Analysis;

namespace TypedBsl.LanguageServer;

/// <summary>
/// Folding: <c>#Область</c> / <c>#КонецОбласти</c>. Функции/Record/If/While/For
/// сворачиваются VS Code через indent-based — не дублируем (иначе двойные
/// шевроны). Логика — в <see cref="FoldingRanges.Compute"/>, здесь только
/// конвертация 1-based → 0-based и FoldKind → LSP FoldingRangeKind.
/// </summary>
public sealed class FoldingRangeHandler : FoldingRangeHandlerBase
{
    private readonly DocumentStore _store;

    private static readonly TextDocumentSelector TbslSelector =
        TextDocumentSelector.ForPattern("**/*.tbsl");

    public FoldingRangeHandler(DocumentStore store)
    {
        _store = store;
    }

    public override Task<Container<LspFoldingRange>?> Handle(
        FoldingRangeRequestParam request, CancellationToken token)
    {
        var uri = request.TextDocument.Uri.ToUri();
        var doc = _store.Get(uri);
        if (doc?.Ast is null)
            return Task.FromResult<Container<LspFoldingRange>?>(null);

        var folds = FoldingRanges.Compute(doc.Ast);
        var result = folds
            .Select(f => new LspFoldingRange
            {
                StartLine = f.StartLine - 1,  // 1-based → 0-based
                EndLine = f.EndLine - 1,
                Kind = f.Kind switch
                {
                    FoldKind.Region => LspFoldingRangeKind.Region,
                    FoldKind.Comment => LspFoldingRangeKind.Comment,
                    FoldKind.Imports => LspFoldingRangeKind.Imports,
                    // null — generic block (функция, Record, If, While, ...).
                    // VS Code не различает иконки, ставим Region как default.
                    _ => LspFoldingRangeKind.Region,
                },
            })
            .ToList();

        return Task.FromResult<Container<LspFoldingRange>?>(
            new Container<LspFoldingRange>(result));
    }

    protected override FoldingRangeRegistrationOptions CreateRegistrationOptions(
        FoldingRangeCapability capability, ClientCapabilities clientCapabilities)
        => new() { DocumentSelector = TbslSelector };
}
