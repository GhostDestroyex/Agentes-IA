using Microsoft.Extensions.AI;

namespace Lab18.RendimientoCostes;

/// <summary>
/// Cuenta las llamadas que llegan al modelo y los tokens que devuelve, y estima el coste con los precios por millón
/// de tokens. Se coloca justo encima del cliente del proveedor: lo que resuelve una caché no llega hasta aquí.
/// </summary>
public sealed class Contador(IChatClient interno, decimal entradaPorMillon, decimal salidaPorMillon) : DelegatingChatClient(interno)
{
    private int _llamadas;
    private long _entrada, _salida, _cacheados;

    public int Llamadas => _llamadas;
    public long TokensEntrada => Interlocked.Read(ref _entrada);
    public long TokensSalida => Interlocked.Read(ref _salida);

    /// <summary>Tokens de entrada que el proveedor sirvió de su caché de prompts (si lo informa).</summary>
    public long TokensCacheados => Interlocked.Read(ref _cacheados);

    public decimal Coste => (TokensEntrada * entradaPorMillon + TokensSalida * salidaPorMillon) / 1_000_000m;

    public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _llamadas);
        ChatResponse respuesta = await base.GetResponseAsync(messages, options, cancellationToken);
        Interlocked.Add(ref _entrada, respuesta.Usage?.InputTokenCount ?? 0);
        Interlocked.Add(ref _salida, respuesta.Usage?.OutputTokenCount ?? 0);
        Interlocked.Add(ref _cacheados, respuesta.Usage?.CachedInputTokenCount ?? 0);
        return respuesta;
    }

    public void Reiniciar()
    {
        _llamadas = 0;
        _entrada = _salida = _cacheados = 0;
    }
}
