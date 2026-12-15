// Lab 08 · Servidor MCP con las herramientas de pedidos de Casa Kilovatio
// Por HTTP (Streamable HTTP, sin estado):   dotnet run              → http://localhost:5100/mcp
// Por stdio (lo arranca el propio cliente): dotnet run -- --stdio
// Para probarlo sin escribir código: npx @modelcontextprotocol/inspector (ver docs/08-mcp.md)

using Lab08.McpServidor;
using Labs.Shared.Tienda;

if (args.Contains("--stdio"))
{
    var host = Host.CreateApplicationBuilder(args);

    // En stdio, la salida estándar es el canal del protocolo: los registros deben ir a la salida de error.
    host.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

    host.Services.AddSingleton<RepositorioPedidos>();
    host.Services.AddMcpServer()
        .WithStdioServerTransport()
        .WithTools<HerramientasPedidosMcp>()
        .WithResources<RecursosPoliticas>()
        .WithPrompts<PromptsAtencion>();

    await host.Build().RunAsync();
    return;
}

var builder = WebApplication.CreateBuilder(args);

// Solo se aceptan peticiones dirigidas a la propia máquina (protección frente a DNS rebinding).
builder.Configuration["AllowedHosts"] = "localhost;127.0.0.1;[::1]";

builder.Services.AddSingleton<RepositorioPedidos>();
builder.Services.AddMcpServer()
    .WithHttpTransport()          // sin estado por defecto desde el SDK 2.0
    .WithTools<HerramientasPedidosMcp>()
    .WithResources<RecursosPoliticas>()
    .WithPrompts<PromptsAtencion>();

WebApplication app = builder.Build();
app.MapMcp("/mcp");

Console.WriteLine("Servidor MCP escuchando en http://localhost:5100/mcp (Ctrl+C para parar).");
await app.RunAsync("http://localhost:5100");
