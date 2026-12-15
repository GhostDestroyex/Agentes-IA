// Lab 06 · Memoria a largo plazo con un AIContextProvider
// El asistente recuerda preferencias del cliente entre conversaciones distintas (no solo entre reinicios).
// 1. Ejecuta  dotnet run  y di, por ejemplo: «Prefiero que me entreguéis por la tarde, trabajo por las mañanas».
// 2. Escribe /nueva para empezar otra conversación y pregunta: «¿Cuándo me podéis entregar el pedido?».
// Comandos: /nueva (nueva conversación) · /recuerdos (ver la memoria) · /olvidar (borrar la memoria del cliente).

using Lab06.Memoria;
using Labs.Shared;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;

string cliente = ConfiguracionLabs.Cargar(args)["cliente"] ?? "cliente-42";
IChatClient chatClient = ConfiguracionLabs.CrearChatClient(args);

var almacen = new AlmacenRecuerdos(Path.Combine(AppContext.BaseDirectory, "recuerdos"));

// La extracción podría usar un modelo más pequeño y barato que el del asistente.
var memoria = new MemoriaCliente(almacen, extractor: chatClient);

AIAgent agente = chatClient.AsAIAgent(new ChatClientAgentOptions
{
    Name = "AsistenteCasaKilovatio",
    ChatOptions = new() { Instructions = "Eres el asistente de Casa Kilovatio. Responde en español y de forma breve." },
    AIContextProviders = [memoria],
});

AgentSession sesion = await NuevaSesionAsync();
Console.WriteLine($"Conversación de {cliente}. Escribe tu mensaje (línea vacía para salir).");

while (Console.ReadLine() is { Length: > 0 } entrada)
{
    switch (entrada)
    {
        case "/nueva":
            sesion = await NuevaSesionAsync();
            Console.WriteLine("Nueva conversación: el historial está vacío, pero la memoria se mantiene.\n");
            continue;
        case "/recuerdos":
            List<Recuerdo> recuerdos = await almacen.LeerAsync(cliente);
            Console.WriteLine(recuerdos.Count == 0 ? "No hay nada guardado.\n"
                : string.Join("\n", recuerdos.Select(r => $"- {r.Texto} ({r.Fecha:d})")) + "\n");
            continue;
        case "/olvidar":
            almacen.Olvidar(cliente);
            Console.WriteLine("Memoria del cliente borrada.\n");
            continue;
    }

    AgentResponse respuesta = await agente.RunAsync(entrada, sesion);
    Console.WriteLine($"Asistente: {respuesta.Text}\n");
}

async Task<AgentSession> NuevaSesionAsync()
{
    AgentSession nueva = await agente.CreateSessionAsync();
    memoria.AsignarCliente(nueva, cliente);   // el cliente viene de la autenticación, nunca del chat
    return nueva;
}
