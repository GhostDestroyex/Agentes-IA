// Lab 04 · Herramientas alojadas por el proveedor
// La búsqueda web y el intérprete de código los ejecuta el PROVEEDOR, no tu aplicación.
// Solo funcionan con proveedores que los ofrecen. Este lab está pensado para OpenAI o Azure OpenAI
// con la API Responses (se activa automáticamente). Otros proveedores pueden ofrecer algunas, o
// ignorar la herramienta o dar un error: es justo lo que conviene comprobar.
// Ejecuta:  dotnet run

using Labs.Shared;
using Microsoft.Extensions.AI;

IChatClient chat = ConfiguracionLabs.CrearChatClient(args, o => o.UsarApiResponses = true);

// 1. Búsqueda web: el modelo busca en internet y cita las fuentes
Console.WriteLine("── 1. Búsqueda web ──");
ChatResponse conBusqueda = await chat.GetResponseAsync(
    "¿Cuál es la última versión estable del SDK de .NET? Indica la fuente.",
    new ChatOptions { Tools = [new HostedWebSearchTool()] });

Console.WriteLine(conBusqueda.Text);
MostrarActividad(conBusqueda);

// 2. Intérprete de código: el modelo escribe y ejecuta código en un entorno aislado del proveedor
Console.WriteLine("\n── 2. Intérprete de código ──");
ChatResponse conCodigo = await chat.GetResponseAsync(
    "Un cliente ha hecho pedidos de 23,40 €, 118,99 €, 7,05 € y 64,30 €. " +
    "Calcula la media y la desviación típica ejecutando código.",
    new ChatOptions { Tools = [new HostedCodeInterpreterTool()] });

Console.WriteLine(conCodigo.Text);
MostrarActividad(conCodigo);

// Muestra qué ha hecho el proveedor por su cuenta: búsquedas, código ejecutado y citas.
static void MostrarActividad(ChatResponse respuesta)
{
    foreach (AIContent contenido in respuesta.Messages.SelectMany(m => m.Contents))
    {
        switch (contenido)
        {
            case WebSearchToolCallContent busqueda:
                Console.WriteLine($"  [búsqueda] {string.Join(" | ", busqueda.Queries ?? [])}");
                break;
            case CodeInterpreterToolCallContent codigo:
                Console.WriteLine($"  [código ejecutado] {codigo.Inputs?.Count ?? 0} bloque(s)");
                break;
            case TextContent texto when texto.Annotations is { Count: > 0 }:
                foreach (CitationAnnotation cita in texto.Annotations.OfType<CitationAnnotation>())
                {
                    Console.WriteLine($"  [fuente] {cita.Title} {cita.Url}");
                }
                break;
        }
    }
}
