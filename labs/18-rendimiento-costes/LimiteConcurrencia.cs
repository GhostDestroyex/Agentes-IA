using System.Threading.RateLimiting;
using Microsoft.Extensions.AI;

namespace Lab18.RendimientoCostes;

/// <summary>
/// Limita cuántas llamadas al modelo se hacen a la vez desde este proceso. Protege la cuota de peticiones y tokens por
/// minuto del proveedor: si muchas tareas en paralelo superan la cuota, el proveedor responde 429 y todas esperan.
/// Las que no caben esperan en cola (hasta <paramref name="enCola"/>); si la cola está llena, fallan enseguida.
/// </summary>
public sealed class LimiteConcurrencia(IChatClient interno, int maximo, int enCola = 1_000) : DelegatingChatClient(interno)
{
    private readonly ConcurrencyLimiter _limitador = new(new ConcurrencyLimiterOptions
    {
        PermitLimit = maximo,
        QueueLimit = enCola,
        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
    });

    public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        using RateLimitLease permiso = await _limitador.AcquireAsync(1, cancellationToken);
        if (!permiso.IsAcquired)
        {
            throw new InvalidOperationException("Demasiadas llamadas al modelo en espera.");
        }

        return await base.GetResponseAsync(messages, options, cancellationToken);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _limitador.Dispose();
        }

        base.Dispose(disposing);
    }
}
