using MediatR;
using OmniSharp.Extensions.LanguageServer.Protocol;
using OmniSharp.Extensions.LanguageServer.Protocol.Client.Capabilities;
using OmniSharp.Extensions.LanguageServer.Protocol.Document;
using OmniSharp.Extensions.LanguageServer.Protocol.Models;
using OmniSharp.Extensions.LanguageServer.Protocol.Server.Capabilities;

namespace TypedBsl.LanguageServer;

/// <summary>Синхронизация документов (full sync). На didOpen/didChange —
/// обновить <see cref="DocumentStore"/>, инвалидировать <see cref="AnalysisCache"/>,
/// запланировать <see cref="DiagnosticsHandler"/>.
///
/// Наследуемся от <see cref="TextDocumentSyncHandlerBase"/>: он реализует
/// IDidOpen/DidChange/DidSave/DidCloseTextDocumentHandler и регистрационные
/// опции. Переопределяем только Handle-методы + CreateRegistrationOptions.
/// <c>Change</c> — свойство без override (не virtual в базовом классе,
/// см. DevSkim 0.19.x).</summary>
public sealed class TextDocumentSyncHandler : TextDocumentSyncHandlerBase
{
    private readonly DocumentStore _store;
    private readonly AnalysisCache _cache;
    private readonly DiagnosticsHandler _diagnostics;
    private readonly ProjectLoader _loader;

    private static readonly TextDocumentSelector TbslSelector =
        TextDocumentSelector.ForPattern("**/*.tbsl");

    public TextDocumentSyncHandler(
        DocumentStore store, AnalysisCache cache, DiagnosticsHandler diagnostics,
        ProjectLoader loader)
    {
        _store = store;
        _cache = cache;
        _diagnostics = diagnostics;
        _loader = loader;
    }

    /// <summary>Full sync: на каждый didChange клиент присылает весь текст.
    /// Не virtual в базовом классе — поэтому без override.</summary>
    public TextDocumentSyncKind Change { get; } = TextDocumentSyncKind.Full;

    public override Task<Unit> Handle(DidOpenTextDocumentParams request, CancellationToken token)
    {
        var uri = request.TextDocument.Uri.ToUri();
        var name = _loader.GetModuleName(uri);
        _store.Set(uri, request.TextDocument.Version ?? 0, request.TextDocument.Text, name);
        _cache.Invalidate(uri);
        _diagnostics.Schedule(uri);
        return Unit.Task;
    }

    public override Task<Unit> Handle(DidChangeTextDocumentParams request, CancellationToken token)
    {
        var uri = request.TextDocument.Uri.ToUri();
        var last = request.ContentChanges.LastOrDefault();
        if (last is null) return Unit.Task;
        var name = _loader.GetModuleName(uri);
        _store.Set(uri, request.TextDocument.Version ?? 0, last.Text, name);
        _cache.Invalidate(uri);
        _diagnostics.Schedule(uri);
        return Unit.Task;
    }

    public override Task<Unit> Handle(DidSaveTextDocumentParams request, CancellationToken token)
    {
        var uri = request.TextDocument.Uri.ToUri();
        // На save — пересобрать ProjectContext (диск изменился) и
        // переопубликовать diagnostics для всех открытых (cross-module
        // зависимости могли сломаться/починиться).
        _loader.Rebuild(uri);
        _cache.InvalidateAll();
        _diagnostics.ScheduleAll();
        return Unit.Task;
    }

    public override Task<Unit> Handle(DidCloseTextDocumentParams request, CancellationToken token)
    {
        var uri = request.TextDocument.Uri.ToUri();
        _store.Remove(uri);
        _cache.Invalidate(uri);
        return Unit.Task;
    }

    public override TextDocumentAttributes GetTextDocumentAttributes(DocumentUri uri)
        => new(uri, "typedbsl");

    protected override TextDocumentSyncRegistrationOptions CreateRegistrationOptions(
        TextSynchronizationCapability capability, ClientCapabilities clientCapabilities)
        => new()
        {
            DocumentSelector = TbslSelector,
            Change = Change,
            Save = new SaveOptions { IncludeText = false },
        };
}