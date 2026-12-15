// Lab 05 · Primer agente y sesiones
// Un agente con instrucciones, una herramienta y middleware que conserva la conversación entre ejecuciones.
// 1. Ejecuta  dotnet run  y cuenta algo al asistente, por ejemplo: «Me llamo Ana y quiero saber qué pedidos tengo».
// 2. Cierra el programa (línea vacía) y vuelve a ejecutarlo: pregunta «¿Cómo me llamo?».
// Comandos: /nueva (borra la sesión) · /historial (muestra cuántos mensajes guarda la sesión).
// Otro cliente:  dotnet run -- --cliente=cliente-77

using System.Diagnostics;
using Lab05.Sesiones;
using Labs.Shared;
using Labs.Shared.Tienda;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;

// En una aplicación web, el cliente saldría del usuario autenticado, nunca de lo que escriba en el chat.
string cliente = ConfiguracionLabs.Cargar(args)["cliente"] ?? "cliente-42";

IChatClient chatClient = ConfiguracionLabs.CrearChatClient(args);
var herramientas = new HerramientasConsulta(new RepositorioPedidos(), cliente);

// 1. El agente: un IChatClient con instrucciones, nombre y herramientas.
//    AsAIAgent añade por su cuenta la invocación de funciones, así que no hace falta UseFunctionInvocation.
AIAgent agenteBase = chatClient.AsAIAgent(
    name: "AsistenteCasaKilovatio",
    instructions: """
        Eres el asistente de atención al cliente de Casa Kilovatio, una tienda online de hogar y electrónica.
        Responde en español, de forma breve y amable. Usa las herramientas para consultar pedidos;
        no inventes datos. Si no sabes algo, dilo.
        """,
    tools: [AIFunctionFactory.Create(herramientas.ListarMisPedidos)]);

// 2. Middleware de agente: envuelve cada ejecución. Aquí mide el tiempo de cada ejecución (y los tokens, en la versión sin streaming).
//    Se dan las dos versiones: con solo la normal, el streaming esperaría a la respuesta completa.
AIAgent agente = agenteBase.AsBuilder()
    .Use(MedirEjecucion, MedirEjecucionStreaming)
    .Build();

// 3. Sesiones: una por cliente, guardadas en disco junto al ejecutable.
var almacen = new AlmacenSesiones(Path.Combine(AppContext.BaseDirectory, "sesiones"));
AgentSession sesion = await almacen.ObtenerAsync(agente, cliente);

Console.WriteLine($"Conversación de {cliente}. Escribe tu mensaje (línea vacía para salir).");

while (Console.ReadLine() is { Length: > 0 } entrada)
{
    if (entrada == "/nueva")
    {
        almacen.Borrar(cliente);
        sesion = await agente.CreateSessionAsync();
        Console.WriteLine("Sesión borrada. Empezamos de cero.\n");
        continue;
    }

    if (entrada == "/historial")
    {
        // El historial lo guarda la aplicación dentro de la sesión (proveedor de historial en memoria por defecto).
        int mensajes = sesion.TryGetInMemoryChatHistory(out List<ChatMessage>? historial) ? historial.Count : 0;
        Console.WriteLine($"La sesión guarda {mensajes} mensajes.\n");
        continue;
    }

    Console.Write("Asistente: ");
    await foreach (AgentResponseUpdate trozo in agente.RunStreamingAsync(entrada, sesion))
    {
        Console.Write(trozo.Text);
    }

    Console.WriteLine("\n");

    // Se guarda después de cada turno: si el proceso se reinicia, la conversación sigue donde estaba.
    await almacen.GuardarAsync(agente, cliente, sesion);
}

static async Task<AgentResponse> MedirEjecucion(
    IEnumerable<ChatMessage> mensajes, AgentSession? sesion, AgentRunOptions? opciones, AIAgent siguiente, CancellationToken ct)
{
    var reloj = Stopwatch.StartNew();
    AgentResponse respuesta = await siguiente.RunAsync(mensajes, sesion, opciones, ct);
    Console.WriteLine($"[middleware] {reloj.ElapsedMilliseconds} ms · {respuesta.Usage?.TotalTokenCount ?? 0} tokens");
    return respuesta;
}

static async IAsyncEnumerable<AgentResponseUpdate> MedirEjecucionStreaming(
    IEnumerable<ChatMessage> mensajes, AgentSession? sesion, AgentRunOptions? opciones, AIAgent siguiente,
    [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
{
    var reloj = Stopwatch.StartNew();
    await foreach (AgentResponseUpdate trozo in siguiente.RunStreamingAsync(mensajes, sesion, opciones, ct))
    {
        yield return trozo;
    }

    Console.Write($"\n[middleware] {reloj.ElapsedMilliseconds} ms");
}
