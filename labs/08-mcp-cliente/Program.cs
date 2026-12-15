// Lab 08 · Cliente MCP: un agente que usa las herramientas de un servidor MCP
// Por HTTP: arranca antes el servidor (dotnet run --project ../08-mcp-servidor) y luego  dotnet run
// Por stdio: el cliente arranca el servidor como proceso hijo:  dotnet run -- --stdio
// Prueba: «¿Qué pedidos tengo?» y «Cancela el del robot aspirador».

using System.Text.Json;
using Labs.Shared;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

// 1. Transporte: HTTP (servidor remoto) o stdio (proceso local).
IClientTransport transporte = args.Contains("--stdio")
    ? new StdioClientTransport(new StdioClientTransportOptions
    {
        Name = "PedidosCasaKilovatio",
        Command = "dotnet",
        Arguments = ["run", "--project", Path.Combine("..", "08-mcp-servidor"), "--no-launch-profile", "--", "--stdio"],
    })
    : new HttpClientTransport(new HttpClientTransportOptions
    {
        Name = "PedidosCasaKilovatio",
        Endpoint = new Uri("http://localhost:5100/mcp"),
    });

// 2. Conexión. El manejador de elicitation permite al servidor preguntar directamente a la persona.
await using McpClient mcp = await McpClient.CreateAsync(transporte, new McpClientOptions
{
    Handlers = new McpClientHandlers { ElicitationHandler = PreguntarEnConsola },
});

// 3. Descubrir lo que ofrece el servidor.
IList<McpClientTool> herramientasMcp = await mcp.ListToolsAsync();
Console.WriteLine("Herramientas del servidor:");
foreach (McpClientTool h in herramientasMcp)
{
    ToolAnnotations? a = h.ProtocolTool.Annotations;
    Console.WriteLine($"  · {h.Name}{(a?.ReadOnlyHint == true ? " [solo lectura]" : "")}{(a?.DestructiveHint == true ? " [destructiva]" : "")}");
}

ReadResourceResult politica = await mcp.ReadResourceAsync("politicas://devoluciones");
Console.WriteLine($"Recurso leído: {politica.Contents.OfType<TextResourceContents>().First().Text[..40]}…");

IList<McpClientPrompt> prompts = await mcp.ListPromptsAsync();
Console.WriteLine($"Prompts disponibles: {string.Join(", ", prompts.Select(p => p.Name))}\n");

// 4. Cada McpClientTool es un AIFunction: se pasa al agente como cualquier otra herramienta.
//    Las anotaciones son pistas del servidor, no garantías: aquí, además, se exige aprobación en las destructivas.
List<AITool> herramientas = herramientasMcp
    .Select(h => h.ProtocolTool.Annotations?.DestructiveHint == true ? new ApprovalRequiredAIFunction(h) : (AITool)h)
    .ToList();

AIAgent agente = ConfiguracionLabs.CrearChatClient(args).AsAIAgent(
    name: "AsistenteCasaKilovatio",
    instructions: "Eres el asistente de Casa Kilovatio. Usa las herramientas para consultar y gestionar pedidos.",
    tools: herramientas);

AgentSession sesion = await agente.CreateSessionAsync();
Console.WriteLine("Escribe tu mensaje (línea vacía para salir).");

while (Console.ReadLine() is { Length: > 0 } entrada)
{
    AgentResponse respuesta = await agente.RunAsync(entrada, sesion);

    // Primera barrera: la aplicación pide aprobación antes de llamar a una herramienta destructiva.
    while (Consola.AprobacionesPendientes(respuesta.Messages) is { Count: > 0 } pendientes)
    {
        respuesta = await agente.RunAsync(Consola.PreguntarAprobaciones(pendientes), sesion);
    }

    Console.WriteLine($"Asistente: {respuesta.Text}\n");
}

// Segunda barrera: el propio servidor pide confirmación con elicitation, y llega aquí.
static ValueTask<ElicitResult> PreguntarEnConsola(ElicitRequestParams? peticion, CancellationToken ct)
{
    Console.Write($"🔔 El servidor pregunta: {peticion?.Message} (s/n): ");
    bool si = Console.ReadLine()?.Trim().Equals("s", StringComparison.OrdinalIgnoreCase) == true;

    return ValueTask.FromResult(new ElicitResult
    {
        Action = "accept",
        Content = new Dictionary<string, JsonElement> { ["confirmar"] = JsonSerializer.SerializeToElement(si) },
    });
}
