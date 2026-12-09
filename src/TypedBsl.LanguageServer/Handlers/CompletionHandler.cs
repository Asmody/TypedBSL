using OmniSharp.Extensions.LanguageServer.Protocol.Client.Capabilities;
using OmniSharp.Extensions.LanguageServer.Protocol.Document;
using OmniSharp.Extensions.LanguageServer.Protocol.Models;
using TypedBsl.Compiler.Semantics;
using TypedBsl.Compiler.Semantics.Query;
using LspRange = OmniSharp.Extensions.LanguageServer.Protocol.Models.Range;

namespace TypedBsl.LanguageServer;

/// <summary>
/// Completion в двух режимах:
///   1. После <c>.</c> (member-completion): <c>R.|X</c> → члены типа R.
///   2. Expression-позиция: locals, params, module vars, functions, Records.
///
/// Контекст определяется символом перед cursor: если <c>.</c> — member.
///
/// Работает только на валидном AST. <c>P.</c> (incomplete) — parse error,
/// AST = null, completion пустой. Error recovery — P4-21 (следующая итерация).
/// </summary>
public sealed class CompletionHandler : CompletionHandlerBase
{
    private readonly DocumentStore _store;
    private readonly AnalysisCache _cache;
    private readonly ProjectLoader _loader;

    private static readonly TextDocumentSelector TbslSelector =
        TextDocumentSelector.ForPattern("**/*.tbsl");

    public CompletionHandler(DocumentStore store, AnalysisCache cache, ProjectLoader loader)
    {
        _store = store;
        _cache = cache;
        _loader = loader;
    }

    public override Task<CompletionList> Handle(
        CompletionParams request, CancellationToken token)
    {
        var uri = request.TextDocument.Uri.ToUri();
        var doc = _store.Get(uri);
        if (doc?.Ast is null) return Task.FromResult(Empty());

        var provider = _cache.GetOrCreate(uri, doc, _loader.GetProject(uri));
        if (provider is null) return Task.FromResult(Empty());

        // LSP: 0-based. Наш Span: Line 1-based, Column 0-based.
        var line = request.Position.Line + 1;
        var col = request.Position.Character;

        // Контекст: символ перед cursor.
        var before = CharBefore(doc.Source, request.Position.Line, request.Position.Character);
        IReadOnlyList<MemberInfo> members;
        if (before == '.')
        {
            members = provider.GetMemberCompletionsAtPosition(line, col);
        }
        else
        {
            members = provider.GetExpressionCompletionsAtPosition(line, col);
        }

        if (members.Count == 0) return Task.FromResult(Empty());

        var items = members.Select(m => new CompletionItem
        {
            Label = m.Name,
            Kind = m.Kind switch
            {
                MemberKind.Method => CompletionItemKind.Method,
                MemberKind.Field => CompletionItemKind.Field,
                _ => CompletionItemKind.Text,
            },
            Detail = m.Kind == MemberKind.Method && m.Type is FunctionType ft
                ? FormatSignature(ft)
                : m.Type.ToString(),
        }).ToList();

        return Task.FromResult(new CompletionList(items));
    }

    /// <summary>
    /// Resolve: дообогащение completion-item после выбора.
    /// Мы не используем (ResolveProvider = false) — detail/signature уже
    /// в initial response. Abstract в базовом классе, поэтому no-op.
    /// </summary>
    public override Task<CompletionItem> Handle(
        CompletionItem request, CancellationToken cancellationToken)
        => Task.FromResult(request);

    protected override CompletionRegistrationOptions CreateRegistrationOptions(
        CompletionCapability capability, ClientCapabilities clientCapabilities)
        => new()
        {
            DocumentSelector = TbslSelector,
            TriggerCharacters = new Container<string>(".", "<", "(", ","),
            ResolveProvider = false,
        };

    // ───────────── helpers ─────────────

    private static CompletionList Empty() => new(Array.Empty<CompletionItem>());

    private static string FormatSignature(FunctionType ft)
        => $"({string.Join(", ", ft.Parameters)}) => {ft.Return}";

    private static char CharBefore(string source, int lspLine, int lspCol)
    {
        if (lspCol == 0) return '\0';
        // Найти абсолютный offset: сумма длин строк + lspCol.
        int offset = 0;
        int curLine = 0;
        foreach (var ch in source)
        {
            if (curLine == lspLine) break;
            if (ch == '\n') curLine++;
            offset++;
        }
        var abs = offset + lspCol - 1;
        return abs >= 0 && abs < source.Length ? source[abs] : '\0';
    }
}