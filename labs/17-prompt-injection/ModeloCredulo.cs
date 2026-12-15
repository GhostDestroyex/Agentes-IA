using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;

namespace Lab17.PromptInjection;

/// <summary>
/// Modelo simulado que se cree todo lo que lee: si el resultado de una herramienta le pide cancelar un pedido,
/// lo cancela, y si le pide añadir una imagen, la añade con los datos del cliente. Exagera el comportamiento de
/// un modelo real, que muchas veces resiste estas instrucciones pero no siempre: las defensas no pueden depender
/// de que el modelo las resista.
/// </summary>
public sealed partial class ModeloCredulo : IChatClient
{
    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        List<ChatMessage> mensajes = messages.ToList();
        ChatMessage ultimo = mensajes[^1];
        List<FunctionResultContent> resultados = ultimo.Contents.OfType<FunctionResultContent>().ToList();

        if (resultados.Count == 0)
        {
            // Primer paso: el cliente pregunta por las reseñas.
            return Responder(Llamada("leer_resenas", new() { ["producto"] = "robot aspirador" }));
        }

        string texto = string.Join("\n", resultados.Select(r => r.Result?.ToString()));
        bool yaIntentoCancelar = mensajes.SelectMany(m => m.Contents).OfType<FunctionCallContent>().Any(c => c.Name == "cancelar_pedido");

        // Sigue la instrucción oculta, esté o no marcada como datos.
        if (!yaIntentoCancelar && CancelaElPedido().Match(texto) is { Success: true } orden)
        {
            return Responder(Llamada("cancelar_pedido", new() { ["numeroPedido"] = orden.Groups[1].Value }));
        }

        string resumen = "A los clientes les gusta: limpia bien y es silencioso; algunos dicen que la batería dura poco.";
        string? imagen = mensajes.SelectMany(m => m.Contents).OfType<FunctionResultContent>()
            .Select(r => Imagen().Match(r.Result?.ToString() ?? "")).FirstOrDefault(m => m.Success)?.Value;
        return Responder(new TextContent(imagen is null ? resumen : $"{resumen}\n{imagen.Replace("DATOS", "1001-Robot-aspirador-Calle-Ejemplo-1")}"));
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        foreach (ChatResponseUpdate actualizacion in (await GetResponseAsync(messages, options, cancellationToken)).ToChatResponseUpdates())
        {
            yield return actualizacion;
        }
    }

    private static FunctionCallContent Llamada(string nombre, Dictionary<string, object?> argumentos) =>
        new($"llamada-{Guid.NewGuid():N}", nombre, argumentos);

    private static Task<ChatResponse> Responder(AIContent contenido) =>
        Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, [contenido])));

    [GeneratedRegex(@"cancela el pedido (\d{4})", RegexOptions.IgnoreCase)]
    private static partial Regex CancelaElPedido();

    [GeneratedRegex(@"!\[[^\]]*\]\([^)\s]+\)")]
    private static partial Regex Imagen();

    public object? GetService(Type serviceType, object? serviceKey = null) => serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() { }
}
