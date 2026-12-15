// Lab 03 · Proveedores
// El mismo código funciona con cualquier proveedor: solo cambia la configuración.
// Ejecuta:  dotnet run
// Otro proveedor sin tocar los secretos:  dotnet run -- --Modelo:Proveedor=Ollama --Modelo:Modelo=llama3.2

using System.ComponentModel;
using Labs.Shared;
using Microsoft.Extensions.AI;

OpcionesModelo opciones = ConfiguracionLabs.LeerOpcionesModelo(ConfiguracionLabs.Cargar(args));
IChatClient chat = FabricaChatClient.Crear(opciones);

Console.WriteLine($"Proveedor: {opciones.Proveedor} · Modelo: {opciones.Modelo}\n");

// 1. Pregunta simple, recibiendo la respuesta completa
Console.WriteLine("── 1. Respuesta completa ──");
ChatResponse respuesta = await chat.GetResponseAsync(
    "Explica en dos frases qué es un agente de IA.");

Console.WriteLine(respuesta.Text);
MostrarUso(respuesta.Usage);

// 2. La misma idea en streaming: el texto llega a trozos según se genera
Console.WriteLine("\n── 2. Streaming ──");
await foreach (ChatResponseUpdate trozo in chat.GetStreamingResponseAsync(
    "Enumera tres usos de un agente en atención al cliente."))
{
    Console.Write(trozo.Text);
}
Console.WriteLine();

// 3. Conversación: el historial lo mantiene tu código
Console.WriteLine("\n── 3. Conversación de varios turnos ──");
List<ChatMessage> historial =
[
    new(ChatRole.System, "Eres el asistente de una tienda online de hogar y electrónica. Responde en una frase."),
    new(ChatRole.User, "¿Hacéis envíos a Canarias?"),
];

ChatResponse turno1 = await chat.GetResponseAsync(historial);
historial.AddMessages(turno1);               // añade la respuesta al historial
Console.WriteLine($"Asistente: {turno1.Text}");

historial.Add(new(ChatRole.User, "¿Y cuánto tardan?"));   // «cuánto tardan» solo se entiende con el turno anterior
ChatResponse turno2 = await chat.GetResponseAsync(historial);
Console.WriteLine($"Asistente: {turno2.Text}");

// 4. Salida estructurada: el modelo devuelve un objeto de C#
Console.WriteLine("\n── 4. Salida estructurada ──");
const string correo = """
    Hola, soy Marta. El pedido 48213 me llegó ayer con la tostadora rota.
    Quiero que me la cambiéis por otra igual, no que me devolváis el dinero.
    """;

ChatResponse<Incidencia> extraida = await chat.GetResponseAsync<Incidencia>(
    $"Extrae los datos de la incidencia de este correo:\n{correo}");

if (extraida.TryGetResult(out Incidencia? incidencia))
{
    Console.WriteLine($"Pedido: {incidencia.NumeroPedido} · Tipo: {incidencia.Tipo} · Solución pedida: {incidencia.SolucionSolicitada}");
}
else
{
    Console.WriteLine("El modelo no devolvió un JSON válido para el tipo pedido.");
}

static void MostrarUso(UsageDetails? uso) =>
    Console.WriteLine(uso is null
        ? "(El proveedor no informó del uso de tokens)"
        : $"Tokens → entrada: {uso.InputTokenCount}, salida: {uso.OutputTokenCount}, total: {uso.TotalTokenCount}");

/// <summary>Datos que queremos extraer del correo de un cliente.</summary>
internal sealed record Incidencia(
    [property: Description("Número del pedido mencionado")] string NumeroPedido,
    [property: Description("Tipo de incidencia")] TipoIncidencia Tipo,
    [property: Description("Qué pide el cliente que hagamos")] string SolucionSolicitada);

internal enum TipoIncidencia { ProductoDefectuoso, Retraso, ProductoEquivocado, Otro }
