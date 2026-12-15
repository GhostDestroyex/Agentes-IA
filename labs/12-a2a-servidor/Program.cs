// Lab 12 · Servidor A2A: publica el agente del servicio técnico para que otros agentes lo usen
//    dotnet run      → http://localhost:5300   (tarjeta en http://localhost:5300/.well-known/agent-card.json)
// Después, en otra terminal, ejecuta el lab 12-a2a-cliente.

using A2A;
using A2A.AspNetCore;
using Lab12.A2AServidor;
using Labs.Shared;
using Microsoft.Agents.AI.Hosting;
using Microsoft.Extensions.AI;

const string Url = "http://localhost:5300";

var builder = WebApplication.CreateBuilder(args);

// Solo peticiones dirigidas a la propia máquina. Para publicarlo de verdad: HTTPS y autenticación (ver docs/12).
builder.Configuration["AllowedHosts"] = "localhost;127.0.0.1;[::1]";

IChatClient modelo = ConfiguracionLabs.CrearChatClient(args);

IAgentHostBuilder agente = builder
    .AddAIAgent(AgenteGarantia.Nombre, (servicios, nombre) => AgenteGarantia.Crear(modelo))
    // Sin almacén de sesiones, el agente olvida la conversación en cada mensaje.
    // Las sesiones se aíslan por llamante con una «clave de aislamiento». Aquí no hay autenticación, así que se
    // permite que falte; con autenticación, usa builder.Services.UseClaimsBasedAgentIsolation() y quita esta opción.
    .WithInMemorySessionStore(aislamiento => aislamiento.AllowMissingIsolationKey = true)
    .AddA2AServer(opciones => opciones.ServerOptions = new A2AServerOptions { SupportsStreaming = true });

WebApplication app = builder.Build();

// Los dos enlaces de protocolo que anuncia la tarjeta, y la propia tarjeta.
app.MapA2AJsonRpc(agente, "/");
app.MapA2AHttpJson(agente, "/");
app.MapWellKnownAgentCard(AgenteGarantia.Tarjeta(Url));

Console.WriteLine($"Agente A2A en {Url} · tarjeta: {Url}/.well-known/agent-card.json (Ctrl+C para parar)");
await app.RunAsync(Url);
