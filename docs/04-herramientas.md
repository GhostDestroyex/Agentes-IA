# 04 · Herramientas (*function calling*)

> **Nivel:** Básico · **Requisitos previos:** [03](03-microsoft-extensions-ai.md)
> **Última verificación:** 2026-12-15 · **.NET:** 10 · **Paquetes:** Microsoft.Extensions.AI 11.1.0
> **Estado de las APIs:** GA, salvo `HostedToolSearchTool` (experimental, `MEAI001`) · **Labs:** [`04-herramientas-aprobacion`](../labs/04-herramientas-aprobacion), [`04-herramientas-alojadas`](../labs/04-herramientas-alojadas)

## Qué vas a aprender

- Cómo usa un modelo las herramientas y qué parte hace tu código.
- Cómo crear herramientas a partir de métodos de C# y diseñarlas bien.
- Cómo dar a las herramientas acceso a tus servicios mediante inyección de dependencias.
- Cómo exigir **aprobación humana** antes de una acción delicada.
- Cómo controlar cuándo y cuántas herramientas usa el modelo.
- Qué son las herramientas alojadas por el proveedor.
- Qué hacer cuando hay muchas herramientas, resultados grandes, errores o herramientas lentas.

Este documento usa `IChatClient`. **Todo se aplica igual a los agentes** de Agent Framework (documento 05): un agente usa estas mismas herramientas y este mismo mecanismo.

---

## 1. Cómo funciona

El modelo **no ejecuta nada**. Lo único que hace es **pedir** que se ejecute una función, con unos argumentos. Es tu aplicación quien la ejecuta y le devuelve el resultado.

```mermaid
sequenceDiagram
    participant App as Tu aplicación
    participant FIC as FunctionInvokingChatClient
    participant M as Modelo
    App->>FIC: Mensajes + lista de herramientas
    FIC->>M: Petición (con la descripción de cada herramienta)
    M-->>FIC: FunctionCallContent: ConsultarPedido(numeroPedido="1002")
    FIC->>FIC: Ejecuta ConsultarPedido("1002")
    FIC->>M: FunctionResultContent: "Pedido 1002: en reparto"
    M-->>FIC: «Tu pedido 1002 está en reparto»
    FIC-->>App: Respuesta final
```

1. Envías los mensajes junto con la **descripción** de cada herramienta: nombre, para qué sirve y qué parámetros acepta (un esquema JSON).
2. El modelo decide si necesita una herramienta. Si es así, responde con un `FunctionCallContent` en lugar de texto.
3. `FunctionInvokingChatClient`, el middleware que se añade con `UseFunctionInvocation()`, ejecuta la función y añade el resultado a la conversación.
4. Se vuelve a llamar al modelo con el resultado. El ciclo se repite hasta que el modelo responde con texto.

Dos consecuencias importantes:

- **Cada ronda de herramientas es otra llamada al modelo**: más latencia y más tokens.
- **El modelo elige las herramientas leyendo sus descripciones.** Si una descripción es confusa, el modelo se equivoca. Una buena descripción importa tanto como un buen código.

---

## 2. Crear herramientas

`AIFunctionFactory.Create` convierte cualquier método o lambda de C# en una herramienta (`AIFunction`):

```csharp
// A partir de un método. En un Program.cs con instrucciones de nivel superior, un método declarado ahí
// es una función local y el compilador genera su nombre, así que indícalo tú.
AIFunction consultar = AIFunctionFactory.Create(ConsultarStock, name: "ConsultarStock");

// A partir de una lambda, dando nombre y descripción explícitos.
AIFunction hora = AIFunctionFactory.Create(
    () => DateTimeOffset.Now.ToString("f"),
    name: "ObtenerFechaHora",
    description: "Devuelve la fecha y hora actuales de la tienda.");

Console.WriteLine(consultar.Name);           // ConsultarStock
Console.WriteLine(consultar.Description);
Console.WriteLine(consultar.JsonSchema);     // esquema que verá el modelo
```

```csharp
[Description("Consulta las unidades disponibles de un producto en un almacén.")]
static async Task<int> ConsultarStock(
    [Description("Referencia del producto, por ejemplo REF-1234")] string referencia,
    [Description("Almacén que se consulta")] Almacen almacen = Almacen.Central,
    CancellationToken cancellationToken = default)   // no aparece en el esquema: lo pone el framework
{
    await Task.Delay(10, cancellationToken);
    return 7;
}
```

El esquema que recibe el modelo para `ConsultarStock` es:

```json
{
  "type": "object",
  "properties": {
    "referencia": { "description": "Referencia del producto, por ejemplo REF-1234", "type": "string" },
    "almacen": { "description": "Almacén que se consulta", "type": "string",
                 "enum": ["Central", "Norte", "Sur"], "default": "Central" }
  },
  "required": ["referencia"]
}
```

Fíjate en que:

- Los `[Description]` del método y de los parámetros acaban en el esquema.
- Un `enum` se convierte en una **lista cerrada de valores**: el esquema solo admite esos almacenes.
- Un parámetro con valor por defecto es **opcional**.
- `CancellationToken` **no aparece**: lo rellena el framework.
- Los métodos pueden ser asíncronos y devolver cualquier tipo: el resultado se convierte a JSON para el modelo.

Para usar herramientas, añade `UseFunctionInvocation()` al pipeline y pásalas en `ChatOptions.Tools`:

```csharp
IChatClient conHerramientas = chatClient.AsBuilder().UseFunctionInvocation().Build();

var opciones = new ChatOptions { Tools = [AIFunctionFactory.Create(ConsultarStock, name: "ConsultarStock")] };
ChatResponse r = await conHerramientas.GetResponseAsync("¿Quedan unidades de REF-1234?", opciones);
```

---

## 3. Diseñar buenas herramientas

Una herramienta es una **API cuyo usuario es un modelo**. Las reglas de una buena API siguen valiendo, con algunas particularidades:

| Regla | Por qué | Ejemplo |
|---|---|---|
| **Un verbo y un objeto claros** | El modelo elige por el nombre y la descripción | `CancelarPedido` mejor que `Gestionar` |
| **Describe cuándo usarla**, no solo qué hace | Evita que el modelo la use en el momento equivocado | «Usa antes `ListarMisPedidos` si no sabes el número» |
| **Pocas herramientas con un propósito claro** | Muchas herramientas parecidas confunden al modelo | Una `BuscarProductos` con filtros, no cinco variantes |
| **Parámetros tipados y cerrados** | Menos errores de formato | `enum`, fechas, números; evita cadenas libres |
| **Devuelve solo lo necesario** | Cada dato devuelto consume tokens y contexto | Estado e importe, no el registro completo con 40 campos |
| **Errores como mensajes útiles** | El modelo lee el error y puede corregirse o explicárselo a la persona | «No existe el pedido 1009 de este cliente» |
| **Reglas de negocio en el código** | El modelo puede equivocarse o ser manipulado | Comprobar que el pedido se puede cancelar **dentro** de `CancelarPedido` |
| **La identidad nunca viene del modelo** | Si el cliente fuera un parámetro, el modelo podría consultar los pedidos de otro | El cliente se inyecta desde la sesión autenticada |
| **Acciones idempotentes** | Un reintento no debe cobrar ni cancelar dos veces | Usar un identificador de operación y comprobar si ya se hizo |

El [lab `04-herramientas-aprobacion`](../labs/04-herramientas-aprobacion/Pedidos.cs) aplica estas reglas:

```csharp
[Description("Cancela un pedido del cliente. Solo se pueden cancelar pedidos en preparación. Es irreversible.")]
public string CancelarPedido([Description("Número del pedido que se va a cancelar")] string numeroPedido)
{
    Pedido? pedido = repositorio.Buscar(numeroPedido);
    if (pedido is null || pedido.Cliente != cliente.Id)
    {
        return $"No existe ningún pedido {numeroPedido} de este cliente.";
    }

    // Las reglas de negocio se comprueban en el código, nunca se confían al modelo.
    if (pedido.Estado != EstadoPedido.Preparando)
    {
        return $"El pedido {numeroPedido} no se puede cancelar porque está en estado {pedido.Estado}.";
    }

    repositorio.Actualizar(pedido with { Estado = EstadoPedido.Cancelado });
    return $"Pedido {numeroPedido} cancelado. Se reembolsarán {pedido.Importe:0.00} € en 3-5 días.";
}
```

---

## 4. Herramientas que usan tus servicios

Las herramientas casi siempre necesitan algo de tu aplicación: un repositorio, un cliente HTTP, el usuario autenticado. Hay dos formas de dárselo.

### Opción A: métodos de una clase registrada en inyección de dependencias (recomendada)

La clase recibe sus dependencias por constructor, como cualquier otro servicio, y sus métodos se convierten en herramientas:

```csharp
public sealed class HerramientasPedidos(RepositorioPedidos repositorio, ClienteActual cliente)
{
    [Description("Lista los pedidos del cliente que está conversando, con su número, producto, importe y estado.")]
    public IEnumerable<Pedido> ListarMisPedidos() => repositorio.DelCliente(cliente.Id);
    // …
}
```

```csharp
HerramientasPedidos herramientas = proveedor.GetRequiredService<HerramientasPedidos>();

var opciones = new ChatOptions
{
    Tools =
    [
        AIFunctionFactory.Create(herramientas.ListarMisPedidos),
        AIFunctionFactory.Create(herramientas.ConsultarPedido),
    ],
};
```

Es fácil de probar (son métodos normales) y deja claro de qué depende cada herramienta. En una aplicación web, registra la clase como *scoped* para que cada petición use el usuario de esa petición.

### Opción B: un parámetro `IServiceProvider`

Un parámetro de tipo `IServiceProvider` tampoco aparece en el esquema: se rellena con los servicios que se pasaron al construir el cliente (`Build(services)` o `AddChatClient`).

```csharp
// Un parámetro IServiceProvider no aparece en el esquema: se rellena con los servicios
// que se pasan al construir el cliente (Build(services) o AddChatClient en DI).
AIFunction registrar = AIFunctionFactory.Create(
    (string numeroPedido, IServiceProvider servicios) =>
    {
        var reloj = servicios.GetRequiredService<TimeProvider>();
        return $"Incidencia del pedido {numeroPedido} registrada a las {reloj.GetLocalNow():t}.";
    },
    name: "RegistrarIncidencia",
    description: "Registra una incidencia sobre un pedido.");
```

Es útil para herramientas sueltas, pero oculta las dependencias. Prefiere la opción A.

---

## 5. Configurar la ejecución

`UseFunctionInvocation` acepta opciones que conviene ajustar siempre:

```csharp
servicios.AddChatClient(_ => ConfiguracionLabs.CrearChatClient(args))
    .UseFunctionInvocation(configure: fic =>
    {
        fic.MaximumIterationsPerRequest = 5;      // corta bucles: como mucho 5 rondas de herramientas por petición
        fic.IncludeDetailedErrors = false;        // no enviar al modelo detalles internos de las excepciones
        fic.AllowConcurrentInvocation = false;    // las herramientas comparten el repositorio de pedidos: una a una
    });
```

| Opción | Qué controla | Recomendación |
|---|---|---|
| `MaximumIterationsPerRequest` | Rondas de herramientas por petición | Ponle un límite bajo: evita bucles que consumen tokens sin parar |
| `MaximumConsecutiveErrorsPerRequest` | Errores seguidos antes de abandonar | Evita que el modelo reintente sin fin una herramienta que falla |
| `IncludeDetailedErrors` | Si el modelo ve el mensaje de las excepciones | `false` en producción: los mensajes internos pueden revelar detalles del sistema |
| `AllowConcurrentInvocation` | Ejecutar en paralelo varias herramientas pedidas a la vez | `true` solo si las herramientas no comparten estado |
| `TerminateOnUnknownCalls` | Qué hacer si el modelo pide una herramienta que no existe | Por defecto se le informa del error para que se corrija |
| `FunctionInvoker` | Envolver cada ejecución (tiempos, registro, permisos) | Ver la [sección 10](#10-herramientas-lentas-errores-y-reintentos) |

---

## 6. Aprobación humana

Algunas acciones **no deben ejecutarse solo porque el modelo lo decida**: cancelar un pedido, hacer un reembolso, enviar un correo, borrar datos. Para ellas, envuelve la herramienta en `ApprovalRequiredAIFunction`:

```csharp
Tools =
[
    AIFunctionFactory.Create(herramientas.ListarMisPedidos),
    AIFunctionFactory.Create(herramientas.ConsultarPedido),
    // Envolver la función hace que el FunctionInvokingChatClient pida aprobación antes de ejecutarla.
    new ApprovalRequiredAIFunction(AIFunctionFactory.Create(herramientas.CancelarPedido)),
],
```

Cuando el modelo pide `CancelarPedido`, la función **no se ejecuta**. La respuesta trae un `ToolApprovalRequestContent`, y tu aplicación debe preguntar a la persona y devolver su decisión:

```mermaid
sequenceDiagram
    participant P as Persona
    participant App as Tu aplicación
    participant FIC as FunctionInvokingChatClient
    participant M as Modelo
    P->>App: «Cancela el pedido del robot aspirador»
    App->>FIC: Mensajes + herramientas
    FIC->>M: Petición
    M-->>FIC: Llamar a CancelarPedido("1001")
    FIC-->>App: ToolApprovalRequestContent (no se ha ejecutado nada)
    App->>P: ¿Apruebas cancelar el pedido 1001?
    P->>App: Sí
    App->>FIC: Historial + ToolApprovalResponseContent(aprobado)
    FIC->>FIC: Ejecuta CancelarPedido("1001")
    FIC->>M: Resultado
    M-->>App: «Pedido cancelado; el reembolso llegará en 3-5 días»
```

```csharp
ChatResponse respuesta = await chat.GetResponseAsync(historial, opciones);
historial.AddMessages(respuesta);

// Mientras el modelo quiera ejecutar herramientas que necesitan aprobación, preguntamos a la persona.
List<ToolApprovalRequestContent> pendientes = ObtenerAprobacionesPendientes(respuesta);
while (pendientes.Count > 0)
{
    List<AIContent> decisiones = [];
    foreach (ToolApprovalRequestContent solicitud in pendientes)
    {
        bool aprobado = PreguntarALaPersona(solicitud);
        decisiones.Add(solicitud.CreateResponse(aprobado, aprobado ? null : "El cliente no lo ha aprobado."));
    }

    // Las decisiones vuelven al modelo como un mensaje más; el FunctionInvokingChatClient
    // ejecuta las aprobadas y comunica al modelo las rechazadas.
    historial.Add(new(ChatRole.User, decisiones));
    respuesta = await chat.GetResponseAsync(historial, opciones);
    historial.AddMessages(respuesta);
    pendientes = ObtenerAprobacionesPendientes(respuesta);
}

static List<ToolApprovalRequestContent> ObtenerAprobacionesPendientes(ChatResponse respuesta) =>
    respuesta.Messages.SelectMany(m => m.Contents).OfType<ToolApprovalRequestContent>().ToList();
```

Comportamiento comprobado con un modelo simulado:

- **Aprobada:** la función se ejecuta y el modelo recibe su resultado.
- **Rechazada:** la función **no se ejecuta** y el modelo recibe «Tool call invocation rejected» seguido del motivo, para que pueda explicárselo a la persona.

Recomendaciones:

- **Muestra a la persona exactamente qué se va a hacer**: la herramienta y sus argumentos (`solicitud.ToolCall`), no un resumen escrito por el modelo.
- **La aprobación no sustituye a las validaciones**: `CancelarPedido` sigue comprobando el estado y el propietario del pedido.
- **Exige aprobación** en acciones irreversibles, con dinero de por medio, que envían algo a terceros o que borran datos.
- En una interfaz web, la aprobación se muestra como un botón. Lo veremos con AG-UI en el documento 13.

---

## 7. Controlar el uso de herramientas

```csharp
var opciones = new ChatOptions
{
    Tools = [AIFunctionFactory.Create(ConsultarStock, name: "ConsultarStock")],

    ToolMode = ChatToolMode.Auto,                          // el modelo decide (por defecto)
    // ToolMode = ChatToolMode.None,                       // no puede usar herramientas en esta llamada
    // ToolMode = ChatToolMode.RequireAny,                 // debe usar al menos una
    // ToolMode = ChatToolMode.RequireSpecific("ConsultarStock"), // debe usar esta

    AllowMultipleToolCalls = false,   // como mucho una herramienta por respuesta del modelo
};
```

| Modo | Cuándo usarlo |
|---|---|
| `Auto` | Lo normal: el modelo decide |
| `None` | Quieres una respuesta en texto sin acciones, aunque las herramientas estén definidas |
| `RequireAny` | Sabes que hace falta consultar algo antes de responder |
| `RequireSpecific(nombre)` | Un paso concreto de un proceso, por ejemplo extraer datos con una función |

`AllowMultipleToolCalls = false` obliga al modelo a pedir las herramientas **de una en una**. Es más lento, pero útil cuando el orden importa o cuando una herramienta depende del resultado de otra.

> [!NOTE]
> Con `RequireAny` o `RequireSpecific`, `FunctionInvokingChatClient` solo obliga a usar herramientas en la **primera ronda**; después quita el modo (`ToolMode = null`) para no entrar en un bucle. Si llamas al modelo sin `UseFunctionInvocation`, eres tú quien debe volver a `Auto` después del primer paso.

---

## 8. Herramientas alojadas por el proveedor

Algunas herramientas las ejecuta **el proveedor en sus servidores**, no tu aplicación. Se declaran igual, pero no tienen código tuyo detrás:

| Herramienta | Qué hace |
|---|---|
| `HostedWebSearchTool` | Busca en internet y cita las fuentes |
| `HostedCodeInterpreterTool` | Escribe y ejecuta código (normalmente Python) en un entorno aislado |
| `HostedFileSearchTool` | Busca en ficheros subidos al proveedor |
| `HostedMcpServerTool` | El proveedor se conecta a un servidor MCP remoto y usa sus herramientas |
| `HostedImageGenerationTool` | Genera imágenes |
| `HostedToolSearchTool` | Carga herramientas bajo demanda en lugar de enviarlas todas (experimental, `MEAI001`) |

```csharp
ChatResponse conBusqueda = await chat.GetResponseAsync(
    "¿Cuál es la última versión estable del SDK de .NET? Indica la fuente.",
    new ChatOptions { Tools = [new HostedWebSearchTool()] });
```

En la respuesta aparece lo que hizo el proveedor: `WebSearchToolCallContent` (las búsquedas), `CodeInterpreterToolCallContent` (el código que ejecutó) y anotaciones `CitationAnnotation` con las fuentes. El [lab `04-herramientas-alojadas`](../labs/04-herramientas-alojadas/Program.cs) las muestra.

Con un servidor MCP alojado, limita qué herramientas puede usar y cuándo pide aprobación:

```csharp
var opciones = new ChatOptions
{
    Tools =
    [
        new HostedMcpServerTool("documentacion", "https://ejemplo.com/mcp")
        {
            AllowedTools = ["buscar_articulo"],                         // solo estas herramientas del servidor
            ApprovalMode = HostedMcpServerToolApprovalMode.AlwaysRequire, // pedir aprobación siempre
        },
    ],
};
```

Ventajas e inconvenientes:

- **Ventaja:** capacidades potentes sin programarlas ni mantener infraestructura.
- **Depende del proveedor:** no todos las ofrecen, y con algunos SDK hace falta una API concreta. En OpenAI y Azure OpenAI, por ejemplo, necesitan la **API Responses**. Si el proveedor no las admite, pueden ignorarse sin avisar o producir un error.
- **Los datos salen de tu control:** la consulta y su contexto se procesan en el servicio del proveedor.
- **Coste propio:** suelen facturarse aparte del uso de tokens.

---

## 9. Muchas herramientas

Cada herramienta que envías ocupa contexto (su nombre, descripción y esquema) **en cada llamada**. Con decenas de herramientas:

- Aumentan el coste y la latencia.
- El modelo **elige peor**: se confunde entre herramientas parecidas.

Estrategias, de la más sencilla a la más elaborada:

1. **Menos herramientas y mejores.** Fusiona las que se parecen y elimina las que no se usan. Es la medida más eficaz.
2. **Agrupar por especialista.** En lugar de un agente con 40 herramientas, varios agentes con 5-8 cada uno y un agente que reparte el trabajo (documento 10).
3. **Seleccionar las herramientas en cada petición.** Calcula los *embeddings* de las descripciones al arrancar y, en cada petición, envía solo las más relacionadas:

   ```csharp
   // Los vectores de las descripciones del catálogo se calculan una vez, al arrancar.
   ReadOnlyMemory<float> vectorPeticion = await generador.GenerateVectorAsync(peticion);

   List<AITool> elegidas = catalogo
       .OrderByDescending(h => TensorPrimitives.CosineSimilarity(vectorPeticion.Span, h.Vector.Span))
       .Take(5)                                  // solo las 5 más relacionadas con la petición
       .Select(h => (AITool)h.Herramienta)
       .ToList();
   ```

4. **Carga bajo demanda en el proveedor.** `HostedToolSearchTool` permite declarar herramientas «diferidas» (`DeferredTools`) que el modelo solo carga cuando las busca. Es experimental y depende del proveedor.
5. **Servidores MCP con filtros.** Si las herramientas vienen de servidores MCP, filtra cuáles se exponen a cada agente (documento 08).

Mide antes de optimizar: cuenta cuántos tokens ocupan las herramientas (`Usage.InputTokenCount` con y sin ellas) y en cuántas peticiones el modelo elige la herramienta correcta (documento 16).

---

## 10. Herramientas lentas, errores y reintentos

### Límites de tiempo

Una herramienta que se queda colgada bloquea toda la respuesta. `FunctionInvoker` permite envolver cada ejecución, por ejemplo con un límite de tiempo:

```csharp
IChatClient conHerramientas = chatClient.AsBuilder()
    .UseFunctionInvocation(configure: fic =>
    {
        // Envuelve cada ejecución: aquí, un límite de tiempo de 10 segundos por herramienta.
        fic.FunctionInvoker = async (contexto, ct) =>
        {
            using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limite.CancelAfter(TimeSpan.FromSeconds(10));
            try
            {
                return await contexto.Function.InvokeAsync(contexto.Arguments, limite.Token);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                return $"La herramienta {contexto.Function.Name} tardó demasiado. Inténtalo más tarde.";
            }
        };
    })
    .Build();
```

Para que funcione, las herramientas deben aceptar un `CancellationToken` y pasarlo a sus llamadas internas. El mismo punto sirve para registrar cada ejecución o comprobar permisos.

### Errores

- Si una herramienta lanza una excepción, el modelo recibe un mensaje de error y puede reintentarlo, probar otra cosa o explicárselo a la persona. Con `IncludeDetailedErrors = false`, el mensaje es genérico.
- Para errores **esperados** (pedido inexistente, estado no válido), **devuelve un mensaje claro** en lugar de lanzar una excepción: el modelo sabrá qué ha pasado.
- Limita los errores seguidos con `MaximumConsecutiveErrorsPerRequest`.

### Reintentos

- Los reintentos ante fallos transitorios de red van **dentro de la herramienta**, en su cliente HTTP (por ejemplo, con `Microsoft.Extensions.Http.Resilience`), no en el modelo.
- Una acción solo se puede reintentar sin riesgo si es **idempotente**: repetirla no cobra ni cancela dos veces.

---

## 11. Resultados grandes

Todo lo que devuelve una herramienta entra en el contexto y se reenvía en las llamadas siguientes. Un resultado de 50.000 caracteres se paga en cada turno.

| Problema | Solución |
|---|---|
| Listas largas | Paginar, con parámetros como `pagina` y `tamano`, y devolver el total |
| Registros con muchos campos | Devolver solo los campos necesarios, o dejar que el modelo pida los que quiere |
| Documentos completos | Devolver un resumen o los fragmentos relevantes (documento 07), con una referencia para pedir más |
| Ficheros o binarios | Devolver un identificador o una URL, no el contenido |
| Resultados ya usados | Recortarlos del historial cuando ya no hacen falta (documento 06) |

Una buena señal: el resultado de una herramienta **cabe en una pantalla**.

---

## 12. Labs

| Lab | Qué verás |
|---|---|
| [`04-herramientas-aprobacion`](../labs/04-herramientas-aprobacion) | Un asistente de pedidos con herramientas que usan servicios inyectados. Pide «¿Qué pedidos tengo?» y luego «Cancela el del robot aspirador»: el lab te pedirá aprobación. Prueba también a cancelar un pedido ya entregado o a rechazar la aprobación |
| [`04-herramientas-alojadas`](../labs/04-herramientas-alojadas) | Búsqueda web e intérprete de código ejecutados por el proveedor, mostrando las búsquedas, cuántos bloques de código se ejecutaron y las fuentes. Solo con proveedores compatibles |

> **Verificación de los labs:** compilan con las versiones indicadas y los fragmentos se compilaron aparte. El esquema de `ConsultarStock`, el nombre de las herramientas y el comportamiento de `ToolMode` se comprobaron con un modelo simulado. Las herramientas alojadas necesitan un proveedor real y no se ejecutaron.

---

## Resumen

- El modelo **pide** herramientas; tu código las **ejecuta**. `UseFunctionInvocation()` automatiza el ciclo.
- `AIFunctionFactory.Create` convierte métodos en herramientas. Los `[Description]` y los tipos se convierten en el esquema que lee el modelo.
- Diseña las herramientas como una API: nombres claros, parámetros cerrados, errores útiles, resultados pequeños, reglas de negocio e identidad en el código.
- Las acciones delicadas se envuelven en `ApprovalRequiredAIFunction`: no se ejecutan hasta que una persona las aprueba.
- `ToolMode` y `AllowMultipleToolCalls` controlan cuándo y cuántas herramientas se usan.
- Las herramientas alojadas las ejecuta el proveedor: son potentes, pero dependen de él y sacan los datos de tu control.
- Con muchas herramientas, reduce, agrupa o selecciona. Pon límites de tiempo, de rondas y de errores.

**Anterior:** [03 · Microsoft.Extensions.AI a fondo](03-microsoft-extensions-ai.md) · **Siguiente:** [05 · Primer agente y sesiones](05-primer-agente-sesiones.md)

## Para saber más

- [Llamadas a funciones con Microsoft.Extensions.AI (Microsoft Learn)](https://learn.microsoft.com/dotnet/ai/quickstarts/use-function-calling)
- [Herramientas en Microsoft Agent Framework](https://learn.microsoft.com/agent-framework/agents/tools/)
- [Aprobación de herramientas en Microsoft Agent Framework](https://learn.microsoft.com/agent-framework/agents/tools/tool-approval)
