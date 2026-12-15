// Lab 10 · Workflow en grafo: devoluciones con ramas, aprobación humana y checkpoints
//    dotnet run                       → procesa tres devoluciones; la tercera te pide aprobarla en la consola
//    dotnet run -- --pausar           → la tercera se queda esperando: el programa termina y guarda un checkpoint
//    dotnet run -- --reanudar=dev-1005 → reanuda desde el checkpoint (en otro proceso) y pide la aprobación
//    dotnet run -- --diagrama         → muestra el grafo en formato Mermaid
// Si hay un modelo configurado, redacta el mensaje al cliente con él; si no, usa una plantilla.

using Lab10.WorkflowGrafo;
using Labs.Shared;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Agents.AI.Workflows.Checkpointing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;

IConfiguration config = ConfiguracionLabs.Cargar(args);
AIAgent? redactor = CrearRedactor();

if (args.Contains("--diagrama"))
{
    Console.WriteLine(WorkflowVisualizer.ToMermaidString(ConstruirWorkflow(redactor)));
    return;
}

// Los checkpoints se guardan en disco: así un workflow puede esperar a una persona y reanudarse en otro proceso.
var gestorCheckpoints = CheckpointManager.CreateJson(
    new FileSystemJsonCheckpointStore(Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "checkpoints"))));

if (config["reanudar"] is { } sesionId)
{
    CheckpointInfo ultimo = await gestorCheckpoints.GetLatestCheckpointAsync(sesionId)
        ?? throw new InvalidOperationException($"No hay checkpoints de {sesionId}.");
    Console.WriteLine($"Reanudando {sesionId} desde el checkpoint {ultimo.CheckpointId}…");

    await using StreamingRun reanudado = await InProcessExecution.ResumeStreamingAsync(ConstruirWorkflow(redactor), ultimo, gestorCheckpoints);
    await SeguirAsync(reanudado, pausarEnPeticiones: false);
    return;
}

SolicitudDevolucion[] solicitudes =
[
    new("1003", "Auriculares inalámbricos", 59.90m, DiasDesdeEntrega: 10, "No me gusta cómo suenan"),
    new("1004", "Lavadora", 499.00m, DiasDesdeEntrega: 45, "Hace ruido"),
    new("1005", "Televisor 55\"", 599.00m, DiasDesdeEntrega: 12, "Prefiero un modelo más grande"),
];

foreach (SolicitudDevolucion solicitud in solicitudes)
{
    Console.WriteLine($"\n▶ Devolución del pedido {solicitud.Pedido} ({solicitud.Producto}, {solicitud.Importe:0.00} €, {solicitud.DiasDesdeEntrega} días)");

    // Un Workflow con instancias de ejecutores no se puede reutilizar en otra ejecución: se construye cada vez.
    await using StreamingRun ejecucion = await InProcessExecution.RunStreamingAsync(
        ConstruirWorkflow(redactor), solicitud, gestorCheckpoints, sessionId: $"dev-{solicitud.Pedido}");
    await SeguirAsync(ejecucion, pausarEnPeticiones: args.Contains("--pausar"));
}

// Recorre los eventos del workflow. Si llega una petición (aprobación del supervisor), pregunta en la consola,
// o, con --pausar, termina: el checkpoint guarda el punto exacto en el que se ha quedado.
static async Task SeguirAsync(StreamingRun ejecucion, bool pausarEnPeticiones)
{
    await foreach (WorkflowEvent evento in ejecucion.WatchStreamAsync())
    {
        switch (evento)
        {
            case ExecutorCompletedEvent completado:
                Console.WriteLine($"  ✓ {completado.ExecutorId}");
                break;

            case RequestInfoEvent peticion when peticion.Request.TryGetDataAs(out PeticionAprobacion? aprobacion):
                Console.WriteLine($"  ⏸ Necesita aprobación: {aprobacion.Producto}, {aprobacion.Importe:0.00} €. Motivo: «{aprobacion.Motivo}»");
                if (pausarEnPeticiones)
                {
                    Console.WriteLine($"  Guardado. Para continuar:  dotnet run -- --reanudar={ejecucion.SessionId}");
                    return;
                }

                Console.Write("  ¿Apruebas la devolución? (s/n): ");
                bool aprobada = Console.ReadLine()?.Trim().Equals("s", StringComparison.OrdinalIgnoreCase) == true;
                await ejecucion.SendResponseAsync(peticion.Request.CreateResponse(
                    new DecisionSupervisor(aprobada, aprobada ? "aprobada en consola" : "rechazada en consola")));
                break;

            case WorkflowOutputEvent salida:
                Console.WriteLine($"  ✉ {salida.Data}");
                break;

            case WorkflowErrorEvent error:
                Console.WriteLine($"  ✗ Error: {error.Data}");
                break;
        }
    }
}

// El grafo: ejecutores unidos por aristas. Las aristas condicionales deciden la rama según el mensaje.
static Workflow ConstruirWorkflow(AIAgent? redactor)
{
    var comprobarPlazo = new ComprobarPlazo();
    var rechazar = new Rechazar();
    var aprobarAutomaticamente = new AprobarAutomaticamente();
    var prepararAprobacion = new PrepararAprobacion();
    var aplicarDecision = new AplicarDecision();
    var notificar = new NotificarCliente(redactor);

    // Un puerto de petición saca un mensaje del workflow (a una persona o a otro sistema) y espera la respuesta.
    var aprobacionSupervisor = RequestPort.Create<PeticionAprobacion, DecisionSupervisor>("aprobacion-supervisor");

    const decimal ImporteRevision = 100m;

    return new WorkflowBuilder(comprobarPlazo)
        .WithName("devoluciones")
        .AddEdge<Evaluacion>(comprobarPlazo, rechazar, e => e is { DentroDePlazo: false })
        .AddEdge<Evaluacion>(comprobarPlazo, aprobarAutomaticamente, e => e is { DentroDePlazo: true } && e.Solicitud.Importe <= ImporteRevision)
        .AddEdge<Evaluacion>(comprobarPlazo, prepararAprobacion, e => e is { DentroDePlazo: true } && e.Solicitud.Importe > ImporteRevision)
        .AddEdge(prepararAprobacion, aprobacionSupervisor)
        .AddEdge(aprobacionSupervisor, aplicarDecision)
        .AddEdge(rechazar, notificar)
        .AddEdge(aprobarAutomaticamente, notificar)
        .AddEdge(aplicarDecision, notificar)
        .WithOutputFrom(notificar)
        .Build();
}

// El modelo es opcional en este lab: el grafo funciona igual sin él.
AIAgent? CrearRedactor()
{
    try
    {
        return ConfiguracionLabs.CrearChatClient(args).AsAIAgent(
            name: "redactor",
            instructions: "Escribes mensajes breves y amables para los clientes de Casa Kilovatio, en español. No prometas nada que no esté en los datos.");
    }
    catch (InvalidOperationException)
    {
        Console.WriteLine("(Sin modelo configurado: el mensaje al cliente se genera con una plantilla.)");
        return null;
    }
}
