using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OmniSharp.Extensions.LanguageServer.Protocol.Models;
using OmniSharp.Extensions.LanguageServer.Protocol.Server.Capabilities;
using OmniSharp.Extensions.LanguageServer.Server;
using TypedBsl.LanguageServer;

var server = await LanguageServer.From(options =>
{
    options
        .WithInput(Console.OpenStandardInput())
        .WithOutput(Console.OpenStandardOutput())
        .ConfigureLogging(x => x
            .SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Warning)
            .AddLanguageProtocolLogging())
        .WithServices(services =>
        {
            services.AddSingleton<DocumentStore>();
            services.AddSingleton<AnalysisCache>();
            services.AddSingleton<ProjectLoader>();
            services.AddSingleton<DiagnosticsHandler>();
        })
        .WithHandler<TextDocumentSyncHandler>()
        .WithHandler<HoverHandler>()
        .WithHandler<CompletionHandler>()
        .WithHandler<FoldingRangeHandler>();
});

await server.WaitForExit;