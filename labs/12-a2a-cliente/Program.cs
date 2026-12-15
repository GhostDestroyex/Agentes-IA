// Lab 12 · Cliente A2A: descubre un agente remoto por su tarjeta y lo usa
// Arranca antes el lab 12-a2a-servidor. Después:  dotnet run
// Los pasos 1 a 3 no necesitan modelo local; el paso 4 sí (un agente local usa al remoto como herramienta).

using A2A;
using Labs.Shared;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.A2A;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;

var urlAgente = new Uri(ConfiguracionLabs.Cargar(args)["agente"] ?? "http://localhost:5300");

// 1. Descubrir: leer la tarjeta en /.well-known/agent-card.json
AgentCard tarjeta = await new A2ACardResolver(urlAgente).GetAgentCardAsync();
Console.WriteLine($"▶ {tarjeta.Name} v{tarjeta.Version}: {tarjeta.Description}");
foreach (A2A.AgentSkill skill in tarjeta.Skills ?? [])
{
    Console.WriteLine($"   · {skill.Name}: {skill.Description}");
}

foreach (AgentInterface interfaz in tarjeta.SupportedInterfaces ?? [])
{
    Console.WriteLine($"   ↔ {interfaz.ProtocolBinding} en {interfaz.Url}");
}

// 2. Convertir la tarjeta en un AIAgent. allowedHosts limita a qué servidores se conectará el cliente
//    aunque la tarjeta diga otra cosa: una tarjeta manipulada no puede redirigirte a otro sitio.
//    HTTP sin cifrar solo se permite aquí porque es localhost (opción experimental, MAAI001).
#pragma warning disable MAAI001
AIAgent remoto = tarjeta.AsAIAgent(
    allowedHosts: [urlAgente.Host],
    agentOptions: new A2AAgentOptions { AllowAgentCardHostsInsecureHttp = urlAgente.IsLoopback });
#pragma warning restore MAAI001

// 3. Usarlo como cualquier agente. La sesión mantiene el contexto de la conversación en el servidor remoto.
AgentSession sesion = await remoto.CreateSessionAsync();
Console.WriteLine("\n▶ Pregunta directa al agente remoto");
Console.WriteLine($"[cliente] ¿Mi cafetera de hace dos años sigue en garantía?");
Console.WriteLine($"[{tarjeta.Name}] {await remoto.RunAsync("¿Mi cafetera de hace dos años sigue en garantía?", sesion)}");

Console.Write($"[cliente] ¿Y si se cayó al suelo?\n[{tarjeta.Name}] ");
await foreach (AgentResponseUpdate parte in remoto.RunStreamingAsync("¿Y si se cayó al suelo?", sesion))
{
    Console.Write(parte.Text);
}

Console.WriteLine();

// 4. Un agente local que delega en el remoto cuando hace falta (agente como herramienta).
IChatClient modelo;
try
{
    modelo = ConfiguracionLabs.CrearChatClient(args);
}
catch (InvalidOperationException)
{
    Console.WriteLine("\n(Sin modelo local configurado: se omite el paso 4.)");
    return;
}

AIAgent recepcion = modelo.AsAIAgent(
    name: "recepcion",
    instructions: "Atiendes a los clientes de Casa Kilovatio. Para dudas de garantía o averías, consulta al servicio técnico. Responde en español.",
    tools: [remoto.AsAIFunction()]);

Console.WriteLine("\n▶ Agente local con el remoto como herramienta");
AgentResponse respuesta = await recepcion.RunAsync("Mi robot aspirador no carga la batería y lo compré hace un año. ¿Qué hago?");
foreach (FunctionCallContent llamada in respuesta.Messages.SelectMany(m => m.Contents).OfType<FunctionCallContent>())
{
    Console.WriteLine($"   (recepcion llamó a {llamada.Name})");
}

Console.WriteLine($"[recepcion] {respuesta.Text}");
