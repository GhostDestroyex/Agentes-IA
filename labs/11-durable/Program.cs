// Lab 11 · Agentes duraderos: una devolución que espera días y sobrevive a reinicios
// Necesita el emulador de Durable Task Scheduler (ver docs/11-agentes-duraderos.md):
//    docker run -d --name dts-emulador -p 8080:8080 -p 8082:8082 mcr.microsoft.com/dts/dts-emulator:latest
// Después:  dotnet run           (y en otra terminal, o tras cerrar y volver a abrir, el mismo comando)
// Panel del emulador: http://localhost:8082

using Lab11.Durable;
using Labs.Shared;
using Labs.Shared.Tienda;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.DurableTask;
using Microsoft.DurableTask;
using Microsoft.DurableTask.Client;
using Microsoft.DurableTask.Client.AzureManaged;
using Microsoft.DurableTask.Worker;
using Microsoft.DurableTask.Worker.AzureManaged;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

IConfiguration config = ConfiguracionLabs.Cargar(args);
IChatClient modelo = ConfiguracionLabs.CrearChatClient(args);

// Cadena de conexión del emulador local. En Azure: Endpoint=https://….durabletask.io;TaskHub=…;Authentication=ManagedIdentity
string conexion = config["DurableTask:Conexion"] ?? "Endpoint=http://localhost:8080;TaskHub=default;Authentication=None";

// El mismo proceso es «worker» (ejecuta orquestaciones y agentes) y «cliente» (las inicia y les envía eventos).
// En producción suelen ir separados: la API es cliente y uno o varios workers procesan.
IHost host = Host.CreateDefaultBuilder(args)
    .ConfigureLogging(l => l.SetMinimumLevel(LogLevel.Warning))
    .ConfigureServices(servicios => servicios.ConfigureDurableAgents(
        opciones => Agentes.Registrar(opciones, modelo),
        workerBuilder: worker =>
        {
            worker.UseDurableTaskScheduler(conexion);
            worker.AddTasks(Agentes.RegistrarTareas);
        },
        clientBuilder: cliente => cliente.UseDurableTaskScheduler(conexion)))
    .Build();

await host.StartAsync();
DurableTaskClient durable = host.Services.GetRequiredService<DurableTaskClient>();
var pedidos = new RepositorioPedidos();

Console.WriteLine("""
    Comandos:
      nueva <pedido> [minutos]        inicia una devolución (pedidos 1003 o 2001); [minutos] = plazo para recibir el paquete
      paquete <pedido> <nota>         el almacén recibe el paquete («llega completo y precintado», «pantalla rota por un golpe»…)
      aprobar <pedido> | rechazar <pedido> <motivo>   decisión del supervisor
      estado <pedido>                 estado de la devolución
      chat <texto>                    habla con el agente de atención (sesión duradera)
      salir                           cierra el programa; las devoluciones siguen pendientes en el backend
    """);

while (Console.ReadLine() is { } linea && linea.Trim() != "salir")
{
    string[] partes = linea.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    if (partes.Length == 0)
    {
        continue;
    }

    try
    {
        await EjecutarAsync(partes);
    }
    catch (Exception ex) when (ex is not OutOfMemoryException)
    {
        Console.WriteLine($"  ✗ {ex.Message}");
    }
}

await host.StopAsync();

async Task EjecutarAsync(string[] partes)
{
    switch (partes[0])
    {
        case "nueva" when partes.Length >= 2 && pedidos.Buscar(partes[1]) is { } pedido:
            // Un identificador propio por pedido permite consultarla y enviarle eventos sin guardar nada más.
            // Si ya hay una en marcha con ese identificador, no se inicia otra.
            if (await durable.GetInstanceAsync(IdDe(pedido.Numero)) is { IsRunning: true })
            {
                Console.WriteLine("  Ya hay una devolución en curso para ese pedido.");
                break;
            }

            TimeSpan plazo = partes.Length == 3 && int.TryParse(partes[2], out int minutos) ? TimeSpan.FromMinutes(minutos) : TimeSpan.FromDays(14);
            string id = await durable.ScheduleNewOrchestrationInstanceAsync(
                nameof(ProcesoDevolucion),
                new SolicitudDevolucion(pedido.Numero, pedido.Producto, pedido.Importe, "No funciona como esperaba", plazo),
                new StartOrchestrationOptions(InstanceId: IdDe(pedido.Numero)));
            Console.WriteLine($"  ▶ Devolución iniciada: {id}. Esperando el paquete (plazo: {plazo}).");
            break;

        case "paquete" when partes.Length == 3:
            await durable.RaiseEventAsync(IdDe(partes[1]), Eventos.PaqueteRecibido, new PaqueteRecibido(partes[2]));
            Console.WriteLine("  📦 Evento enviado.");
            break;

        case "aprobar" when partes.Length >= 2:
            await durable.RaiseEventAsync(IdDe(partes[1]), Eventos.DecisionSupervisor, new DecisionSupervisor(true, "Aprobada"));
            Console.WriteLine("  ✓ Decisión enviada.");
            break;

        case "rechazar" when partes.Length >= 2:
            await durable.RaiseEventAsync(IdDe(partes[1]), Eventos.DecisionSupervisor, new DecisionSupervisor(false, partes.ElementAtOrDefault(2) ?? "Rechazada"));
            Console.WriteLine("  ✓ Decisión enviada.");
            break;

        case "estado" when partes.Length >= 2:
            OrchestrationMetadata? estado = await durable.GetInstanceAsync(IdDe(partes[1]), getInputsAndOutputs: true);
            if (estado is null)
            {
                Console.WriteLine("  No existe esa devolución.");
                break;
            }

            Console.WriteLine($"  {estado.RuntimeStatus} · {estado.ReadCustomStatusAs<string>()}");
            if (estado.RuntimeStatus == OrchestrationRuntimeStatus.Completed)
            {
                ResultadoDevolucion? resultado = estado.ReadOutputAs<ResultadoDevolucion>();
                Console.WriteLine($"  → {resultado?.Estado}: {resultado?.Detalle}");
            }

            break;

        case "chat" when partes.Length >= 2:
            Console.WriteLine($"  {await ConversarAsync(string.Join(' ', partes[1..]))}");
            break;

        default:
            Console.WriteLine("  Comando no reconocido o pedido inexistente.");
            break;
    }
}

// El agente de atención es duradero: su conversación se guarda en el backend. Aquí guardamos solo la
// referencia a la sesión en un fichero, para retomarla aunque cierres el programa.
async Task<string> ConversarAsync(string texto)
{
    AIAgent atencion = host.Services.GetDurableAgentProxy(Agentes.Atencion);
    string fichero = Path.Combine(AppContext.BaseDirectory, "sesion-atencion.json");

    AgentSession sesion = File.Exists(fichero)
        ? await atencion.DeserializeSessionAsync(System.Text.Json.JsonDocument.Parse(await File.ReadAllTextAsync(fichero)).RootElement)
        : await atencion.CreateSessionAsync();

    AgentResponse respuesta = await atencion.RunAsync(texto, sesion);
    await File.WriteAllTextAsync(fichero, (await atencion.SerializeSessionAsync(sesion)).GetRawText());
    return respuesta.Text;
}

static string IdDe(string pedido) => $"devolucion-{pedido}";
