using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Web;
using ModelContextProtocol.Authentication;
using ModelContextProtocol.Client;

namespace SunoMcpPoc;

internal static class Program
{
    private const string SunoMcpEndpoint = "https://api.suno.com/mcp";
    private const int CallbackPort = 48322;
    private static readonly Uri RedirectUri = new($"http://127.0.0.1:{CallbackPort}/callback");

    private static readonly JsonSerializerOptions PrettyJson = new()
    {
        WriteIndented = true
    };

    public static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.WriteLine("============================================================");
        Console.WriteLine("  SUNO MCP PROOF OF CONCEPT v3 (Fase 2 - Descoberta Real)");
        Console.WriteLine("============================================================");
        Console.WriteLine($"Endpoint: {SunoMcpEndpoint}");
        Console.WriteLine($"Callback OAuth: {RedirectUri}");
        Console.WriteLine();

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        var report = new Dictionary<string, object?>
        {
            ["timestampUtc"] = DateTime.UtcNow.ToString("O"),
            ["endpoint"] = SunoMcpEndpoint
        };

        int exitCode = 0;

        try
        {
            using var httpClient = new HttpClient
            {
                Timeout = Timeout.InfiniteTimeSpan
            };

            var transportOptions = new HttpClientTransportOptions
            {
                Endpoint = new Uri(SunoMcpEndpoint),
                Name = "SunoMcpPoc",
                OAuth = new ClientOAuthOptions
                {
                    RedirectUri = RedirectUri,
                    AuthorizationRedirectDelegate = HandleBrowserOAuthAsync
                }
            };

            await using var transport = new HttpClientTransport(transportOptions, httpClient);

            Console.WriteLine("[1/3] Conectando ao servidor MCP do Suno (Streamable HTTP + OAuth/PKCE)...");
            Console.WriteLine("      Se o navegador abrir, conclua o login/autorizacao da sua conta Suno.");
            Console.WriteLine();

            await using var client = await McpClient.CreateAsync(transport, cancellationToken: cts.Token);

            Console.WriteLine("[OK] Conexao MCP inicializada!");
            Console.WriteLine($"     Servidor: {client.ServerInfo?.Name} {client.ServerInfo?.Version}");

            report["serverInfo"] = new
            {
                name = client.ServerInfo?.Name,
                version = client.ServerInfo?.Version
            };

            Console.WriteLine();
            Console.WriteLine("[2/3] Descobrindo ferramentas disponiveis (tools/list)...");
            var tools = await client.ListToolsAsync(cancellationToken: cts.Token);

            Console.WriteLine($"[OK] {tools.Count} ferramenta(s) descoberta(s):");
            Console.WriteLine();

            var toolDump = new List<object>();
            for (int i = 0; i < tools.Count; i++)
            {
                var t = tools[i];
                Console.WriteLine($"  [{i + 1}] {t.Name}");
                if (!string.IsNullOrWhiteSpace(t.Description))
                    Console.WriteLine($"      {t.Description}");

                toolDump.Add(new
                {
                    name = t.Name,
                    description = t.Description,
                    jsonSchema = t.JsonSchema
                });
            }

            report["toolsCount"] = tools.Count;
            report["tools"] = toolDump;

            await SaveReportAsync(report);

            Console.WriteLine();
            Console.WriteLine("[3/3] Teste opcional de consulta SOMENTE LEITURA:");
            Console.WriteLine("      Digite o numero de uma ferramenta de consulta para testar (ou Enter para sair):");
            Console.Write("> ");
            var choice = Console.ReadLine()?.Trim();

            if (int.TryParse(choice, out int idx) && idx >= 1 && idx <= tools.Count)
            {
                var selected = tools[idx - 1];
                Console.WriteLine();
                Console.WriteLine($"Esquema JSON de '{selected.Name}':");
                Console.WriteLine(JsonSerializer.Serialize(selected.JsonSchema, PrettyJson));
                Console.WriteLine();
                Console.WriteLine("Digite os argumentos em JSON (ou pressione Enter para {}):");
                Console.Write("> ");
                var rawArgs = Console.ReadLine()?.Trim();

                var argDict = new Dictionary<string, object?>();
                if (!string.IsNullOrWhiteSpace(rawArgs))
                {
                    var parsed = JsonSerializer.Deserialize<Dictionary<string, object?>>(rawArgs);
                    if (parsed != null) argDict = parsed;
                }

                Console.WriteLine($"Invocando '{selected.Name}'...");
                var result = await client.CallToolAsync(selected.Name, argDict, cancellationToken: cts.Token);

                var serializedResult = JsonSerializer.Serialize(result, PrettyJson);
                Console.WriteLine();
                Console.WriteLine("Resultado retornado pelo servidor:");
                Console.WriteLine(serializedResult.Length > 3000
                    ? serializedResult[..3000] + "\n... (truncado no console; completo em mcp-poc-report.json)"
                    : serializedResult);

                report["sampleCall"] = new
                {
                    tool = selected.Name,
                    arguments = argDict,
                    result
                };

                await SaveReportAsync(report);
            }

            Console.WriteLine();
            Console.WriteLine("Relatorio salvo em: mcp-poc-report.json");
            Console.WriteLine("Envie o conteudo de mcp-poc-report.json para continuarmos a Fase 3.");
        }
        catch (Exception ex)
        {
            exitCode = 1;
            Console.WriteLine();
            Console.WriteLine("[ERRO] Falha durante a Prova de Conceito MCP:");
            Console.WriteLine($"       {ex.GetType().Name}: {ex.Message}");
            if (ex.InnerException != null)
                Console.WriteLine($"       Inner: {ex.InnerException.GetType().Name}: {ex.InnerException.Message}");

            report["error"] = new
            {
                type = ex.GetType().FullName,
                message = ex.Message,
                inner = ex.InnerException?.Message
            };
            await SaveReportAsync(report);
        }

        Console.WriteLine();
        Console.WriteLine("Pressione Enter para fechar...");
        Console.ReadLine();
        return exitCode;
    }

    private static async Task<string?> HandleBrowserOAuthAsync(
        Uri authorizationUri,
        Uri redirectUri,
        CancellationToken cancellationToken)
    {
        HttpListener? listener = null;
        Task<HttpListenerContext>? listenerTask = null;

        try
        {
            var prefix = $"{redirectUri.Scheme}://{redirectUri.Host}:{redirectUri.Port}/";
            listener = new HttpListener();
            listener.Prefixes.Add(prefix);
            listener.Start();
            listenerTask = listener.GetContextAsync();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[AVISO] Listener local em 127.0.0.1 bloqueado ({ex.Message}).");
            Console.WriteLine("        Usando modo manual de colagem da URL de retorno.");
            listener?.Close();
            listener = null;
        }

        Console.WriteLine("[OAuth] Abrindo navegador padrao para autorizacao oficial do Suno...");
        Console.WriteLine($"[URL]   {authorizationUri}");
        Console.WriteLine();

        try
        {
            Process.Start(new ProcessStartInfo(authorizationUri.ToString()) { UseShellExecute = true });
        }
        catch
        {
            Console.WriteLine("[AVISO] Nao foi possivel abrir o navegador automaticamente. Copie e abra a URL acima.");
        }

        Console.WriteLine("------------------------------------------------------------");
        Console.WriteLine("SE A REDE BLOQUEAR LOCALHOST (pagina de erro ao redirecionar):");
        Console.WriteLine("1. Copie a URL completa da barra de endereco do navegador");
        Console.WriteLine("   (ex: http://127.0.0.1:48322/callback?code=...)");
        Console.WriteLine("2. Cole aqui abaixo e pressione Enter:");
        Console.WriteLine("------------------------------------------------------------");
        Console.Write("URL de retorno (ou aguarde redirecionamento automatico): ");

        var consoleTask = Task.Run(() => Console.ReadLine(), cancellationToken);

        using var reg = cancellationToken.Register(() =>
        {
            try { listener?.Stop(); } catch { }
        });

        try
        {
            if (listenerTask != null)
            {
                var winner = await Task.WhenAny(listenerTask, consoleTask);
                if (winner == listenerTask && listenerTask.IsCompletedSuccessfully)
                {
                    var context = await listenerTask;
                    var query = HttpUtility.ParseQueryString(context.Request.Url?.Query ?? string.Empty);
                    var code = query["code"];
                    var error = query["error"];

                    var html = string.IsNullOrWhiteSpace(error)
                        ? "<html><body style='font-family:sans-serif;background:#181a1e;color:#f2f4f8;padding:32px'><h2>Autorizacao concluida!</h2><p>Voce ja pode fechar esta aba e voltar ao terminal do SunoMcpPoc.</p></body></html>"
                        : $"<html><body style='font-family:sans-serif;background:#181a1e;color:#ff8a8a;padding:32px'><h2>Autorizacao recusada/erro</h2><p>{WebUtility.HtmlEncode(error)}</p></body></html>";

                    var bytes = Encoding.UTF8.GetBytes(html);
                    context.Response.ContentType = "text/html; charset=utf-8";
                    context.Response.ContentLength64 = bytes.Length;
                    await context.Response.OutputStream.WriteAsync(bytes, cancellationToken);
                    context.Response.Close();

                    Console.WriteLine();
                    Console.WriteLine("[OK] Codigo OAuth recebido automaticamente via localhost.");
                    return code;
                }
            }

            var pasted = (await consoleTask)?.Trim();
            if (string.IsNullOrWhiteSpace(pasted))
                return null;

            return ExtractCodeFromInput(pasted);
        }
        finally
        {
            try { listener?.Stop(); listener?.Close(); } catch { }
        }
    }

    private static string? ExtractCodeFromInput(string input)
    {
        if (Uri.TryCreate(input, UriKind.Absolute, out var uri))
        {
            var query = HttpUtility.ParseQueryString(uri.Query);
            var code = query["code"];
            if (!string.IsNullOrWhiteSpace(code))
                return code;
        }

        if (input.Contains("code=", StringComparison.OrdinalIgnoreCase))
        {
            var idx = input.IndexOf("code=", StringComparison.OrdinalIgnoreCase);
            var query = HttpUtility.ParseQueryString(input[idx..]);
            var code = query["code"];
            if (!string.IsNullOrWhiteSpace(code))
                return code;
        }

        return input;
    }

    private static async Task SaveReportAsync(Dictionary<string, object?> report)
    {
        var cwdPath = Path.Combine(Directory.GetCurrentDirectory(), "mcp-poc-report.json");
        var exeDir = Path.GetDirectoryName(Environment.ProcessPath);
        var json = JsonSerializer.Serialize(report, PrettyJson);
        await File.WriteAllTextAsync(cwdPath, json, Encoding.UTF8);

        if (!string.IsNullOrWhiteSpace(exeDir))
        {
            var exePath = Path.Combine(exeDir, "mcp-poc-report.json");
            if (!string.Equals(exePath, cwdPath, StringComparison.OrdinalIgnoreCase))
            {
                try { await File.WriteAllTextAsync(exePath, json, Encoding.UTF8); } catch { }
            }
        }
    }
}
