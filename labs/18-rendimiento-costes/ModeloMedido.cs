using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace Lab18.RendimientoCostes;

/// <summary>
/// Modelo simulado para medir sin claves ni coste. Clasifica reseñas por palabras clave y responde a las demás
/// preguntas con un texto fijo. Tarda <paramref name="latencia"/> (± 30 %) y devuelve un uso de tokens aproximado
/// (un token cada cuatro caracteres). Con <paramref name="lentaCadaN"/> &gt; 0, una de cada N llamadas tarda 10 s.
/// No razona: sirve para comparar llamadas, tokens y tiempos, no la calidad.
/// </summary>
public sealed class ModeloMedido(string nombre, TimeSpan latencia, int lentaCadaN = 0) : IChatClient
{
    private int _llamadas;

    public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        List<ChatMessage> mensajes = messages.ToList();
        int numero = Interlocked.Increment(ref _llamadas);
        TimeSpan espera = lentaCadaN > 0 && numero % lentaCadaN == 0
            ? TimeSpan.FromSeconds(10)
            : latencia * (0.7 + Random.Shared.NextDouble() * 0.6);
        await Task.Delay(espera, cancellationToken);

        string pregunta = mensajes.LastOrDefault(m => m.Role == ChatRole.User)?.Text ?? "";
        string texto = pregunta.Contains("Reseña:", StringComparison.Ordinal)
            ? Clasificar(pregunta)
            : "Los pedidos a Canarias tienen un coste de envío de 9,95 € y tardan de 4 a 6 días laborables [envios.md › Canarias].";

        // Limitar la salida reduce tokens: el simulador respeta MaxOutputTokens recortando el texto.
        int salida = texto.Length / 4;
        if (options?.MaxOutputTokens is int maximo && salida > maximo)
        {
            texto = texto[..(maximo * 4)];
            salida = maximo;
        }

        int entrada = (options?.Instructions?.Length ?? 0) / 4 + mensajes.Sum(m => m.Text.Length) / 4 + 20;
        return new ChatResponse(new ChatMessage(ChatRole.Assistant, texto))
        {
            ModelId = nombre,
            Usage = new UsageDetails { InputTokenCount = entrada, OutputTokenCount = salida, TotalTokenCount = entrada + salida },
        };
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        foreach (ChatResponseUpdate actualizacion in (await GetResponseAsync(messages, options, cancellationToken)).ToChatResponseUpdates())
        {
            yield return actualizacion;
        }
    }

    private static string Clasificar(string texto)
    {
        string t = texto.ToLowerInvariant();
        return t.Contains("roto") || t.Contains("no funciona") || t.Contains("tarde") ? "negativo"
            : t.Contains("genial") || t.Contains("encanta") || t.Contains("perfecto") ? "positivo"
            : "neutro";
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceType == typeof(ChatClientMetadata) ? new ChatClientMetadata("simulado", null, nombre)
        : serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() { }
}
