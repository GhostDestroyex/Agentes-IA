# 05 · Primer agente y sesiones

> **Nivel:** Básico · **Requisitos previos:** [03](03-microsoft-extensions-ai.md), [04](04-herramientas.md)
> **Última verificación:** 2026-12-15 · **.NET:** 10 · **Paquetes:** Microsoft.Agents.AI 1.29.0
> **Estado de las APIs:** GA, salvo `AgentSessionStore` (experimental, `MAAI001`) · **Lab:** [`05-sesiones`](../labs/05-sesiones)

## Qué vas a aprender

- Qué añade un agente de Microsoft Agent Framework a un `IChatClient`.
- Cómo crear un agente, ejecutarlo con y sin *streaming* y pedirle un objeto de C#.
- Cómo añadir middleware al agente y a sus llamadas a herramientas.
- Qué es una **sesión**, qué guarda y cómo conservarla entre reinicios.
- Cómo gestionar sesiones con varios usuarios y varias instancias de la aplicación.

---

## 1. Del `IChatClient` al agente

En los documentos 03 y 04 has hecho casi todo lo que hace un agente: instrucciones, herramientas, aprobación y un historial que mantenías tú en una `List<ChatMessage>`. Microsoft Agent Framework empaqueta todo eso en un objeto, **`AIAgent`**, y añade lo que falta para una aplicación real:

| Qué | Con `IChatClient` | Con `AIAgent` |
|---|---|---|
| Instrucciones y herramientas | Las pasas en `ChatOptions` en cada llamada | Forman parte del agente |
| Historial | Lo mantienes tú | Lo guarda la **sesión** |
| Guardar y restaurar una conversación | Lo programas tú | `SerializeSessionAsync` / `DeserializeSessionAsync` |
| Memoria y contexto adicional | Lo programas tú | **Proveedores de contexto** (documento 06) |
| Middleware | Del cliente de chat | Del cliente, **de la ejecución del agente** y **de cada llamada a herramienta** |
| Combinar agentes | — | Workflows, agentes como herramientas y protocolos A2A y AG-UI (documentos 10 a 13) |

`AIAgent` es una clase abstracta. La implementación más habitual es **`ChatClientAgent`**, que funciona con **cualquier `IChatClient`**: todo lo que aprendiste sobre proveedores sigue valiendo. Hay otras implementaciones para servicios que ejecutan el agente en la nube (Microsoft Foundry, Copilot Studio) o para agentes remotos (A2A), y todas se usan igual.

---

## 2. Primer agente

`AsAIAgent` convierte un `IChatClient` en un agente:

```csharp
AIAgent agente = chatClient.AsAIAgent(
    name: "AsistenteCasaKilovatio",
    instructions: "Eres el asistente de una tienda online. Responde en español y de forma breve.");

AgentResponse respuesta = await agente.RunAsync("¿Hacéis envíos a Canarias?");
Console.WriteLine(respuesta.Text);
```

`ChatClientAgent` añade **por su cuenta** la invocación de funciones: no hace falta `UseFunctionInvocation()` en el cliente.

Para configurar más cosas, usa `ChatClientAgentOptions`:

```csharp
AIAgent agenteCompleto = chatClient.AsAIAgent(new ChatClientAgentOptions
{
    Name = "AsistenteCasaKilovatio",
    Description = "Atiende consultas de clientes sobre pedidos, envíos y devoluciones.",
    ChatOptions = new ChatOptions
    {
        Instructions = "Eres el asistente de atención al cliente de Casa Kilovatio.",
        Tools = [consultarPedido, new ApprovalRequiredAIFunction(cancelarPedido)],
        Temperature = 0.3f,
        MaxOutputTokens = 800,
    },
});
```

| Propiedad | Para qué |
|---|---|
| `Name` | Identifica al agente en trazas, registros y sistemas multiagente |
| `Description` | Explica qué hace; la leen otros agentes cuando deciden a quién delegar (documento 10) |
| `ChatOptions` | Instrucciones, herramientas y opciones del modelo, como en el documento 03 |
| `ChatHistoryProvider` | Dónde y cómo se guarda el historial (sección 5) |
| `AIContextProviders` | Memoria, RAG y otro contexto que se añade antes de cada llamada (documentos 06 y 07) |

La aprobación de herramientas funciona exactamente igual que en el documento 04: la respuesta del agente trae `ToolApprovalRequestContent` y le devuelves la decisión con `CreateResponse` en la misma sesión.

### *Streaming*

```csharp
AgentSession sesion = await agente.CreateSessionAsync();
await foreach (AgentResponseUpdate trozo in agente.RunStreamingAsync("¿Y cuánto tarda?", sesion))
{
    Console.Write(trozo.Text);
}
```

### Opciones para una sola ejecución

`ChatClientAgentRunOptions` cambia opciones solo en una llamada. Las herramientas que pases **se suman** a las del agente, y las instrucciones se añaden a las suyas (comprobado con un modelo simulado):

```csharp
var opcionesEjecucion = new ChatClientAgentRunOptions(new ChatOptions
{
    Tools = [consultarPedido],      // se suman a las herramientas del agente
    MaxOutputTokens = 200,
});
AgentResponse corta = await agente.RunAsync("Resume mi último pedido", sesion, opcionesEjecucion);
```

### Salida estructurada

Igual que `GetResponseAsync<T>`, un agente puede devolver un objeto:

```csharp
AgentResponse<Clasificacion> clasificada = await agente.RunAsync<Clasificacion>(
    "Clasifica este mensaje: «El televisor llegó con la pantalla rota»");
Console.WriteLine($"{clasificada.Result.Categoria} · urgente: {clasificada.Result.Urgente}");
```

```csharp
public sealed record Clasificacion(
    [property: Description("Categoría de la consulta")] CategoriaConsulta Categoria,
    [property: Description("Si necesita atención el mismo día")] bool Urgente);

public enum CategoriaConsulta { Pedido, Envio, Devolucion, Factura, Otro }
```

---

## 3. Middleware de agente

Un agente tiene **tres niveles** donde añadir comportamiento:

```mermaid
flowchart LR
    APP[Tu código] --> R["Middleware de ejecución<br/>(cada RunAsync)"]
    R --> A[ChatClientAgent]
    A --> F["Middleware de funciones<br/>(cada llamada a herramienta)"]
    A --> C["Middleware del IChatClient<br/>(cada llamada al modelo)"]
    C --> M[Modelo]
```

| Nivel | Se ejecuta | Útil para |
|---|---|---|
| **Ejecución del agente** | Una vez por `RunAsync` o `RunStreamingAsync` | Filtros de entrada y salida, guardarraíles, medir la ejecución completa, trazas del agente |
| **Funciones** | En cada llamada a una herramienta | Auditoría, permisos, bloquear herramientas según el contexto |
| **Cliente de chat** | En cada llamada al modelo (puede haber varias por ejecución) | Caché, reintentos, trazas del modelo (documento 03) |

### Middleware de ejecución

Recibe los mensajes, la sesión, las opciones y el agente siguiente. Puede modificar la entrada o la salida, o responder sin llamar al modelo:

```csharp
AIAgent conFiltro = agente.AsBuilder()
    .Use(
        runFunc: async (mensajes, sesion, opciones, siguiente, ct) =>
        {
            if (mensajes.Any(m => m.Text.Length > 4_000))
            {
                return new AgentResponse(new ChatMessage(ChatRole.Assistant,
                    "El mensaje es demasiado largo. ¿Puedes resumirlo?"));
            }

            return await siguiente.RunAsync(mensajes, sesion, opciones, ct);
        },
        runStreamingFunc: (mensajes, sesion, opciones, siguiente, ct) =>
            siguiente.RunStreamingAsync(mensajes, sesion, opciones, ct))
    .UseOpenTelemetry(sourceName: "CasaKilovatio.Agentes")
    .Build();
```

> [!IMPORTANT]
> Da siempre **las dos funciones**, la normal y la de *streaming*. Si solo das una, el framework la usa también para el otro modo convirtiendo la respuesta: con solo la normal, el *streaming* espera a la respuesta completa y se pierde la respuesta progresiva, que es lo que casi siempre usa una interfaz web.

`UseOpenTelemetry()` y `UseLogging()` también existen a nivel de agente: generan una traza por ejecución que agrupa todas las llamadas al modelo y a herramientas (documento 15).

### Middleware de funciones

Se ejecuta antes de cada herramienta. Puede registrar, comprobar permisos o **sustituir el resultado** sin ejecutarla:

```csharp
AIAgent auditado = agenteCompleto.AsBuilder()
    .Use(async (agente, contexto, siguiente, ct) =>
    {
        Console.WriteLine($"[auditoría] {agente.Name} llama a {contexto.Function.Name}");
        if (contexto.Function.Name == "CancelarPedido" && DateTime.Now.Hour is < 8 or >= 22)
        {
            return "Las cancelaciones solo se pueden hacer entre las 8:00 y las 22:00.";
        }

        return await siguiente(contexto, ct);
    })
    .Build();
```

Es el lugar adecuado para las comprobaciones que no dependen de una herramienta concreta, como una auditoría común. Las reglas propias de una herramienta van dentro de ella (documento 04).

---

## 4. Sesiones

Una **sesión** (`AgentSession`) representa **una conversación**. En versiones anteriores se llamaba `AgentThread`; si sigues un tutorial antiguo, es el mismo concepto.

### Ciclo de vida

```mermaid
stateDiagram-v2
    [*] --> Nueva: CreateSessionAsync
    Nueva --> EnUso: RunAsync(mensaje, sesión)
    EnUso --> EnUso: más turnos
    EnUso --> Guardada: SerializeSessionAsync
    Guardada --> EnUso: DeserializeSessionAsync
    Guardada --> [*]: caduca o se borra
```

- **Crear:** `await agente.CreateSessionAsync()`.
- **Usar:** pasa la misma sesión en cada `RunAsync`. El agente añade a ella los mensajes nuevos.
- **Sin sesión:** si llamas a `RunAsync` sin sesión, el agente crea una temporal y la descarta. El modelo no recuerda nada del turno anterior.
- **Guardar y restaurar:**

```csharp
JsonElement estado = await agente.SerializeSessionAsync(sesion);
string json = estado.GetRawText();          // guárdalo en tu base de datos, con la identidad del usuario

// … más tarde, quizá en otra instancia de la aplicación:
using JsonDocument documento = JsonDocument.Parse(json);
AgentSession restaurada = await agente.DeserializeSessionAsync(documento.RootElement);
await agente.RunAsync("¿Seguimos?", restaurada);
```

### Qué contiene una sesión

Depende de **dónde se guarda el historial**:

| Historial guardado en | La sesión contiene | Ejemplo |
|---|---|---|
| **La aplicación** (por defecto) | Todos los mensajes: de la persona, del modelo y de las herramientas, con sus argumentos y resultados | Cualquier `IChatClient` |
| **El servicio del proveedor** | Solo el identificador de la conversación | API Responses de OpenAI con almacenamiento, agentes de Microsoft Foundry |

Este es un fragmento real de una sesión serializada, con historial en la aplicación:

```json
{"stateBag":{"InMemoryChatHistoryProvider":{"messages":[
  {"role":"user","contents":[{"$type":"text","text":"hola"}]},
  {"authorName":"A","role":"assistant","contents":[{"$type":"text","text":"eco(1): hola"}]},
  {"role":"user","contents":[{"$type":"text","text":"usa la herramienta"}]},
  {"authorName":"A","role":"assistant","contents":[{"$type":"functionCall","name":"ListarMisPedidos", …
```

Consecuencias:

- **Una sesión guardada contiene datos personales**: lo que dijo el cliente y lo que devolvieron las herramientas (pedidos, direcciones…). Protégela como cualquier otro dato del cliente: cifrado, acceso restringido, caducidad y borrado cuando lo pida (documento 17).
- **Las instrucciones no se guardan en la sesión**: forman parte del agente y se envían en cada llamada. Si cambias las instrucciones, las conversaciones restauradas usan las nuevas.
- **Crece con cada turno**. El documento 06 explica cómo compactarla.

Si el servicio guarda el historial, la sesión se crea a partir del identificador de la conversación:

```csharp
// Con un cliente cuyo servicio guarda la conversación (por ejemplo, la API Responses con store activado),
// la sesión solo contiene el identificador de la conversación.
ChatClientAgent agenteServicio = chatClient.AsAIAgent(instructions: "…");
AgentSession continuada = await agenteServicio.CreateSessionAsync(conversationId: "conv_abc123");
```

### Restaurar con el agente adecuado

Una sesión solo la puede restaurar **un agente del mismo tipo y con la misma configuración de historial**. El estado de cada componente se guarda con una clave (en el ejemplo, `InMemoryChatHistoryProvider`).

> [!WARNING]
> Si restauras una sesión con un agente configurado de otra forma (por ejemplo, otro proveedor de historial u otra clave de estado), **no se produce ningún error**: el agente no encuentra su estado y empieza una conversación vacía. Lo hemos comprobado con un modelo simulado. Si cambias la configuración del historial de un agente en producción, planifica cómo migrar las sesiones guardadas.

---

## 5. Sesiones en una aplicación real

### Una sesión por conversación, ligada a la identidad

- Guarda cada sesión con el **identificador del usuario autenticado** y comprueba que coincide al recuperarla. El identificador de la sesión no basta: si alguien lo adivina o lo roba, no debe poder abrir la conversación de otro.
- Un usuario puede tener varias conversaciones; usa un identificador de conversación además del de usuario.

### Dónde guardarlas

En producción, con varias instancias de la aplicación, las sesiones deben vivir en un almacén compartido: una base de datos (SQL Server, PostgreSQL, Cosmos DB) o una caché distribuida (Redis). El patrón es siempre el mismo:

1. Al recibir una petición, recuperar la sesión del usuario (o crear una).
2. Ejecutar el agente.
3. Guardar la sesión actualizada.

Agent Framework incluye la abstracción **`AgentSessionStore`** para este patrón, con una implementación en memoria. Es **experimental**:

```csharp
#pragma warning disable MAAI001 // API experimental
AgentSessionStore almacen = new InMemoryAgentSessionStore();   // sustitúyelo por uno sobre tu base de datos
var clave = new AgentSessionStoreKey("conversacion-123").WithPartition("cliente", "cliente-42");

AgentSession sesionCliente = await almacen.GetOrCreateSessionAsync(agente, clave);
await agente.RunAsync("Hola", sesionCliente);
await almacen.SaveSessionAsync(agente, clave, sesionCliente);
#pragma warning restore MAAI001
```

Para producción, hereda de `AgentSessionStore` e implementa `GetSessionAsync`, `SaveSessionAsync` y `DeleteSessionAsync` sobre tu almacenamiento. Hay alguna implementación lista, como `FoundryAgentSessionStore` (paquete `Microsoft.Agents.AI.Foundry.Hosting`, preview; documento 14).

### Peticiones simultáneas

Si la misma persona envía dos mensajes a la vez (dos pestañas, un doble clic), dos instancias pueden cargar la misma sesión, añadir mensajes distintos y guardarla: **la última escritura borra la otra**. Opciones:

- Procesar los mensajes de una conversación **de uno en uno** (una cola por conversación, o un bloqueo distribuido).
- Usar **concurrencia optimista**: guardar con una versión (`ETag`, `rowversion`) y reintentar o rechazar si ha cambiado.
- En la interfaz, desactivar el envío mientras el agente responde.

### Caducidad y borrado

- Define cuánto tiempo se conserva una conversación inactiva y bórrala después.
- Ofrece al usuario la opción de borrar sus conversaciones, y bórralas también cuando lo pida (derecho de supresión).
- Si el historial vive en el servicio del proveedor, borrar tu sesión **no borra** la conversación del servicio: usa también su API de borrado.

### Las sesiones en los protocolos

| Protocolo | Cómo identifica la conversación | Documento |
|---|---|---|
| AG-UI (interfaces web) | Identificador de hilo que envía la interfaz | 13 |
| A2A (agente a agente) | Identificador de contexto | 12 |
| MCP | **No tiene sesiones** desde la especificación 2026-07-28: si una herramienta necesita estado, lo guarda la aplicación | 08 |
| Workflows y agentes duraderos | *Checkpoints* que guardan el estado de todo el proceso, incluidas las sesiones de sus agentes | 10, 11 |

---

## 6. Proveedores

Como `ChatClientAgent` funciona sobre `IChatClient`, **cualquier proveedor del documento 03 sirve**. Las diferencias de comportamiento que vimos allí se mantienen: calidad con herramientas, salida estructurada, herramientas alojadas.

Además, hay paquetes con agentes específicos para algunos servicios:

| Paquete | Para qué |
|---|---|
| `Microsoft.Agents.AI.OpenAI` | Atajos para crear agentes con las APIs de OpenAI |
| `Microsoft.Agents.AI.Anthropic` | Atajos para los modelos de Anthropic |
| `Microsoft.Agents.AI.Foundry` | Agentes que se ejecutan en Microsoft Foundry (GA 1.5.0; la guía usa la preview 1.29.0, más reciente) |
| `Microsoft.Agents.AI.CopilotStudio` | Usar un agente de Copilot Studio (preview) |
| `Microsoft.Agents.AI.A2A` | Usar un agente remoto mediante A2A (RC; documento 12) |

---

## 7. Lab

El lab [`05-sesiones`](../labs/05-sesiones) es un asistente con una herramienta, un middleware que mide cada ejecución y sesiones guardadas en disco, una por cliente:

1. Ejecútalo y cuéntale algo: «Me llamo Ana y quiero saber qué pedidos tengo».
2. Cierra el programa y vuelve a ejecutarlo. Pregunta «¿Cómo me llamo?»: la conversación continúa.
3. Escribe `/historial` para ver cuántos mensajes guarda la sesión, y `/nueva` para empezar de cero.
4. Ejecútalo como otro cliente (`dotnet run -- --cliente=cliente-77`) y comprueba que no ve la conversación ni los pedidos del primero.
5. Abre el fichero de la sesión (en la carpeta `sesiones` junto al ejecutable) y fíjate en todo lo que guarda.

> **Verificación del lab:** compila con las versiones indicadas y los fragmentos se compilaron aparte. Las sesiones, las opciones por ejecución y el middleware se comprobaron con un modelo simulado, como indica cada sección. No se probó con modelos reales.

---

## Resumen

- `AIAgent` empaqueta instrucciones, herramientas, historial, contexto y middleware. `ChatClientAgent` lo hace sobre cualquier `IChatClient`.
- El middleware se aplica en tres niveles: la ejecución del agente, cada herramienta y cada llamada al modelo. Da la versión normal y la de *streaming* para no perder el *streaming* real.
- Una **sesión** es una conversación. Contiene todos los mensajes o solo un identificador, según dónde viva el historial.
- Las sesiones guardadas contienen **datos personales**: lígalas a la identidad del usuario, protégelas, ponles caducidad y bórralas cuando te lo pidan.
- Restaurar una sesión con un agente configurado de otra forma **no da error**, pero pierde la conversación.
- Con varias instancias, guarda las sesiones en un almacén compartido y controla las peticiones simultáneas.

**Anterior:** [04 · Herramientas](04-herramientas.md) · **Siguiente:** [06 · Ingeniería de contexto y memoria](06-contexto-memoria.md)

## Para saber más

- [Microsoft Agent Framework: agentes](https://learn.microsoft.com/agent-framework/agents/)
- [Middleware de agentes](https://learn.microsoft.com/agent-framework/agents/middleware/)
- [Sesiones y conversaciones](https://learn.microsoft.com/agent-framework/agents/conversations/)
- [Repositorio de Microsoft Agent Framework (ejemplos de .NET)](https://github.com/microsoft/agent-framework/tree/main/dotnet)
