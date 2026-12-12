using OmniSharp.Extensions.LanguageServer.Protocol.Client.Capabilities;
using OmniSharp.Extensions.LanguageServer.Protocol.Document;
using OmniSharp.Extensions.LanguageServer.Protocol.Models;
using TypedBsl.Compiler;
using TypedBsl.Compiler.Ast;
using TypedBsl.Compiler.Semantics;
using TypedBsl.Compiler.Semantics.Query;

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
    private readonly KnownPlatformNames _knownNames;

    public CompletionHandler(
        DocumentStore store, AnalysisCache cache, ProjectLoader loader,
        KnownPlatformNames knownNames)
    {
        _store = store;
        _cache = cache;
        _loader = loader;
        _knownNames = knownNames;
    }

    public override Task<CompletionList> Handle(
        CompletionParams request, CancellationToken token)
    {
        try
        {
            return HandleCoreAsync(request, token);
        }
        catch (Exception)
        {
            return Task.FromResult(Empty());
        }
    }

    private Task<CompletionList> HandleCoreAsync(
        CompletionParams request, CancellationToken token)
    {
        var uri = request.TextDocument.Uri.ToUri();
        var doc = _store.Get(uri);
        if (doc is null) return Task.FromResult(Empty());

        // Не в комментарии/строке.
        if (DocumentStore.IsInCommentOrString(doc.Source,
            request.Position.Line, request.Position.Character))
            return Task.FromResult(Empty());

        var before = CharBefore(doc.Source, request.Position.Line, request.Position.Character);

        if (doc.Ast is null) return Task.FromResult(Empty());

        var provider = _cache.GetOrCreate(uri, doc, _loader.GetProject(uri));
        if (provider is null) return Task.FromResult(Empty());

        var line = request.Position.Line + 1;
        var col = request.Position.Character;
        IReadOnlyList<MemberInfo> members;
        if (before == '.')
        {
            members = provider.GetMemberCompletionsAtPosition(line, col);
        }
        else
        {
            members = provider.GetExpressionCompletionsAtPosition(line, col);
        }

        return Task.FromResult(members.Count == 0 ? Empty() : ToCompletionList(members));
    }

    /// <summary>
    /// Resolve: дообогащение completion-item после выбора.
    /// Мы не используем (ResolveProvider = false) — detail/signature уже
    /// в initial response. Abstract в базовом классе, поэтому no-op.
    /// </summary>
    public override Task<CompletionItem> Handle(
        CompletionItem request, CancellationToken cancellationToken)
        => Task.FromResult(request);

    private static CompletionList ToCompletionList(IReadOnlyList<MemberInfo> members)
    {
        var items = members.Select(m =>
        {
            var isMethod = m.Kind == MemberKind.Method;
            var hasParams = isMethod && m.Type is FunctionType { Parameters.Count: > 0 };
            var insertText = isMethod
                ? (hasParams ? $"{m.Name}($0)" : $"{m.Name}()")
                : m.Name;

            return new CompletionItem
            {
                Label = m.Name,
                Kind = m.Kind switch
                {
                    MemberKind.Method => CompletionItemKind.Method,
                    MemberKind.Field => CompletionItemKind.Field,
                    _ => CompletionItemKind.Text,
                },
                Detail = m.Signature ?? m.Type.ToString(),
                InsertText = insertText,
                InsertTextFormat = isMethod
                    ? InsertTextFormat.Snippet
                    : InsertTextFormat.PlainText,
                // После вставки сниппета программно не приходит LSP-триггер `(` —
                // просим VS Code принудительно показать signature help.
                Command = isMethod && hasParams
                    ? new Command
                    {
                        Name = "editor.action.triggerParameterHints",
                        Title = "Trigger parameter hints",
                    }
                    : null,
            };
        }).ToList();
        return new CompletionList(items);
    }

    protected override CompletionRegistrationOptions CreateRegistrationOptions(
        CompletionCapability capability, ClientCapabilities clientCapabilities)
    {
        return new()
        {
            DocumentSelector = TbslSelector,
            TriggerCharacters = new Container<string>(".", "<", "(", ","),
            ResolveProvider = false,
        };
    }

    // ───────────── helpers ─────────────

    private static CompletionList Empty() => new(Array.Empty<CompletionItem>());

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

    private static readonly TextDocumentSelector TbslSelector =
        TextDocumentSelector.ForPattern("**/*.tbsl");
}