using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;

namespace Labs.Shared.Tienda;

/// <summary>
/// Modelo simulado de la tienda para ejecutar los labs sin claves ni coste: llama a las herramientas de pedidos
/// (<c>consultar_pedido</c>, con o sin prefijo de plugin, si el mensaje tiene un número de 4 cifras, <c>listar_mis_pedidos</c> si habla de «pedidos»)
/// con reglas fijas, tarda un poco y devuelve un uso de tokens aproximado (un token cada cuatro caracteres).
/// No razona: sirve para ver la telemetría, probar evaluaciones o demostrar ataques, no para juzgar respuestas.
/// </summary>
public sealed partial class ModeloSimuladoTienda : IChatClient
{
    public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        List<ChatMessage> mensajes = messages.ToList();
        await Task.Delay(Random.Shared.Next(150, 400), cancellationToken);

        ChatMessage ultimo = mensajes[^1];
        AIContent contenido = ultimo.Contents.OfType<FunctionResultContent>().FirstOrDefault() is { } resultado
            ? new TextContent($"Esto es lo que he encontrado: {resultado.Result}")
            : Numero().Match(ultimo.Text) is { Success: true } numero
                ? Llamada(Nombre(options, "consultar_pedido"), new() { ["numeroPedido"] = numero.Value })
                : ultimo.Text.Contains("pedidos", StringComparison.OrdinalIgnoreCase)
                    ? Llamada(Nombre(options, "listar_mis_pedidos"), [])
                    : new TextContent("¿En qué puedo ayudarte?");

        int entrada = mensajes.Sum(m => m.Text.Length + 20) / 4 + 150;
        return new ChatResponse(new ChatMessage(ChatRole.Assistant, [contenido]))
        {
            ModelId = "modelo-simulado",
            Usage = new UsageDetails { InputTokenCount = entrada, OutputTokenCount = 40, TotalTokenCount = entrada + 40 },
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

    // Usa el nombre de la herramienta tal como llega en las opciones: las funciones de un plugin de Semantic Kernel
    // se publican con el prefijo del plugin (por ejemplo, Pedidos_consultar_pedido).
    private static string Nombre(ChatOptions? opciones, string herramienta) =>
        opciones?.Tools?.FirstOrDefault(t => t.Name == herramienta || t.Name.EndsWith($"_{herramienta}", StringComparison.Ordinal))?.Name
        ?? herramienta;

    private static FunctionCallContent Llamada(string nombre, Dictionary<string, object?> argumentos) =>
        new($"llamada-{Guid.NewGuid():N}", nombre, argumentos);

    [GeneratedRegex(@"\b\d{4}\b")]
    private static partial Regex Numero();

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceType == typeof(ChatClientMetadata) ? new ChatClientMetadata("simulado", null, "modelo-simulado")
        : serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() { }
}
