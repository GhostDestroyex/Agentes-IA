using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;

namespace Lab10.WorkflowGrafo;

// Un ejecutor es un paso del workflow: recibe un mensaje y devuelve (o envía) otro.
// Con Executor<TEntrada, TSalida>, lo que devuelve HandleAsync se envía por las aristas de salida.

/// <summary>Comprueba si la devolución está dentro del plazo de 30 días. Lógica pura: sin modelo.</summary>
public sealed class ComprobarPlazo() : Executor<SolicitudDevolucion, Evaluacion>("comprobar-plazo")
{
    public const int PlazoDias = 30;

    public override ValueTask<Evaluacion> HandleAsync(SolicitudDevolucion solicitud, IWorkflowContext contexto, CancellationToken ct = default) =>
        ValueTask.FromResult(new Evaluacion(solicitud, solicitud.DiasDesdeEntrega <= PlazoDias));
}

public sealed class Rechazar() : Executor<Evaluacion, Resolucion>("rechazar")
{
    public override ValueTask<Resolucion> HandleAsync(Evaluacion evaluacion, IWorkflowContext contexto, CancellationToken ct = default) =>
        ValueTask.FromResult(new Resolucion(evaluacion.Solicitud, false, $"Han pasado más de {ComprobarPlazo.PlazoDias} días desde la entrega."));
}

public sealed class AprobarAutomaticamente() : Executor<Evaluacion, Resolucion>("aprobar-automaticamente")
{
    public override ValueTask<Resolucion> HandleAsync(Evaluacion evaluacion, IWorkflowContext contexto, CancellationToken ct = default) =>
        ValueTask.FromResult(new Resolucion(evaluacion.Solicitud, true, "Dentro de plazo y por debajo del importe que requiere revisión."));
}

/// <summary>
/// Prepara la pregunta al supervisor y guarda la solicitud en el estado compartido del workflow,
/// para que el paso siguiente la recupere cuando llegue la respuesta (quizá horas después, tras un reinicio).
/// </summary>
public sealed class PrepararAprobacion() : Executor<Evaluacion, PeticionAprobacion>("preparar-aprobacion")
{
    public const string Ambito = "devolucion";

    public override async ValueTask<PeticionAprobacion> HandleAsync(Evaluacion evaluacion, IWorkflowContext contexto, CancellationToken ct = default)
    {
        // Sin scopeName, el estado es privado de cada ejecutor: hay que usar un ámbito compartido.
        await contexto.QueueStateUpdateAsync("solicitud", evaluacion.Solicitud, scopeName: Ambito, cancellationToken: ct);

        SolicitudDevolucion s = evaluacion.Solicitud;
        return new PeticionAprobacion(s.Pedido, s.Producto, s.Importe, s.Motivo);
    }
}

public sealed class AplicarDecision() : Executor<DecisionSupervisor, Resolucion>("aplicar-decision")
{
    public override async ValueTask<Resolucion> HandleAsync(DecisionSupervisor decision, IWorkflowContext contexto, CancellationToken ct = default)
    {
        SolicitudDevolucion solicitud = await contexto.ReadStateAsync<SolicitudDevolucion>("solicitud", scopeName: PrepararAprobacion.Ambito, cancellationToken: ct)
            ?? throw new InvalidOperationException("No se encuentra la solicitud en el estado del workflow.");

        return new Resolucion(solicitud, decision.Aprobada, $"Revisada por un supervisor: {decision.Comentario}");
    }
}

/// <summary>
/// Redacta el mensaje para el cliente. Es el único paso que usa un modelo: el resto del workflow
/// es lógica determinista, más barata, rápida y fácil de probar.
/// </summary>
public sealed class NotificarCliente(AIAgent? redactor) : Executor<Resolucion, string>("notificar-cliente")
{
    public override async ValueTask<string> HandleAsync(Resolucion r, IWorkflowContext contexto, CancellationToken ct = default)
    {
        if (redactor is null)
        {
            // Sin modelo configurado: una plantilla.
            return $"Pedido {r.Solicitud.Pedido}: devolución {(r.Aprobada ? "aceptada" : "rechazada")}. {r.Motivo}";
        }

        AgentResponse respuesta = await redactor.RunAsync(
            $"""
            Escribe un mensaje breve para el cliente sobre su devolución.
            Pedido {r.Solicitud.Pedido} ({r.Solicitud.Producto}, {r.Solicitud.Importe:0.00} €).
            Resultado: {(r.Aprobada ? "aceptada" : "rechazada")}. Motivo: {r.Motivo}
            """,
            cancellationToken: ct);
        return respuesta.Text;
    }
}
