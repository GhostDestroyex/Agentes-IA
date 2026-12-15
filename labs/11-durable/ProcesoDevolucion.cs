using Microsoft.Agents.AI;
using Microsoft.Agents.AI.DurableTask;
using Microsoft.DurableTask;

namespace Lab11.Durable;

/// <summary>
/// La devolución completa: esperar el paquete (días), inspeccionarlo con un agente, pedir aprobación
/// si el importe es alto (horas) y reembolsar. Mientras espera no ocupa memoria ni hilos, y no gasta tokens:
/// el estado está en el backend de Durable Task y la orquestación se reanuda cuando llega el evento.
/// </summary>
/// <remarks>
/// El código de una orquestación se <b>vuelve a ejecutar</b> desde el principio cada vez que se reanuda,
/// usando el historial guardado. Por eso debe ser determinista: nada de DateTime.Now, Guid.NewGuid,
/// llamadas HTTP ni E/S directas. Todo eso va en actividades o en agentes duraderos.
/// </remarks>
public sealed class ProcesoDevolucion : TaskOrchestrator<SolicitudDevolucion, ResultadoDevolucion>
{
    public const decimal ImporteRevision = 100m;
    public static readonly TimeSpan PlazoSupervisor = TimeSpan.FromHours(48);

    public override async Task<ResultadoDevolucion> RunAsync(TaskOrchestrationContext contexto, SolicitudDevolucion solicitud)
    {
        // 1. Esperar a que llegue el paquete. Si no llega en el plazo, se cancela.
        contexto.SetCustomStatus("Esperando el paquete en el almacén");
        PaqueteRecibido paquete;
        try
        {
            paquete = await contexto.WaitForExternalEvent<PaqueteRecibido>(Eventos.PaqueteRecibido, solicitud.PlazoPaquete);
        }
        catch (TaskCanceledException)
        {
            return new ResultadoDevolucion(solicitud.Pedido, "cancelada", "El paquete no llegó al almacén dentro del plazo.");
        }

        // 2. Un agente duradero revisa la nota del almacén. Su respuesta queda en el historial:
        //    si el proceso se reinicia, no se vuelve a llamar al modelo.
        contexto.SetCustomStatus("Inspeccionando el producto");
        DurableAIAgent inspector = contexto.GetAgent(Agentes.Inspector);
        AgentSession sesion = await inspector.CreateSessionAsync();
        AgentResponse<Inspeccion> inspeccion = await inspector.RunAsync<Inspeccion>(
            $"""
            Producto: {solicitud.Producto}. Motivo del cliente: {solicitud.Motivo}.
            Nota del almacén al recibirlo: {paquete.NotaAlmacen}
            ¿Está en condiciones de devolverse?
            """,
            sesion);

        if (!inspeccion.Result.Apto)
        {
            return new ResultadoDevolucion(solicitud.Pedido, "rechazada", inspeccion.Result.Motivo);
        }

        // 3. Importes altos: un supervisor decide. La orquestación puede esperar días sin coste.
        if (solicitud.Importe > ImporteRevision)
        {
            contexto.SetCustomStatus($"Esperando aprobación del supervisor ({solicitud.Importe:0.00} €)");
            DecisionSupervisor decision;
            try
            {
                decision = await contexto.WaitForExternalEvent<DecisionSupervisor>(Eventos.DecisionSupervisor, PlazoSupervisor);
            }
            catch (TaskCanceledException)
            {
                // Sin respuesta: no se decide solo. Se escala (aquí, se deja constancia).
                return new ResultadoDevolucion(solicitud.Pedido, "escalada", "El supervisor no respondió en 48 horas.");
            }

            if (!decision.Aprobada)
            {
                return new ResultadoDevolucion(solicitud.Pedido, "rechazada", $"Supervisor: {decision.Comentario}");
            }
        }

        // 4. El reembolso es una actividad: se reintenta si falla y se ejecuta una vez por orquestación.
        contexto.SetCustomStatus("Reembolsando");
        string referencia = await contexto.CallActivityAsync<string>(
            nameof(Reembolsar),
            solicitud,
            new TaskOptions(new TaskRetryOptions(new RetryPolicy(maxNumberOfAttempts: 3, firstRetryInterval: TimeSpan.FromSeconds(5)))));

        return new ResultadoDevolucion(solicitud.Pedido, "reembolsada", $"Reembolso {referencia}. {inspeccion.Result.Motivo}");
    }
}

/// <summary>
/// Actividad: aquí iría la llamada a la pasarela de pago. Las actividades pueden repetirse si el proceso
/// se cae justo después de ejecutarlas, así que deben ser idempotentes: usa el pedido como clave.
/// </summary>
public sealed class Reembolsar : TaskActivity<SolicitudDevolucion, string>
{
    public override Task<string> RunAsync(TaskActivityContext contexto, SolicitudDevolucion solicitud)
    {
        Console.WriteLine($"  💶 Reembolsando {solicitud.Importe:0.00} € del pedido {solicitud.Pedido} (clave de idempotencia: devolucion-{solicitud.Pedido})");
        return Task.FromResult($"RE-{solicitud.Pedido}");
    }
}
