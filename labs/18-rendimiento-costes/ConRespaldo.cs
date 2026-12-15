using Microsoft.Extensions.AI;

namespace Lab18.RendimientoCostes;

/// <summary>
/// Llama al modelo principal con un tiempo máximo. Si tarda demasiado o falla, repite la petición con el modelo de
/// respaldo. La cancelación de quien llama no activa el respaldo: se propaga.
/// </summary>
/// <remarks>
/// Solo para llamadas que se pueden repetir sin efectos: aquí no hay herramientas que cambien nada. En un agente con
/// herramientas, el respaldo debe ir por debajo de la invocación de funciones (cada llamada al modelo), no por encima
/// del turno completo, o una herramienta ya ejecutada se ejecutaría dos veces.
/// </remarks>
public sealed class ConRespaldo(IChatClient principal, IChatClient respaldo, TimeSpan tiempoMaximo) : DelegatingChatClient(principal)
{
    private int _respaldos;

    public int Respaldos => _respaldos;

    public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        List<ChatMessage> mensajes = messages.ToList();
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limite.CancelAfter(tiempoMaximo);
        try
        {
            return await base.GetResponseAsync(mensajes, options, limite.Token);
        }
        // Tiempo agotado o error del proveedor. En producción, distingue los errores: una petición no válida (400)
        // fallará igual con el respaldo, y un 429 quizá deba esperar lo que indique Retry-After.
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            Interlocked.Increment(ref _respaldos);
            return await respaldo.GetResponseAsync(mensajes, options, cancellationToken);
        }
    }
}
