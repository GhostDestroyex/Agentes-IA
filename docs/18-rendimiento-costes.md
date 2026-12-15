# 18 · Rendimiento y costes

> **Nivel:** Intermedio · **Requisitos previos:** [03](03-microsoft-extensions-ai.md), [06](06-contexto-memoria.md), [15](15-observabilidad.md)
> **Última verificación:** 2026-12-15 · **.NET:** 10 · **Paquetes:** Microsoft.Extensions.AI 11.1.0, Microsoft.Agents.AI 1.29.0, Microsoft.Extensions.Caching.Hybrid 11.1.0, System.Threading.RateLimiting 11.0.1
> **Estado:** caché, opciones y límites de invocación **GA**; `OrderedFailoverChatClient` y `SemanticRoutingChatClient` **experimentales** (`MEAI001`) · **Lab:** [`18-rendimiento-costes`](../labs/18-rendimiento-costes)

## Qué vas a aprender

- De dónde salen el coste y la latencia de un agente, y por qué crecen sin que cambie el código.
- Cómo elegir el modelo según la tarea y cómo reducir lo que entra y lo que sale.
- Qué cachés hay (de respuestas, de datos de herramientas, de *embeddings* y de *prompts* del proveedor) y cuándo es seguro usar cada una.
- Cómo paralelizar sin agotar la cuota del proveedor.
- Cómo combinar tiempos máximos, reintentos y modelos de respaldo sin multiplicar el gasto.

---

## 1. De dónde salen el coste y la latencia

Un turno de un agente no es **una** llamada al modelo: es una llamada, más una por cada ronda de herramientas. Cada llamada envía **todo** el contexto otra vez:

```text
coste de un turno ≈ Σ llamadas ( tokens de entrada × precio de entrada + tokens de salida × precio de salida )

tokens de entrada = instrucciones + definiciones de herramientas + fragmentos de RAG + historial + resultados de herramientas
```

De ahí salen las cuatro causas habituales de que el gasto suba sin que nadie toque el código:

| Causa | Por qué crece | Dónde se controla |
|---|---|---|
| **Historial** | Cada turno añade mensajes que se reenvían en todos los siguientes | Compactación ([06](06-contexto-memoria.md)) |
| **Rondas de herramientas** | Cada ronda es una llamada más, con el contexto completo | Límites de invocación (sección 6), buenas descripciones ([04](04-herramientas.md)) |
| **Resultados de herramientas grandes** | Un JSON de 5.000 tokens se paga en cada llamada siguiente del turno | Devuelve solo lo necesario ([04](04-herramientas.md)) |
| **Salida y razonamiento** | Los tokens de salida cuestan varias veces más que los de entrada, y los de razonamiento se facturan como salida | `MaxOutputTokens`, esfuerzo de razonamiento (sección 3) |

La **latencia** sigue la misma lógica: cada ronda de herramientas es una llamada más en serie, y la salida se genera token a token. Por eso el *streaming* ([13](13-interfaces-usuario.md)) mejora mucho la experiencia: el cliente empieza a leer en cuanto llega el primer token, aunque el total tarde lo mismo.

### Medir antes de optimizar

Sin cifras, cualquier optimización es una suposición. `ChatResponse.Usage` informa de los tokens de cada llamada, y la telemetría del [documento 15](15-observabilidad.md) los agrega por turno, por herramienta y por modelo:

| Propiedad de `UsageDetails` | Qué indica |
|---|---|
| `InputTokenCount`, `OutputTokenCount` | Tokens de entrada y de salida |
| `CachedInputTokenCount` | Entrada servida desde la caché de *prompts* del proveedor (más barata) |
| `ReasoningTokenCount` | Tokens de razonamiento (se facturan como salida) |

El lab de este documento usa un `DelegatingChatClient` (`Contador`) que suma llamadas y tokens y estima el coste con los precios configurados: es la forma más simple de comparar dos variantes.

---

## 2. El modelo según la tarea

No todas las tareas necesitan el modelo más capaz. La diferencia de precio entre familias de modelos de un mismo proveedor suele ser de **un orden de magnitud o más**, y los pequeños también responden antes.

| Tarea | Modelo | Por qué |
|---|---|---|
| Clasificar, extraer datos, detectar el idioma o la intención | Pequeño | Tarea acotada; el formato de salida se valida en código |
| Resumir o compactar el historial ([06](06-contexto-memoria.md)) | Pequeño | Se ejecuta a menudo y no responde al cliente |
| Atender al cliente con herramientas | Medio o grande | Decide qué herramientas usar y con qué argumentos |
| Planificar, orquestar varios agentes (Magentic, [10](10-workflows-orquestacion.md)) | Grande, con razonamiento | Errores caros: una mala decisión arrastra el resto |
| Datos que no pueden salir de tu infraestructura | Local (Ollama, Foundry Local) | Privacidad; a cambio, operas tú el hardware |

La forma más fiable de elegir es **explícita en el código**: cada componente recibe el `IChatClient` que le corresponde. En el lab, el experimento 2 clasifica las mismas reseñas con el modelo grande y con el pequeño para compararlos. En una aplicación, cada componente recibe el suyo:

```csharp
AIAgent clasificador = modeloPequeno.AsAIAgent(instructions: InstruccionesClasificar);
AIAgent asistente = modeloGrande.AsAIAgent(instructions: InstruccionesAsistente, tools: herramientas);
```

Con un mismo proveedor, también puedes cambiar de modelo en una llamada concreta con `ChatOptions.ModelId`. MEAI incluye `SemanticRoutingChatClient`, que elige el cliente según el contenido de la petición, pero es experimental (`MEAI001`). Además, un enrutado automático equivocado es difícil de depurar.

**Antes de cambiar a un modelo más pequeño, evalúa.** Ejecuta tu conjunto de evaluación ([16](16-evaluacion-pruebas.md)) con los dos modelos y compara. Si las métricas se mantienen, el ahorro es real. Si bajan, el ahorro se paga con clientes mal atendidos.

---

## 3. Reducir lo que entra y lo que sale

| Qué | Cómo | Doc. |
|---|---|---|
| Historial | Ventana de turnos, resumen o compactación por herramientas | [06](06-contexto-memoria.md) |
| Fragmentos de RAG | Pocos y relevantes (`top` y un umbral de puntuación, como `maximo` y `puntuacionMinima` en el lab 07); mejor 3 buenos que 10 dudosos | [07](07-rag.md) |
| Herramientas | Solo las que el agente necesita en esa tarea; descripciones claras y breves | [04](04-herramientas.md) |
| Resultados de herramientas | Campos necesarios, no el objeto completo; listas paginadas | [04](04-herramientas.md) |
| Salida | Pedir brevedad en las instrucciones, salida estructurada para tareas de datos, y `MaxOutputTokens` como techo | Este |
| Razonamiento | `ChatOptions.Reasoning` con un esfuerzo bajo para tareas sencillas | Este |

```csharp
var opciones = new ChatOptions
{
    MaxOutputTokens = 500,                                            // techo de seguridad, no forma de resumir
    Reasoning = new ReasoningOptions { Effort = ReasoningEffort.Low }, // en los modelos que lo admiten
};
```

**`MaxOutputTokens` corta, no resume.** Si la respuesta necesita más tokens, llega a medias (y con herramientas, una llamada a función cortada no sirve). Úsalo como límite de seguridad contra respuestas desbocadas y pide la brevedad en las instrucciones. Como con cualquier opción, un proveedor que no admite `Reasoning` la ignora sin avisar ([03](03-microsoft-extensions-ai.md)).

---

## 4. Cachés

Hay cuatro cachés distintas, y cada una ahorra algo diferente:

| Caché | Qué guarda | Ahorra | Cuándo es segura |
|---|---|---|---|
| **De respuestas** (`UseDistributedCache`) | La respuesta completa del modelo a una petición idéntica | La llamada entera | Preguntas sin datos del cliente ni datos que cambian |
| **De datos de herramientas** (`HybridCache`) | El resultado de lo que consulta una herramienta (catálogo, políticas) | La consulta al sistema, no la llamada al modelo | Datos que toleran unos minutos de antigüedad |
| **De *embeddings*** (`UseDistributedCache` en el generador) | El vector de un texto | Volver a calcular *embeddings* del mismo texto | Siempre (el mismo texto y modelo dan el mismo vector) |
| **De *prompts* del proveedor** | El prefijo de la petición, en los servidores del proveedor | Parte del precio y de la latencia de la entrada | Siempre; depende de cómo ordenes el contexto |

### Caché de respuestas

`UseDistributedCache` ([03](03-microsoft-extensions-ai.md)) guarda la respuesta en un `IDistributedCache` (memoria, Redis…). La clave es un *hash* de **todos** los mensajes y las opciones: solo acierta si la petición es idéntica, incluidas las instrucciones.

```csharp
IChatClient modelo = clienteDelProveedor.AsBuilder()
    .UseDistributedCache(cache)   // la capa más externa: lo que resuelve la caché no llega al modelo
    .Build();
AIAgent preguntasFrecuentes = modelo.AsAIAgent(instructions: InstruccionesFaq);
```

En el lab, cuatro preguntas (tres iguales) hacen **2 llamadas** en lugar de 4. Úsala con cuidado:

- **Solo para respuestas que no dependen del cliente.** Si la petición incluye datos de un cliente, la respuesta en caché podría servirse a otro con la misma petición. En un asistente con herramientas por cliente, como el de Casa Kilovatio, no la pongas delante del agente.
- **En conversaciones, casi nunca acierta.** La clave incluye todo el historial: el segundo turno ya es distinto para cada conversación. Funciona en tareas sin historial (preguntas frecuentes, clasificación, extracción).
- **Caduca.** Si cambian las políticas o los precios, una respuesta guardada queda desactualizada. Configura la caducidad del `IDistributedCache` o añade una versión de la base de conocimiento a `CacheKeyAdditionalValues`.

### Caché de los datos de las herramientas

Muchas veces lo caro no es el modelo, sino lo que consultan las herramientas. `HybridCache` (memoria local más caché distribuida, con protección frente a consultas simultáneas a la misma clave) encaja bien dentro de una herramienta:

```csharp
// builder.Services.AddHybridCache();   (paquete Microsoft.Extensions.Caching.Hybrid)
public sealed class Catalogo(HybridCache cache)
{
    [Description("Busca un producto del catálogo por nombre y devuelve precio y disponibilidad.")]
    public async Task<string> BuscarProductoAsync(string nombre, CancellationToken ct = default) =>
        await cache.GetOrCreateAsync(
            $"producto:{nombre.Trim().ToLowerInvariant()}",
            async ct2 => await ConsultarCatalogoAsync(nombre, ct2),
            new HybridCacheEntryOptions { Expiration = TimeSpan.FromMinutes(10) },
            cancellationToken: ct);
}
```

La clave no lleva datos del cliente: el catálogo es el mismo para todos. Para datos de un cliente (sus pedidos), o no caches, o incluye su identificador en la clave y una caducidad corta.

### Caché de *prompts* del proveedor

Los grandes proveedores reutilizan el **prefijo** de una petición si coincide con el de una anterior reciente, y cobran menos por esos tokens. Unos lo hacen automáticamente y otros necesitan que marques qué parte cachear. Para aprovecharlo, **ordena el contexto de lo estable a lo variable**: instrucciones y herramientas primero, historial después, y lo que cambia en cada turno al final ([06](06-contexto-memoria.md), sección 7). Mide el efecto con `CachedInputTokenCount`.

> **Una decisión de diseño con coste.** Añadir los fragmentos de RAG a las **instrucciones** de cada llamada evita que se acumulen en el historial. A cambio, el prefijo cambia en cada pregunta y la caché de *prompts* aprovecha menos. Es un intercambio consciente: mide con tu proveedor cuál de las dos opciones sale más barata.

Las condiciones (tamaño mínimo, duración, cómo marcar) cambian por proveedor y por modelo: consulta [OpenAI](https://platform.openai.com/docs/guides/prompt-caching), [Anthropic](https://docs.claude.com/en/docs/build-with-claude/prompt-caching) o [Gemini](https://ai.google.dev/gemini-api/docs/caching). Las opciones específicas de un proveedor se pasan con `ChatOptions.RawRepresentationFactory` o `AdditionalProperties`.

---

## 5. Paralelismo con límite

Las tareas independientes (clasificar cien reseñas, evaluar un conjunto de casos) se pueden lanzar en paralelo. En el lab, doce clasificaciones pasan de 3,5 s una a una a 1,1 s con cuatro a la vez. El límite es la **cuota del proveedor**: peticiones y tokens por minuto. Si la superas, el proveedor responde 429, los SDK esperan y reintentan, y el paralelismo deja de ayudar.

Por eso el límite va **en el cliente del modelo**, no en cada bucle: así lo respetan todas las tareas del proceso que usen ese modelo.

```csharp
public sealed class LimiteConcurrencia(IChatClient interno, int maximo) : DelegatingChatClient(interno)
{
    private readonly ConcurrencyLimiter _limitador = new(new ConcurrencyLimiterOptions
    {
        PermitLimit = maximo,
        QueueLimit = 1_000,
        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
    });

    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        using RateLimitLease permiso = await _limitador.AcquireAsync(1, cancellationToken);
        if (!permiso.IsAcquired)
        {
            throw new InvalidOperationException("Demasiadas llamadas al modelo en espera.");
        }

        return await base.GetResponseAsync(messages, options, cancellationToken);
    }
}
```

`ConcurrencyLimiter` está en el paquete `System.Threading.RateLimiting` (incluido en ASP.NET Core; en una aplicación de consola hay que añadirlo). Si tu cuota es de tokens por minuto, `TokenBucketRateLimiter` limita por cantidad en lugar de por llamadas simultáneas. Con varias instancias, el límite de cada proceso no basta: reparte la cuota entre ellas o usa una puerta de entrada común ([14](14-hosting-despliegue.md)).

Dentro de un turno también hay paralelismo:

- **Varias herramientas a la vez.** Si el modelo pide varias llamadas en una respuesta (`ChatOptions.AllowMultipleToolCalls`), `FunctionInvokingChatClient.AllowConcurrentInvocation = true` las ejecuta en paralelo. Actívalo solo si tus herramientas lo admiten: dos cambios simultáneos sobre el mismo pedido no deberían ejecutarse a la vez.
- **Varios agentes a la vez.** El patrón concurrente de los workflows ([10](10-workflows-orquestacion.md)).

---

## 6. Tiempos máximos, reintentos y respaldo

Hay varias capas que pueden reintentar o cortar, y conviene saber cuál hace qué:

| Capa | Qué controla | Cómo |
|---|---|---|
| SDK del proveedor | Reintentos ante errores transitorios y 429, tiempo de red | En OpenAI y Azure OpenAI, `OpenAIClientOptions.RetryPolicy` (`ClientRetryPolicy`, 3 reintentos por defecto) y `NetworkTimeout` |
| Tu código | Tiempo máximo de una llamada o de un turno completo | `CancellationTokenSource.CancelAfter` |
| Respaldo | Otro modelo u otro proveedor si el principal falla o tarda | Un `DelegatingChatClient` propio, u `OrderedFailoverChatClient` (experimental) |
| Bucle del agente | Rondas de herramientas y errores seguidos por turno | `MaximumIterationsPerRequest`, `MaximumConsecutiveErrorsPerRequest` |

```csharp
var clienteOpenAI = new OpenAIClient(new ApiKeyCredential(clave), new OpenAIClientOptions
{
    RetryPolicy = new ClientRetryPolicy(maxRetries: 2),
    NetworkTimeout = TimeSpan.FromSeconds(60),
});

IChatClient modelo = clienteOpenAI.GetChatClient(nombreModelo).AsIChatClient()
    .AsBuilder()
    .UseFunctionInvocation(configure: f =>
    {
        f.MaximumIterationsPerRequest = 5;        // un turno no hace más de 5 rondas de herramientas
        f.MaximumConsecutiveErrorsPerRequest = 2; // ni insiste tras dos errores seguidos
    })
    .Build();
```

Tres reglas para no multiplicar el gasto:

- **Los reintentos se multiplican.** Tres reintentos en el SDK, tres en un manejador HTTP y tres en tu código son hasta 64 intentos por petición (4 × 4 × 4). Reintenta en **una** capa (normalmente el SDK) y no en las demás.
- **Una llamada cortada puede cobrarse.** Si cancelas por tiempo, el proveedor puede haber procesado ya la entrada (o parte de la salida). En el lab, las dos llamadas cortadas no informan de tokens. Eso no significa que no se cobren.
- **No repitas lo que tiene efectos.** Repetir una llamada al modelo es seguro. Repetir un **turno** que ya ejecutó una herramienta (cancelar un pedido) no lo es. El respaldo va en el cliente del modelo, por debajo de la invocación de funciones, no alrededor del turno.

El lab combina un tiempo máximo con un modelo de respaldo. El principal tarda 10 s en una de cada tres llamadas. Con un máximo de 2 s, esas llamadas pasan al modelo pequeño, y la respuesta más lenta se queda en unos 2,4 s en lugar de 10:

```csharp
public sealed class ConRespaldo(IChatClient principal, IChatClient respaldo, TimeSpan tiempoMaximo) : DelegatingChatClient(principal)
{
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        List<ChatMessage> mensajes = messages.ToList();
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limite.CancelAfter(tiempoMaximo);
        try
        {
            return await base.GetResponseAsync(mensajes, options, limite.Token);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested) // la cancelación de quien llama se propaga
        {
            return await respaldo.GetResponseAsync(mensajes, options, cancellationToken);
        }
    }
}
```

En producción, distingue los errores: una petición no válida (400) fallará igual con el respaldo, y un 429 quizá deba esperar lo que indique `Retry-After`. Y recuerda que el modelo de respaldo **se comporta distinto**: evalúalo también ([03](03-microsoft-extensions-ai.md), sección 11).

---

## 7. Límites de uso y trabajo diferido

- **Límite por cliente.** Cada mensaje cuesta tokens: limita los mensajes por cliente y minuto (por ejemplo, con `AddRateLimiter` de ASP.NET Core, una partición por cliente y la respuesta 429). Para un control fino, lleva la cuenta de tokens por cliente y día con los datos de `Usage` y rechaza al superar un presupuesto.
- **Límite global de gasto.** Configura alertas y límites de presupuesto en el proveedor y alertas de coste en tu telemetría ([15](15-observabilidad.md)). Un bucle o un abuso se detectan antes por el coste que por los errores.
- **Trabajo que puede esperar.** Las APIs por lotes de los proveedores ([OpenAI](https://platform.openai.com/docs/guides/batch), [Anthropic](https://docs.claude.com/en/docs/build-with-claude/batch-processing)) procesan grandes volúmenes en horas, con descuento sobre el precio normal. Encajan con evaluaciones, clasificaciones masivas o enriquecimiento de catálogos. No pasan por `IChatClient`: se usan con el SDK de cada proveedor.

---

## 8. Lab

El lab [`18-rendimiento-costes`](../labs/18-rendimiento-costes) mide cuatro experimentos con llamadas, tokens, coste estimado y tiempo:

```powershell
cd labs/18-rendimiento-costes
dotnet run -- --simulado
```

| Experimento | Qué compara |
|---|---|
| 1. Caché de respuestas | Cuatro preguntas frecuentes (tres iguales), sin y con `UseDistributedCache` |
| 2. Modelo según la tarea | Clasificar doce reseñas con el modelo grande y con el pequeño |
| 3. Paralelismo | Las mismas doce reseñas una a una y cuatro a la vez, con el límite en el cliente |
| 4. Respaldo | Seis preguntas con un principal que a veces tarda 10 s, con un máximo de 2 s y el pequeño como respaldo |

En modo simulado hay dos modelos ficticios (el pequeño unas 20 veces más barato y tres veces más rápido). Compara las **proporciones**, no los valores.

Ejercicios:

1. Ejecuta el lab simulado y explica por qué la caché hace dos llamadas y no una.
2. Configura tu modelo y un modelo pequeño del mismo proveedor (`Modelos:Pequeno`) con sus precios (`Precios:Grande:Entrada`, `Precios:Grande:Salida`, `Precios:Pequeno:Entrada`, `Precios:Pequeno:Salida`) y ejecuta sin `--simulado`. ¿Coinciden las clasificaciones de los dos modelos?
3. Sube el paralelismo del experimento 3 a 12 (cambia `new[] { 1, 4 }` por `new[] { 1, 12 }` en `Program.cs`) y ejecuta con tu modelo real. ¿Mejora el tiempo, o aparecen esperas por la cuota?
4. Baja `Respaldo:TiempoMaximoSegundos` hasta que el respaldo empiece a actuar con tu modelo. ¿Qué latencia tiene tu modelo en el percentil 95?

> **Verificación del lab:** ejecutado con los modelos simulados. Las cifras de este documento salen de esa ejecución. Los fragmentos de `HybridCache`, la caché de *embeddings*, `ReasoningOptions`, `ClientRetryPolicy` y los límites de `UseFunctionInvocation` se compilaron aparte, y la caché de `HybridCache` se ejecutó: dos consultas del mismo producto llegan una sola vez al catálogo. No se probó con modelos reales ni con la caché de *prompts* de un proveedor.

---

## Resumen

- El coste de un turno es la suma de sus llamadas, y cada llamada reenvía todo el contexto: historial, herramientas, fragmentos y resultados.
- Mide primero: `Usage` en cada respuesta y la telemetría del documento 15.
- Usa el modelo adecuado para cada tarea, elegido de forma explícita en el código, y evalúa antes de cambiar a uno más pequeño.
- Reduce lo que entra (historial, fragmentos, herramientas, resultados) y lo que sale (instrucciones de brevedad, salida estructurada, `MaxOutputTokens` como techo, esfuerzo de razonamiento).
- Cuatro cachés: de respuestas (solo sin datos del cliente), de datos de herramientas (`HybridCache`), de *embeddings* y de *prompts* del proveedor (ordena de lo estable a lo variable).
- Paraleliza con un límite en el cliente del modelo, acorde a la cuota del proveedor.
- Reintenta en una sola capa, pon tiempos máximos, limita las rondas de herramientas y no repitas turnos con efectos.

**Anterior:** [17 · Seguridad y gobernanza](17-seguridad-gobernanza.md) · **Siguiente:** [19 · Migración desde Semantic Kernel y AutoGen](19-migracion-semantic-kernel.md)

## Para saber más

- [Microsoft.Extensions.AI (Microsoft Learn)](https://learn.microsoft.com/dotnet/ai/microsoft-extensions-ai)
- [HybridCache en .NET](https://learn.microsoft.com/aspnet/core/performance/caching/hybrid)
- [Limitación de velocidad en ASP.NET Core](https://learn.microsoft.com/aspnet/core/performance/rate-limit)
- Caché de *prompts*: [OpenAI](https://platform.openai.com/docs/guides/prompt-caching) · [Anthropic](https://docs.claude.com/en/docs/build-with-claude/prompt-caching) · [Gemini](https://ai.google.dev/gemini-api/docs/caching)
- APIs por lotes: [OpenAI](https://platform.openai.com/docs/guides/batch) · [Anthropic](https://docs.claude.com/en/docs/build-with-claude/batch-processing)
