import * as path from 'path';
import * as vscode from 'vscode';
import {
    LanguageClient,
    LanguageClientOptions,
    ServerOptions,
    TransportKind,
} from 'vscode-languageclient/node';

let client: LanguageClient | undefined;

export function activate(context: vscode.ExtensionContext): void {
    // DLL собирается dotnet publish -o bin (framework-dependent).
    // Требует .NET 8 Runtime на машине (см. README).
    const serverDll = context.asAbsolutePath(
        path.join('bin', 'TypedBsl.LanguageServer.dll'));

    const serverOptions: ServerOptions = {
        command: 'dotnet',
        args: [serverDll],
        transport: TransportKind.stdio,
        options: { cwd: context.extensionPath },
    };

    const clientOptions: LanguageClientOptions = {
        documentSelector: [{ scheme: 'file', language: 'typedbsl' }],
        synchronize: {
            // Диагностики/hover/completion — через LSP-запросы, не через
            // fileEvents (у нас textDocument/didChange — full sync).
        },
    };

    client = new LanguageClient(
        'typedbsl',
        'TypedBSL Language Server',
        serverOptions,
        clientOptions
    );

    // Не await: activate() не может быть async. LanguageClient сам
    // делает handshake, hover/completion ждут готовности.
    client.start();
}

export function deactivate(): Thenable<void> | undefined {
    return client?.stop();
}