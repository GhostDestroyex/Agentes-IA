# 03 · Microsoft.Extensions.AI a fondo

> **Nivel:** Básico · **Requisitos previos:** [01](01-introduccion-ecosistema.md), [02](02-entorno.md)
> **Última verificación:** 2026-12-15 · **.NET:** 10 · **Paquetes:** Microsoft.Extensions.AI 11.1.0, Microsoft.Extensions.AI.OpenAI 11.1.0
> **Estado de las APIs:** GA, salvo las marcadas como experimentales (`MEAI001`) · **Labs:** [`03-proveedores`](../labs/03-proveedores), [`03-middleware`](../labs/03-middleware)

## Qué vas a aprender

- Cómo usar `IChatClient`: mensajes, respuestas, *streaming* y conversación.
- Cómo pedir al modelo un objeto de C# en lugar de texto.
- Cómo enviar imágenes y otros ficheros.
- Qué son los *embeddings* y cómo generarlos.
- Cómo construir un **pipeline de middleware**: caché, trazas, registro y capas propias.
- Cómo registrar clientes en inyección de dependencias y combinar varios proveedores.
- Qué diferencias entre proveedores no oculta la abstracción.

Todo lo de este documento se aplica también a los agentes de Microsoft Agent Framework, porque **un agente se construye sobre un `IChatClient`**.

---

## 1. Por qué una abstracción

Cada proveedor tiene su SDK, con sus propios tipos y nombres. Si tu código usa directamente el SDK de uno, cambiar de proveedor obliga a reescribirlo.

**Microsoft.Extensions.AI** (MEAI) define interfaces comunes. Cada proveedor publica una implementación, y tu código solo conoce la interfaz:

```mermaid
flowchart LR
    APP[Tu código] --> I["IChatClient"]
    I --> O[OpenAI / Azure]
    I --> A[Anthropic]
    I --> G[Google]
    I --> L[Ollama / local]
```

Es el mismo enfoque que `ILogger` para el registro o `IDistributedCache` para la caché.

### Paquetes

| Paquete | Contenido | Quién lo usa |
|---|---|---|
| `Microsoft.Extensions.AI.Abstractions` | Las interfaces y los tipos: `IChatClient`, `ChatMessage`, `AITool`… | Los proveedores y las librerías |
| `Microsoft.Extensions.AI` | Middleware, inyección de dependencias, salida estructurada… | Tu aplicación |
| Implementación del proveedor | Por ejemplo, `Microsoft.Extensions.AI.OpenAI`, `Anthropic` o `Google.GenAI` | Tu aplicación, en el punto donde se crea el cliente |

La tabla de proveedores y sus paquetes está en el [documento 01](01-introduccion-ecosistema.md#4-proveedores-de-modelos), y la forma de crear cada cliente en [`FabricaChatClient`](../labs/shared/Labs.Shared/FabricaChatClient.cs).

---

## 2. `IChatClient`: mensajes y respuestas

`IChatClient` tiene dos métodos principales:

- `GetResponseAsync`: envía mensajes y espera la respuesta completa.
- `GetStreamingResponseAsync`: envía mensajes y recibe la respuesta a trozos según se genera.

### Mensajes y roles

Una conversación es una lista de `ChatMessage`. Cada mensaje tiene un **rol**:

| Rol | Quién habla | Uso |
|---|---|---|
| `ChatRole.System` | Las instrucciones de la aplicación | Papel, reglas y límites del asistente |
| `ChatRole.User` | La persona | Sus preguntas y peticiones |
| `ChatRole.Assistant` | El modelo | Sus respuestas, incluidas las peticiones de usar herramientas |
| `ChatRole.Tool` | El resultado de una herramienta | Lo que devuelve una función ejecutada por tu código |

```csharp
List<ChatMessage> mensajes =
[
    new(ChatRole.System, "Eres el asistente de una tienda online. Responde de forma breve."),
    new(ChatRole.User, "¿Puedo devolver un producto abierto?"),
];

ChatResponse respuesta = await chatClient.GetResponseAsync(mensajes);

Console.WriteLine(respuesta.Text);              // texto de la respuesta
Console.WriteLine(respuesta.FinishReason);      // Stop, Length, ToolCalls, ContentFilter…
Console.WriteLine(respuesta.Usage?.TotalTokenCount);
mensajes.AddMessages(respuesta);                // para el siguiente turno
```

### Qué contiene un mensaje

Un `ChatMessage` no es solo texto. Su propiedad `Contents` es una lista de `AIContent`, y cada elemento puede ser de un tipo distinto:

| Tipo | Qué representa |
|---|---|
| `TextContent` | Texto |
| `DataContent` | Datos binarios con su tipo MIME: imágenes, audio, PDF… |
| `UriContent` | Un fichero referenciado por URL |
| `FunctionCallContent` | El modelo pide ejecutar una herramienta |
| `FunctionResultContent` | El resultado de esa herramienta |
| `ToolApprovalRequestContent` | Una herramienta necesita aprobación humana (documento 04) |
| `TextReasoningContent` | Razonamiento del modelo, en los modelos que lo exponen |
| `UsageContent` | Uso de tokens, sobre todo en *streaming* |
| `ErrorContent` | Un error notificado por el proveedor |

`respuesta.Text` es un atajo que une todos los `TextContent`. Para todo lo demás, recorre `respuesta.Messages`.

### La respuesta

| Propiedad de `ChatResponse` | Qué contiene |
|---|---|
| `Text` | El texto de la respuesta |
| `Messages` | Todos los mensajes generados (puede haber varios si se usaron herramientas) |
| `FinishReason` | Por qué terminó: `Stop` (normal), `Length` (se alcanzó el límite de tokens), `ToolCalls`, `ContentFilter` |
| `Usage` | Tokens de entrada, de salida, en caché y de razonamiento |
| `ModelId` | El modelo que respondió realmente |
| `ConversationId` | Identificador de la conversación, si el servicio la guarda (sección 3) |
| `RawRepresentation` | La respuesta original del SDK del proveedor |

> [!TIP]
> Comprueba `FinishReason`. Si es `Length`, la respuesta está **cortada** porque se alcanzó `MaxOutputTokens`, aunque el texto parezca completo.

---

## 3. La conversación la mantienes tú

Los modelos **no recuerdan nada** entre llamadas. Para que entiendan «¿y cuánto tardan?», hay que enviarles el historial completo en cada petición:

```csharp
historial.Add(new(ChatRole.User, "¿Hacéis envíos a Canarias?"));
ChatResponse turno1 = await chatClient.GetResponseAsync(historial);
historial.AddMessages(turno1);

historial.Add(new(ChatRole.User, "¿Y cuánto tardan?"));
ChatResponse turno2 = await chatClient.GetResponseAsync(historial);
```

Esto tiene consecuencias:

- **Cada turno cuesta más que el anterior**, porque se reenvía todo el historial.
- **El historial crece sin límite** si no haces nada. El documento 06 explica cómo compactarlo.
- **Tú decides qué se guarda y dónde**: en memoria, en una base de datos o en una caché.

Algunos servicios, como la API Responses de OpenAI, pueden **guardar la conversación por ti**. En ese caso la respuesta trae un `ConversationId`, y en la siguiente llamada envías solo el mensaje nuevo con `ChatOptions.ConversationId`. Es cómodo, pero el historial queda en el servicio del proveedor y no todos lo ofrecen.

Agent Framework gestiona todo esto con las **sesiones** (documento 05).

---

## 4. *Streaming*

En una interfaz de chat, esperar la respuesta completa da sensación de lentitud. Con *streaming*, el texto aparece según se genera:

```csharp
List<ChatResponseUpdate> trozos = [];
await foreach (ChatResponseUpdate trozo in chatClient.GetStreamingResponseAsync(mensajes))
{
    Console.Write(trozo.Text);
    trozos.Add(trozo);
}

// Al terminar, se reconstruye la respuesta completa para guardarla en el historial.
ChatResponse completa = trozos.ToChatResponse();
mensajes.AddMessages(completa);
```

Usa *streaming* cuando una persona espera la respuesta. Para procesos internos (clasificar, extraer datos), `GetResponseAsync` es más sencillo.

---

## 5. Opciones de la petición

`ChatOptions` controla cada llamada. Las propiedades más usadas:

| Propiedad | Para qué |
|---|---|
| `Instructions` | Instrucciones adicionales, equivalentes a un mensaje de sistema |
| `Temperature` | Variabilidad de las respuestas: baja para tareas precisas, alta para tareas creativas |
| `MaxOutputTokens` | Límite de tokens de la respuesta (controla coste y longitud) |
| `ModelId` | Cambiar de modelo solo en esta llamada |
| `ResponseFormat` | Pedir texto, JSON o JSON con un esquema concreto |
| `Tools`, `ToolMode`, `AllowMultipleToolCalls` | Herramientas y cómo usarlas (documento 04) |
| `Reasoning` | Esfuerzo de razonamiento, en los modelos que lo admiten |
| `StopSequences`, `Seed`, `TopP`, `TopK` | Ajustes finos de generación, si el proveedor los admite |
| `ConversationId` | Continuar una conversación guardada por el servicio |
| `AdditionalProperties`, `RawRepresentationFactory` | Opciones específicas de un proveedor |

```csharp
var opciones = new ChatOptions
{
    Instructions = "Responde siempre en español y en menos de 50 palabras.",
    Temperature = 0.2f,          // más bajo = respuestas más estables
    MaxOutputTokens = 300,       // límite de tokens de la respuesta
    ModelId = "otro-modelo",     // cambia el modelo solo para esta llamada
};

ChatResponse respuesta = await chatClient.GetResponseAsync("¿Qué es un agente?", opciones);
```

Si un proveedor no admite una opción, normalmente la **ignora sin avisar**. Comprueba el comportamiento con cada proveedor que vayas a usar.

---

## 6. Salida estructurada: objetos en lugar de texto

Muchas veces no quieres texto, sino **datos**: clasificar un correo, extraer campos de una factura, decidir una categoría. `GetResponseAsync<T>` pide al modelo que responda con un JSON que encaje con el tipo `T` y lo convierte en un objeto:

```csharp
ChatResponse<Incidencia> extraida = await chatClient.GetResponseAsync<Incidencia>(
    $"Extrae los datos de la incidencia de este correo:\n{correo}");

if (extraida.TryGetResult(out Incidencia? incidencia))
{
    Console.WriteLine($"Pedido: {incidencia.NumeroPedido} · Tipo: {incidencia.Tipo}");
}

internal sealed record Incidencia(
    [property: Description("Número del pedido mencionado")] string NumeroPedido,
    [property: Description("Tipo de incidencia")] TipoIncidencia Tipo,
    [property: Description("Qué pide el cliente que hagamos")] string SolucionSolicitada);

internal enum TipoIncidencia { ProductoDefectuoso, Retraso, ProductoEquivocado, Otro }
```

Buenas prácticas:

- **Describe cada propiedad** con `[Description]`. El modelo lee esas descripciones.
- **Usa `enum`** para valores cerrados: el esquema solo admite esos valores y, si el modelo devuelve otro, la conversión falla.
- **Usa `TryGetResult`** en lugar de `Result` si el fallo es posible: `Result` lanza una excepción si el JSON no es válido.
- **Valida el objeto** como validarías la entrada de un formulario. Que el JSON sea válido no significa que los datos sean correctos.

Si el proveedor o el modelo no admite esquemas JSON, el esquema se puede enviar dentro de las instrucciones:

```csharp
// Para proveedores o modelos que no admiten un esquema JSON nativo:
// el esquema se añade a las instrucciones en lugar de enviarse como formato de respuesta.
ChatResponse<Valoracion> r = await chatClient.GetResponseAsync<Valoracion>(
    "Valora del 1 al 5 esta reseña: «Llegó tarde pero funciona perfecto».",
    useJsonSchemaResponseFormat: false);
```

---

## 7. Imágenes y otros ficheros

Los modelos multimodales aceptan imágenes, audio o documentos dentro del mensaje, como `DataContent`:

```csharp
DataContent foto = await DataContent.LoadFromAsync("ticket.jpg", "image/jpeg");

var mensaje = new ChatMessage(ChatRole.User,
[
    new TextContent("¿Qué productos y qué importe total aparecen en este ticket?"),
    foto,
]);

ChatResponse respuesta = await chatClient.GetResponseAsync(mensaje);
```

Para ficheros accesibles por URL, usa `UriContent`. Qué tipos admite cada modelo (imagen, audio, PDF) y con qué tamaño máximo depende del proveedor.

---

## 8. *Embeddings*

Un ***embedding*** es una lista de números (un vector) que representa el **significado** de un texto. Dos textos con significado parecido producen vectores cercanos, aunque no compartan palabras. Es la base de la búsqueda semántica y del RAG (documento 07).

MEAI define `IEmbeddingGenerator<TInput, TEmbedding>`:

```csharp
IEmbeddingGenerator<string, Embedding<float>> generador =
    new OpenAIClient(Environment.GetEnvironmentVariable("OPENAI_API_KEY"))
        .GetEmbeddingClient("nombre-del-modelo-de-embeddings")
        .AsIEmbeddingGenerator();

ReadOnlyMemory<float> pregunta = await generador.GenerateVectorAsync("¿Cuánto tarda un envío?");
ReadOnlyMemory<float> politica = await generador.GenerateVectorAsync("Los pedidos llegan en 24-48 horas laborables.");

float similitud = TensorPrimitives.CosineSimilarity(pregunta.Span, politica.Span);
Console.WriteLine($"Similitud: {similitud:0.00}");   // cercano a 1 = significado parecido
```

`TensorPrimitives` está en el paquete `System.Numerics.Tensors`.

No todos los proveedores generan *embeddings*. OpenAI, Azure OpenAI, Google y Ollama sí; **Anthropic no**. Puedes usar un proveedor para el chat y otro para los *embeddings*.

> [!IMPORTANT]
> Los vectores de modelos distintos **no son comparables**. Si cambias de modelo de *embeddings*, hay que volver a calcular todos los vectores guardados.

---

## 9. El pipeline de middleware

Es la parte más potente de MEAI. Igual que en ASP.NET Core, puedes envolver el cliente en **capas** que añaden comportamiento sin tocar el resto del código:

```mermaid
flowchart LR
    APP[Tu código] --> C[Caché] --> M[Medición propia] --> T[OpenTelemetry] --> L[Registro] --> P[Proveedor]
```

Se construye con `AsBuilder()` (o con `AddChatClient` en inyección de dependencias) y cada `Use…` añade una capa:

```csharp
servicios.AddChatClient(_ => ConfiguracionLabs.CrearChatClient(args))
    .UseDistributedCache()                       // 1. Si la petición ya se hizo, responde desde la caché
    .Use(MedirTiempo, MedirTiempoStreaming)      // 2. Middleware propio: mide cada llamada real
    .UseOpenTelemetry(sourceName: FuenteTrazas)  // 3. Una traza por llamada al modelo
    .UseLogging();                               // 4. Registro de peticiones y respuestas
```

**El orden importa:** la primera capa añadida es la más externa. En el ejemplo, una respuesta que sale de la caché no llega a las capas de medición, trazas ni registro. Si la caché fuera la última, se registraría y mediría también lo que no llega al modelo.

### Middleware incluido

| Método | Qué hace | Estado |
|---|---|---|
| `UseFunctionInvocation()` | Ejecuta las herramientas que pide el modelo (documento 04) | GA |
| `UseDistributedCache()` | Guarda respuestas en un `IDistributedCache` (memoria, Redis…) y las reutiliza si la petición es idéntica | GA |
| `UseOpenTelemetry()` | Emite trazas y métricas con las convenciones de IA generativa de OpenTelemetry (documento 15) | GA |
| `UseLogging()` | Registra peticiones y respuestas en `ILogger` | GA |
| `ConfigureOptions()` | Aplica opciones por defecto a todas las llamadas | GA |
| `UseChatReducer()` | Recorta o resume el historial antes de enviarlo (documento 06) | Experimental (`MEAI001`) |

> [!CAUTION]
> `UseLogging()` y `UseOpenTelemetry()` pueden registrar **el contenido de los mensajes**, que incluye datos de los clientes. Revisa qué se registra y a dónde va antes de activarlo en producción.

### Middleware propio

Hay dos formas de escribirlo.

**Con funciones**, para lógica sencilla. Así es la medición del [lab `03-middleware`](../labs/03-middleware/Program.cs):

```csharp
static async Task<ChatResponse> MedirTiempo(
    IEnumerable<ChatMessage> mensajes, ChatOptions? opciones, IChatClient siguiente, CancellationToken ct)
{
    var reloj = System.Diagnostics.Stopwatch.StartNew();
    ChatResponse respuesta = await siguiente.GetResponseAsync(mensajes, opciones, ct);
    Console.WriteLine($"[medición] {reloj.ElapsedMilliseconds} ms · {respuesta.Usage?.TotalTokenCount ?? 0} tokens");
    return respuesta;
}
```

**Heredando de `DelegatingChatClient`**, para algo reutilizable o con estado:

```csharp
/// <summary>Middleware propio: bloquea las peticiones que superan un tamaño máximo.</summary>
public sealed class LimiteTamanoChatClient(IChatClient inner, int maxCaracteres) : DelegatingChatClient(inner)
{
    public override Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        Comprobar(messages);
        return base.GetResponseAsync(messages, options, cancellationToken);
    }

    public override IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        Comprobar(messages);
        return base.GetStreamingResponseAsync(messages, options, cancellationToken);
    }

    private void Comprobar(IEnumerable<ChatMessage> messages)
    {
        int total = messages.Sum(m => m.Text.Length);
        if (total > maxCaracteres)
        {
            throw new InvalidOperationException($"La petición tiene {total} caracteres; el máximo es {maxCaracteres}.");
        }
    }
}

// Se añade al pipeline con Use:
//   chatClient.AsBuilder().Use(inner => new LimiteTamanoChatClient(inner, 20_000)).Build();
```

Ideas de middleware útil: límites de coste por usuario, filtrado de datos personales antes de enviarlos, reintentos con espera, o selección de modelo según la petición.

---

## 10. Inyección de dependencias

En una aplicación ASP.NET Core o en un servicio, registra el cliente en el contenedor:

```csharp
var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddDistributedMemoryCache();
builder.Services.AddChatClient(sp => CrearClienteDelProveedor(builder.Configuration))
    .UseDistributedCache()
    .UseOpenTelemetry()
    .UseLogging();

// Un segundo cliente, por ejemplo un modelo pequeño y barato para tareas sencillas.
builder.Services.AddKeyedChatClient("rapido", sp => CrearClienteRapido(builder.Configuration));
```

- `AddChatClient` registra un `IChatClient`. El middleware toma sus dependencias (`ILoggerFactory`, `IDistributedCache`…) del contenedor.
- `AddKeyedChatClient` registra clientes con nombre. Se inyectan con `[FromKeyedServices("rapido")] IChatClient chat`.
- `AddEmbeddingGenerator` hace lo mismo para *embeddings*.

Usar **varios modelos** es habitual: uno grande para razonar y uno pequeño y barato para clasificar o resumir (documento 18).

---

## 11. Varios proveedores: respaldo automático

MEAI incluye clientes que reparten peticiones entre varios `IChatClient`. El más útil es `OrderedFailoverChatClient`: si el primero falla, prueba con el siguiente.

```csharp
#pragma warning disable MEAI001 // API experimental
IChatClient conRespaldo = new OrderedFailoverChatClient([principal, alternativo], leaveOpen: false);
#pragma warning restore MEAI001
```

También existe `SemanticRoutingChatClient`, que elige el cliente según el contenido de la petición. Ambos son **experimentales** (`MEAI001`): su API puede cambiar.

> [!NOTE]
> Un respaldo entre proveedores distintos cambia el **comportamiento** del asistente, no solo su disponibilidad. Prueba el asistente con el modelo de respaldo antes de confiar en él.

---

## 12. Lo que la abstracción no oculta

`IChatClient` unifica la forma de llamar, pero **cada modelo y cada proveedor se comportan distinto**:

| Aspecto | Qué varía |
|---|---|
| **Uso de herramientas** | Cómo de bien elige la herramienta y rellena los parámetros cada modelo |
| **Herramientas alojadas** | Búsqueda web, intérprete de código o MCP alojado solo existen en algunos proveedores (documento 04) |
| **Salida estructurada** | Algunos garantizan el esquema JSON; otros solo lo intentan |
| ***Prompt caching*** | Unos lo aplican solos y otros necesitan marcar qué partes se guardan en caché; afecta mucho al coste (documento 18) |
| **Opciones** | Algunas opciones de `ChatOptions` se ignoran en ciertos proveedores |
| **Límites** | Tamaño de contexto, tokens por minuto, tamaño de ficheros |
| **Uso de tokens** | No todos informan de los mismos datos en `Usage` |

Cuando necesites algo que la abstracción no cubre, puedes llegar al SDK del proveedor:

```csharp
// Acceder al cliente subyacente del SDK del proveedor, si hace falta algo que la abstracción no cubre.
OpenAI.Chat.ChatClient? clienteOpenAI = chatClient.GetService<OpenAI.Chat.ChatClient>();

// Metadatos del proveedor y del modelo.
ChatClientMetadata? metadatos = chatClient.GetService<ChatClientMetadata>();
Console.WriteLine($"{metadatos?.ProviderName} · {metadatos?.DefaultModelId}");
```

Úsalo con moderación: cada uso ata ese trozo de código a un proveedor concreto.

---

## 13. Labs

| Lab | Qué verás |
|---|---|
| [`03-proveedores`](../labs/03-proveedores) | Respuesta completa, *streaming*, conversación y salida estructurada. Ejecútalo con dos proveedores y compara |
| [`03-middleware`](../labs/03-middleware) | Pipeline con caché, medición propia, trazas en consola y registro. Fíjate en que la segunda llamada no genera traza |

Prueba a cambiar el orden de las capas en `03-middleware` y observa qué cambia.

> **Verificación de los labs:** `03-proveedores` y `03-middleware` compilan con las versiones indicadas, y los fragmentos de este documento se compilaron aparte. No se probaron con modelos reales.

---

## Resumen

- `IChatClient` es la interfaz común para hablar con cualquier modelo. El código solo depende de ella; el proveedor se elige en un único punto.
- Los modelos **no recuerdan**: cada llamada lleva el historial completo, salvo que el servicio guarde la conversación.
- `GetResponseAsync<T>` convierte la respuesta en un objeto de C#; describe las propiedades y valida el resultado.
- Los *embeddings* representan significado y son la base del RAG. Vectores de modelos distintos no son comparables.
- El **pipeline de middleware** añade caché, trazas, registro y lógica propia. El orden de las capas importa.
- La abstracción unifica la forma de llamar, no el comportamiento: **prueba con cada proveedor**.

**Anterior:** [02 · Preparación del entorno](02-entorno.md) · **Siguiente:** [04 · Herramientas](04-herramientas.md)

## Para saber más

- [Microsoft.Extensions.AI (Microsoft Learn)](https://learn.microsoft.com/dotnet/ai/microsoft-extensions-ai)
- [Referencia de la API de Microsoft.Extensions.AI](https://learn.microsoft.com/dotnet/api/microsoft.extensions.ai)
- [Código fuente de Microsoft.Extensions.AI (repositorio dotnet/extensions)](https://github.com/dotnet/extensions/tree/main/src/Libraries)
