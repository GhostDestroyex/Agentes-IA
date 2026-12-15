// Lab 03 · Middleware
// Construye un pipeline alrededor del IChatClient: caché, registro, trazas y un middleware propio,
// registrado con inyección de dependencias como en una aplicación real.
// Ejecuta:  dotnet run

using Labs.Shared;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenTelemetry;
using OpenTelemetry.Trace;

const string FuenteTrazas = "Labs.Middleware";

// Trazas de OpenTelemetry a la consola (en producción irían a Aspire, Application Insights…)
using TracerProvider trazas = Sdk.CreateTracerProviderBuilder()
    .AddSource(FuenteTrazas)
    .AddConsoleExporter()
    .Build();

var servicios = new ServiceCollection();
servicios.AddLogging(l => l.AddConsole().SetMinimumLevel(LogLevel.Debug));
servicios.AddSingleton<IDistributedCache>(
    new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())));

// El cliente del proveedor (el más interno) y las capas que lo envuelven.
// Orden: la primera capa añadida es la más externa.
servicios.AddChatClient(_ => ConfiguracionLabs.CrearChatClient(args))
    .UseDistributedCache()                       // 1. Si la petición ya se hizo, responde desde la caché
    .Use(MedirTiempo, MedirTiempoStreaming)      // 2. Middleware propio: mide cada llamada real
    .UseOpenTelemetry(sourceName: FuenteTrazas)  // 3. Una traza por llamada al modelo
    .UseLogging();                               // 4. Registro de peticiones y respuestas

await using ServiceProvider proveedor = servicios.BuildServiceProvider();
IChatClient chat = proveedor.GetRequiredService<IChatClient>();

const string pregunta = "¿Cuál es el plazo habitual para devolver un producto comprado online en la UE?";

Console.WriteLine("── Primera llamada: va al modelo ──");
Console.WriteLine((await chat.GetResponseAsync(pregunta)).Text);

Console.WriteLine("\n── Segunda llamada idéntica: sale de la caché (no hay traza ni medición nueva) ──");
Console.WriteLine((await chat.GetResponseAsync(pregunta)).Text);

// ── Middleware propio ──────────────────────────────────────────────────────
// Use(getResponse, getStreamingResponse) crea una capa a partir de dos funciones.
// Para algo más elaborado, hereda de DelegatingChatClient.

static async Task<ChatResponse> MedirTiempo(
    IEnumerable<ChatMessage> mensajes, ChatOptions? opciones, IChatClient siguiente, CancellationToken ct)
{
    var reloj = System.Diagnostics.Stopwatch.StartNew();
    ChatResponse respuesta = await siguiente.GetResponseAsync(mensajes, opciones, ct);
    Console.WriteLine($"[medición] {reloj.ElapsedMilliseconds} ms · {respuesta.Usage?.TotalTokenCount ?? 0} tokens");
    return respuesta;
}

static async IAsyncEnumerable<ChatResponseUpdate> MedirTiempoStreaming(
    IEnumerable<ChatMessage> mensajes, ChatOptions? opciones, IChatClient siguiente,
    [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
{
    var reloj = System.Diagnostics.Stopwatch.StartNew();
    await foreach (ChatResponseUpdate trozo in siguiente.GetStreamingResponseAsync(mensajes, opciones, ct))
    {
        yield return trozo;
    }
    Console.WriteLine($"\n[medición] {reloj.ElapsedMilliseconds} ms (streaming)");
}
