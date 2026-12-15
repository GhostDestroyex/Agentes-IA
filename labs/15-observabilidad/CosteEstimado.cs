using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace Lab15.Observabilidad;

/// <summary>
/// Middleware que estima el coste de cada llamada al modelo a partir de los tokens y de una tabla de precios.
/// Registra la métrica <c>casakilovatio.llm.coste</c> y añade el coste a la traza de la llamada en curso.
/// Las convenciones GenAI no definen el coste: es una métrica propia, con un prefijo propio.
/// </summary>
public sealed class CosteEstimado(IChatClient interno, Meter medidor, decimal precioEntradaPorMillon, decimal precioSalidaPorMillon)
    : DelegatingChatClient(interno)
{
    private readonly Counter<double> _coste = medidor.CreateCounter<double>(
        "casakilovatio.llm.coste", unit: "EUR", description: "Coste estimado de las llamadas al modelo");

    public decimal Total { get; private set; }

    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        ChatResponse respuesta = await base.GetResponseAsync(messages, options, cancellationToken);
        Registrar(respuesta.Usage, respuesta.ModelId ?? options?.ModelId);
        return respuesta;
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        UsageDetails? uso = null;
        string? modelo = null;
        await foreach (ChatResponseUpdate actualizacion in base.GetStreamingResponseAsync(messages, options, cancellationToken))
        {
            modelo ??= actualizacion.ModelId;
            foreach (UsageContent contenido in actualizacion.Contents.OfType<UsageContent>())
            {
                (uso ??= new UsageDetails()).Add(contenido.Details);
            }

            yield return actualizacion;
        }

        Registrar(uso, modelo ?? options?.ModelId);
    }

    private void Registrar(UsageDetails? uso, string? modelo)
    {
        if (uso is null)
        {
            return;
        }

        decimal coste = ((uso.InputTokenCount ?? 0) * precioEntradaPorMillon + (uso.OutputTokenCount ?? 0) * precioSalidaPorMillon) / 1_000_000m;
        Total += coste;
        _coste.Add((double)coste, new KeyValuePair<string, object?>("gen_ai.request.model", modelo ?? "desconocido"));

        // Activity.Current es la traza "chat" que crea UseOpenTelemetry, que envuelve a este middleware.
        Activity.Current?.SetTag("casakilovatio.coste_eur", (double)coste);
    }
}
