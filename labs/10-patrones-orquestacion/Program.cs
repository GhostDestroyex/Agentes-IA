// Lab 10 · Los cinco patrones de orquestación multiagente sobre el mismo caso
//    dotnet run -- --patron=secuencial   → redactor y luego revisor
//    dotnet run -- --patron=concurrente  → tres especialistas a la vez, respuestas combinadas
//    dotnet run -- --patron=handoff      → recepción deriva al especialista (conversación)
//    dotnet run -- --patron=grupo        → redactor y revisor se turnan hasta que el revisor aprueba
//    dotnet run -- --patron=magentic     → un coordinador planifica y reparte el trabajo (necesita un modelo capaz)

using Lab10.PatronesOrquestacion;
using Labs.Shared;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Agents.AI.Workflows.Specialized.Magentic;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;

string patron = ConfiguracionLabs.Cargar(args)["patron"] ?? "secuencial";
var agentes = new Agentes(ConfiguracionLabs.CrearChatClient(args));

const string Caso = """
    Hola, compré una cafetera hace 20 días y vivo en Tenerife. Hace un ruido raro.
    ¿Puedo devolverla o tengo que usar la garantía? ¿Cuánto tardaría en llegarme otra?
    """;

switch (patron)
{
    case "secuencial":
        // Cada agente recibe la conversación completa, incluida la respuesta del anterior.
        await EjecutarAsync(AgentWorkflowBuilder.BuildSequential("secuencial", [agentes.Redactor, agentes.Revisor]));
        break;

    case "concurrente":
        // Todos reciben la misma pregunta a la vez; el agregador combina las respuestas (por defecto, las une).
        await EjecutarAsync(AgentWorkflowBuilder.BuildConcurrent("concurrente", [agentes.Envios, agentes.Devoluciones, agentes.Garantia]));
        break;

    case "grupo":
        // Un gestor elige quién habla en cada turno. RoundRobin alterna; termina cuando el revisor aprueba o a los 6 turnos.
        Workflow grupo = AgentWorkflowBuilder
            .CreateGroupChatBuilderWith(participantes => new RoundRobinGroupChatManager(participantes, RevisorAprueba) { MaximumIterationCount = 6 })
            .AddParticipants([agentes.Redactor, agentes.Revisor])
            .WithName("grupo")
            .Build();
        await EjecutarAsync(grupo);
        break;

    case "magentic":
        // El coordinador crea un plan (que revisas tú), decide qué especialista trabaja en cada paso y revisa el progreso.
        // Necesita un modelo capaz: el coordinador debe devolver JSON válido en cada ronda.
        Workflow magentic = AgentWorkflowBuilder
            .CreateMagenticBuilderWith(agentes.Coordinador)
            .AddParticipants([agentes.Envios, agentes.Devoluciones, agentes.Garantia])
            .WithMaxRounds(10)
            .WithResponseLanguage("español")
            .WithName("magentic")
            .Build();
        await EjecutarAsync(magentic);
        break;

    case "handoff":
        await ConversarConHandoffAsync();
        break;

    default:
        Console.WriteLine("Patrón desconocido. Usa: secuencial, concurrente, handoff, grupo o magentic.");
        break;
}

// Ejecuta un workflow de agentes con el caso y muestra quién habla en cada momento.
async Task EjecutarAsync(Workflow workflow)
{
    Console.WriteLine($"Caso: {Caso}\n");

    await using StreamingRun ejecucion = await InProcessExecution.RunStreamingAsync(workflow, new List<ChatMessage> { new(ChatRole.User, Caso) });

    // Los agentes de un workflow esperan un TurnToken para empezar; emitEvents activa los eventos de streaming.
    await ejecucion.TrySendMessageAsync(new TurnToken(emitEvents: true));

    string? autorAnterior = null;
    await foreach (WorkflowEvent evento in ejecucion.WatchStreamAsync())
    {
        switch (evento)
        {
            case AgentResponseUpdateEvent actualizacion:
                string autor = actualizacion.Update.AuthorName ?? actualizacion.ExecutorId;
                if (autor != autorAnterior)
                {
                    Console.Write($"\n\n[{autor}] ");
                    autorAnterior = autor;
                }

                Console.Write(actualizacion.Update.Text);
                break;

            case WorkflowOutputEvent salida when salida.Data is List<ChatMessage> mensajes:
                Console.WriteLine($"\n\n— Fin: el workflow devuelve {mensajes.Count} mensajes ({string.Join(", ", mensajes.Select(m => m.AuthorName ?? m.Role.Value))}).");
                break;

            // Magentic pide por defecto que una persona revise el plan antes de empezar.
            case RequestInfoEvent peticion when peticion.Request.TryGetDataAs(out MagenticPlanReviewRequest? revision):
                Console.WriteLine($"\n\n📋 Plan del coordinador:\n{revision.Plan.Text}\n");
                Console.Write("¿Lo apruebas? (Intro para aprobar, o escribe qué cambiar): ");
                string? cambios = Console.ReadLine();
                await ejecucion.SendResponseAsync(peticion.Request.CreateResponse(
                    string.IsNullOrWhiteSpace(cambios) ? revision.Approve() : revision.Revise(cambios)));
                break;

            case MagenticProgressLedgerUpdatedEvent progreso:
                Console.WriteLine($"\n\n🧭 Coordinador → {progreso.ProgressLedger.NextSpeaker}: {progreso.ProgressLedger.InstructionOrQuestion}");
                break;

            case WorkflowErrorEvent error:
                Console.WriteLine($"\n✗ Error: {error.Data}");
                break;
        }
    }
}

// Handoff: una conversación en la que la recepción deriva al especialista, y el especialista puede devolverla.
// El workflow se convierte en un agente, así que se usa con sesiones como cualquier otro.
async Task ConversarConHandoffAsync()
{
    Workflow handoff = AgentWorkflowBuilder.CreateHandoffBuilderWith(agentes.Recepcion)
        .WithHandoffs(agentes.Recepcion, [agentes.Envios, agentes.Devoluciones, agentes.Garantia])
        .WithHandoffs([agentes.Envios, agentes.Devoluciones, agentes.Garantia], agentes.Recepcion)
        .EnableReturnToPrevious()   // el siguiente mensaje del cliente va al último agente que habló, no a recepción
        .WithName("handoff")
        .Build();

    AIAgent atencion = handoff.AsAIAgent(name: "atencion-cliente");
    AgentSession sesion = await atencion.CreateSessionAsync();

    Console.WriteLine("Escribe tu consulta (línea vacía para salir). Prueba con el caso de la cafetera.");
    while (Console.ReadLine() is { Length: > 0 } entrada)
    {
        AgentResponse respuesta = await atencion.RunAsync(entrada, sesion);
        foreach (ChatMessage mensaje in respuesta.Messages.Where(m => !string.IsNullOrWhiteSpace(m.Text)))
        {
            Console.WriteLine($"[{mensaje.AuthorName}] {mensaje.Text}");
        }
    }
}

// Condición de fin del chat en grupo: el último mensaje del revisor dice APROBADO.
static ValueTask<bool> RevisorAprueba(RoundRobinGroupChatManager gestor, IEnumerable<ChatMessage> historial, CancellationToken ct)
{
    ChatMessage? ultimo = historial.LastOrDefault();
    return ValueTask.FromResult(ultimo?.AuthorName == "revisor" && ultimo.Text.Contains("APROBADO", StringComparison.OrdinalIgnoreCase));
}
