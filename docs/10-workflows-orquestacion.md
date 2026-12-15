# 10 · Workflows y orquestación multiagente

> **Nivel:** Intermedio-avanzado · **Requisitos previos:** [04](04-herramientas.md), [05](05-primer-agente-sesiones.md)
> **Última verificación:** 2026-12-15 · **.NET:** 10 · **Paquetes:** Microsoft.Agents.AI.Workflows 1.29.0
> **Estado de las APIs:** workflows y patrones **GA**; algunas opciones de Magentic y el workflow como agente (`AsAIAgent`) **experimentales** (MAAI001) · **Labs:** [`10-workflow-grafo`](../labs/10-workflow-grafo), [`10-patrones-orquestacion`](../labs/10-patrones-orquestacion)

## Qué vas a aprender

- Qué es un workflow y en qué se diferencia de un agente.
- Cómo montar un workflow en grafo: ejecutores, aristas, tipos de mensaje y ramas condicionales.
- Cómo parar un workflow para que decida una persona y reanudarlo después, incluso en otro proceso, con *checkpoints*.
- Los cinco patrones multiagente (secuencial, concurrente, *handoff*, chat en grupo y Magentic) y cuándo usar cada uno.
- Cuándo no necesitas un workflow.

---

## 1. Agente o workflow

Un **agente** decide él mismo los pasos: el modelo elige qué herramienta llamar y cuándo terminar. Es flexible, pero no puedes garantizar el orden ni que se cumpla una regla.

Un **workflow** define los pasos **en el código**: qué se ejecuta, en qué orden, con qué condiciones y dónde espera a una persona. Cada paso puede ser lógica normal de C#, un agente o una llamada a otro sistema.

| Necesitas… | Usa |
|---|---|
| Que el modelo decida cómo resolver una petición abierta | Un agente con herramientas |
| Que un proceso siga **siempre** las mismas reglas («más de 100 € lo aprueba un supervisor») | Un workflow |
| Parar a mitad para que decida una persona y seguir horas después | Un workflow con *checkpoints* |
| Repartir el trabajo entre varios agentes especializados | Un patrón de orquestación (sección 4) |

Los workflows de Agent Framework están en el paquete `Microsoft.Agents.AI.Workflows`, GA desde la versión 1.0.

---

## 2. Workflows en grafo

Un workflow es un **grafo**: los nodos son **ejecutores** (*executors*) y las flechas son **aristas** (*edges*). Cada ejecutor recibe un mensaje de un tipo y produce otro; las aristas llevan los mensajes de un ejecutor al siguiente.

El lab monta el proceso de devoluciones de Casa Kilovatio:

```mermaid
flowchart LR
  A[comprobar-plazo] -->|fuera de plazo| R[rechazar]
  A -->|≤ 100 €| B[aprobar-automaticamente]
  A -->|> 100 €| P[preparar-aprobacion]
  P --> S((aprobacion-supervisor))
  S --> D[aplicar-decision]
  R --> N[notificar-cliente]
  B --> N
  D --> N
```

### Mensajes

Los mensajes son tipos normales de C#. Los `record` encajan bien porque son inmutables:

```csharp
public sealed record SolicitudDevolucion(string Pedido, string Producto, decimal Importe, int DiasDesdeEntrega, string Motivo);
public sealed record Evaluacion(SolicitudDevolucion Solicitud, bool DentroDePlazo);
public sealed record Resolucion(SolicitudDevolucion Solicitud, bool Aprobada, string Motivo);
```

### Ejecutores

Un ejecutor hereda de `Executor<TEntrada, TSalida>` y tiene un identificador. Lo que devuelve `HandleAsync` se envía por sus aristas de salida:

```csharp
public sealed class ComprobarPlazo() : Executor<SolicitudDevolucion, Evaluacion>("comprobar-plazo")
{
    public override ValueTask<Evaluacion> HandleAsync(
        SolicitudDevolucion solicitud, IWorkflowContext contexto, CancellationToken ct = default) =>
        ValueTask.FromResult(new Evaluacion(solicitud, solicitud.DiasDesdeEntrega <= 30));
}
```

No todos los pasos necesitan un modelo. En el lab, **solo el último** (redactar el mensaje al cliente) usa uno; el resto es lógica de C#: más barata, más rápida, determinista y fácil de probar. Un ejecutor puede usar un agente por dentro como cualquier otra dependencia:

```csharp
public sealed class NotificarCliente(AIAgent redactor) : Executor<Resolucion, string>("notificar-cliente")
{
    public override async ValueTask<string> HandleAsync(Resolucion r, IWorkflowContext contexto, CancellationToken ct = default)
    {
        AgentResponse respuesta = await redactor.RunAsync($"Escribe un mensaje breve… Resultado: {r.Motivo}", cancellationToken: ct);
        return respuesta.Text;
    }
}
```

### Aristas y ramas

`WorkflowBuilder` empieza por el ejecutor inicial y une los demás. Una arista puede llevar una **condición**: el mensaje solo pasa si se cumple.

```csharp
Workflow workflow = new WorkflowBuilder(comprobarPlazo)
    .AddEdge<Evaluacion>(comprobarPlazo, rechazar, e => e is { DentroDePlazo: false })
    .AddEdge<Evaluacion>(comprobarPlazo, aprobarAutomaticamente, e => e is { DentroDePlazo: true } && e.Solicitud.Importe <= 100)
    .AddEdge<Evaluacion>(comprobarPlazo, prepararAprobacion, e => e is { DentroDePlazo: true } && e.Solicitud.Importe > 100)
    .AddEdge(prepararAprobacion, aprobacionSupervisor)
    .AddEdge(aprobacionSupervisor, aplicarDecision)
    .AddEdge(rechazar, notificar)
    .AddEdge(aprobarAutomaticamente, notificar)
    .AddEdge(aplicarDecision, notificar)
    .WithOutputFrom(notificar)   // lo que produce este ejecutor es la salida del workflow
    .Build();
```

La condición recibe el mensaje como **nullable** (`Evaluacion?`); con `Nullable` activado el compilador te avisa si no lo tienes en cuenta (y con `TreatWarningsAsErrors`, el aviso es un error), de ahí el `e is { … }`.

Las condiciones deben ser **excluyentes** si quieres una sola rama. Si varias se cumplen, el mensaje va por todas.

### Ejecutar y seguir los eventos

```csharp
await using StreamingRun ejecucion = await InProcessExecution.RunStreamingAsync(workflow, solicitud);

await foreach (WorkflowEvent evento in ejecucion.WatchStreamAsync())
{
    switch (evento)
    {
        case ExecutorCompletedEvent completado: Console.WriteLine($"✓ {completado.ExecutorId}"); break;
        case WorkflowOutputEvent salida: Console.WriteLine(salida.Data); break;
        case WorkflowErrorEvent error: Console.WriteLine($"Error: {error.Data}"); break;
    }
}
```

> **Un `Workflow` no se reutiliza.** Si ejecutas dos veces el mismo objeto `Workflow` con instancias de ejecutores, la segunda ejecución falla: «Cannot reuse Workflow with shared Executor instances that do not implement IResettableExecutor». Lo más sencillo es **construir el workflow en cada ejecución** con un método, como hace el lab. La alternativa es implementar `IResettableExecutor` en los ejecutores que guardan estado.

### Estado compartido

Cada ejecutor recibe un `IWorkflowContext` con el que puede guardar y leer estado. El estado forma parte de los *checkpoints*, así que **sobrevive a una pausa y a un reinicio**.

```csharp
// En preparar-aprobacion
await contexto.QueueStateUpdateAsync("solicitud", evaluacion.Solicitud, scopeName: "devolucion", cancellationToken: ct);

// En aplicar-decision, quizá horas después
SolicitudDevolucion? solicitud = await contexto.ReadStateAsync<SolicitudDevolucion>("solicitud", scopeName: "devolucion", cancellationToken: ct);
```

> **El estado es privado de cada ejecutor si no indicas `scopeName`.** En nuestras pruebas, `aplicar-decision` leía `null` hasta que ambos ejecutores usaron el mismo ámbito. Para compartir datos entre pasos, usa un `scopeName` común o pásalos dentro del mensaje.

### Ver el grafo

`WorkflowVisualizer.ToMermaidString(workflow)` devuelve el grafo en formato Mermaid, con las aristas condicionales marcadas. Es útil para documentar y para comprobar que el grafo es el que crees (`dotnet run -- --diagrama` en el lab).

---

## 3. Persona en el bucle y *checkpoints*

### Puertos de petición

Un **puerto de petición** (`RequestPort`) saca un mensaje del workflow y espera la respuesta. Se usa como un nodo más del grafo:

```csharp
var aprobacionSupervisor = RequestPort.Create<PeticionAprobacion, DecisionSupervisor>("aprobacion-supervisor");
```

Cuando el workflow llega a él, emite un `RequestInfoEvent` y se queda esperando (`RunStatus.PendingRequests`). Quien ejecuta el workflow responde con `SendResponseAsync`:

```csharp
case RequestInfoEvent peticion when peticion.Request.TryGetDataAs(out PeticionAprobacion? aprobacion):
    bool aprobada = PreguntarAlSupervisor(aprobacion);
    await ejecucion.SendResponseAsync(peticion.Request.CreateResponse(new DecisionSupervisor(aprobada, "…")));
    break;
```

La respuesta sigue por la arista de salida del puerto (`aplicar-decision`).

### *Checkpoints*

Un supervisor puede tardar horas en responder. No tiene sentido mantener el proceso abierto: con *checkpoints*, el workflow guarda su estado al final de cada paso (*superstep*) y puede **reanudarse en otro proceso**.

```csharp
var gestor = CheckpointManager.CreateJson(new FileSystemJsonCheckpointStore(new DirectoryInfo("checkpoints")));

// Primer proceso: ejecuta hasta la petición y termina.
await using StreamingRun ejecucion = await InProcessExecution.RunStreamingAsync(
    ConstruirWorkflow(), solicitud, gestor, sessionId: "dev-1005");

// Otro proceso, horas después: busca el último checkpoint y continúa.
CheckpointInfo? ultimo = await gestor.GetLatestCheckpointAsync("dev-1005");
await using StreamingRun reanudado = await InProcessExecution.ResumeStreamingAsync(ConstruirWorkflow(), ultimo!, gestor);
```

Al reanudar, el workflow **vuelve a emitir el `RequestInfoEvent` pendiente**, así que el mismo código de antes responde a la petición. Lo comprobamos en el lab: el primer proceso termina en la petición del pedido 1005; el segundo la recibe de nuevo, se aprueba, y el workflow sigue hasta notificar al cliente, con la solicitud recuperada del estado compartido.

Ten en cuenta:

- `FileSystemJsonCheckpointStore` escribe un `index.jsonl` y un JSON por *checkpoint*. Sirve para desarrollo y para un solo servidor. Para varios servidores necesitas un almacén compartido; implementa `JsonCheckpointStore` sobre tu base de datos o usa la extensión duradera (documento 11).
- El almacén **bloquea `index.jsonl`** mientras está abierto: no lo borres ni abras otro sobre la misma carpeta a la vez.
- Para pruebas, `CheckpointManager.CreateInMemory()` evita tocar el disco.
- Los *checkpoints* guardan **mensajes y estado**. Si contienen datos personales, trátalos como tal: cifrado, retención y borrado.

---

## 4. Patrones de orquestación multiagente

Para repartir el trabajo entre agentes no hace falta montar el grafo a mano: `AgentWorkflowBuilder` trae los cinco patrones habituales. El lab `10-patrones-orquestacion` los aplica al mismo caso:

> «Compré una cafetera hace 20 días y vivo en Tenerife. Hace un ruido raro. ¿Puedo devolverla o tengo que usar la garantía? ¿Cuánto tardaría en llegarme otra?»

Los agentes de un workflow esperan un `TurnToken` para empezar:

```csharp
await using StreamingRun ejecucion = await InProcessExecution.RunStreamingAsync(workflow, new List<ChatMessage> { new(ChatRole.User, caso) });
await ejecucion.TrySendMessageAsync(new TurnToken(emitEvents: true));   // emitEvents: eventos de streaming
```

Mientras trabajan, llegan `AgentResponseUpdateEvent` con el texto parcial (`Update.Text`, `Update.AuthorName`). **`AgentResponseUpdateEvent` deriva de `WorkflowOutputEvent`**: en un `switch`, ponlo antes, o el compilador rechazará el caso por inalcanzable.

### Secuencial

Cada agente recibe la conversación completa, incluida la respuesta del anterior. Útil para cadenas «redactar → revisar → traducir».

```csharp
Workflow w = AgentWorkflowBuilder.BuildSequential("secuencial", [redactor, revisor]);
```

La salida incluye el mensaje del usuario y las respuestas de todos los agentes.

### Concurrente

Todos los agentes reciben la misma pregunta **a la vez**; un agregador combina las respuestas (por defecto, las une). Útil cuando las partes son independientes: tres especialistas, o tres modelos para comparar.

```csharp
Workflow w = AgentWorkflowBuilder.BuildConcurrent("concurrente", [envios, devoluciones, garantia]);
```

La salida contiene solo las respuestas de los agentes. Puedes pasar tu propio agregador: una función que recibe la lista de mensajes de cada agente y devuelve la lista final. Si quieres que otro agente resuma las respuestas, encadénalo después en un workflow secuencial o llámalo desde C#.

### *Handoff*

Un agente **deriva** la conversación a otro, que la continúa. Es el patrón natural de la atención al cliente: una recepción que pasa al especialista.

```csharp
Workflow w = AgentWorkflowBuilder.CreateHandoffBuilderWith(recepcion)
    .WithHandoffs(recepcion, [envios, devoluciones, garantia])
    .WithHandoffs([envios, devoluciones, garantia], recepcion)
    .EnableReturnToPrevious()
    .Build();

AIAgent atencion = w.AsAIAgent(name: "atencion-cliente");   // un workflow también puede ser un agente
AgentSession sesion = await atencion.CreateSessionAsync();
await atencion.RunAsync("Quiero devolver la cafetera", sesion);
```

Lo que observamos con un modelo simulado:

- La derivación se hace con **herramientas** que el framework añade al agente: `handoff_to_1`, `handoff_to_2`… con la **descripción del agente destino**. Por eso la `description` de cada especialista importa tanto como en las *skills*.
- Las instrucciones de derivación que añade el framework están **en inglés**. Si tu modelo responde en otro idioma, deja claro el idioma en las instrucciones de cada agente.
- El especialista recibe la conversación **sin** las llamadas a herramientas de la derivación.
- **Sin `EnableReturnToPrevious`**, cada mensaje nuevo del cliente vuelve a empezar en la recepción. **Con él**, va directamente al último especialista que habló, que es lo que espera un cliente.
- La sesión serializada del workflow como agente es grande (unos 80 KB en nuestras pruebas): tenlo en cuenta si la guardas en base de datos.

### Chat en grupo

Varios agentes conversan por turnos y un **gestor** decide quién habla y cuándo se termina. Útil para iterar hasta un resultado («redactor y revisor hasta que el revisor apruebe»).

```csharp
Workflow w = AgentWorkflowBuilder
    .CreateGroupChatBuilderWith(agentes => new RoundRobinGroupChatManager(agentes, RevisorAprueba) { MaximumIterationCount = 6 })
    .AddParticipants([redactor, revisor])
    .Build();

static ValueTask<bool> RevisorAprueba(RoundRobinGroupChatManager gestor, IEnumerable<ChatMessage> historial, CancellationToken ct) =>
    ValueTask.FromResult(historial.LastOrDefault() is { AuthorName: "revisor" } ultimo && ultimo.Text.Contains("APROBADO", StringComparison.OrdinalIgnoreCase));
```

Con un modelo simulado, el revisor pidió un cambio la primera vez y aprobó la segunda: el chat terminó tras cuatro turnos, sin llegar al máximo. **Pon siempre `MaximumIterationCount`**: si el revisor nunca aprueba, es lo que evita un bucle caro.

`RoundRobinGroupChatManager` alterna en orden. Para elegir el siguiente según el contenido, hereda de `GroupChatManager`.

### Magentic

Un agente **coordinador** crea un plan, decide en cada ronda qué especialista trabaja y con qué instrucción, revisa el progreso y, al final, redacta la respuesta. Es el patrón más flexible y **el más caro**.

```csharp
Workflow w = AgentWorkflowBuilder
    .CreateMagenticBuilderWith(coordinador)
    .AddParticipants([envios, devoluciones, garantia])
    .WithMaxRounds(10)
    .WithResponseLanguage("español")
    .Build();
```

Lo que comprobamos con un modelo simulado guionizado:

- **Por defecto pide que una persona revise el plan** antes de empezar: llega un `RequestInfoEvent` con un `MagenticPlanReviewRequest`. Respóndelo con `revision.Approve()` o `revision.Revise("…")`, o desactívalo con `RequirePlanSignoff(false)`. Si no lo atiendes, el workflow se queda parado en `PendingRequests`.
- En cada ronda, el coordinador debe devolver un **JSON** con el estado («¿está resuelto?», «¿estamos en bucle?», «¿quién habla ahora?»). Si el modelo no devuelve JSON válido, el workflow avisa (`WorkflowWarningEvent`), reintenta y acaba **replanificando**. Con un modelo que no seguía el formato, una consulta sencilla hizo 17 llamadas sin resolverse. **Necesitas un modelo capaz**.
- Los avances llegan como `MagenticPlanCreatedEvent`, `MagenticProgressLedgerUpdatedEvent` y `MagenticReplannedEvent`. La respuesta final la escribe el coordinador.
- Las instrucciones del coordinador están en inglés; `WithResponseLanguage` pide que los textos se escriban en tu idioma. Puedes cambiarlas con `WithPromptOverrides` (experimental, MAAI001).
- Limita siempre el gasto con `WithMaxRounds`, `WithMaxStalls` y `WithMaxResets`.

### Cuál elegir

| Patrón | Cuándo | Coste | Previsible |
|---|---|---|---|
| Secuencial | Pasos fijos que se encadenan | Bajo | Mucho |
| Concurrente | Partes independientes, en paralelo | Medio (N llamadas a la vez) | Mucho |
| *Handoff* | Conversación que cambia de especialista | Bajo-medio | Medio |
| Chat en grupo | Iterar hasta un criterio | Medio, crece con los turnos | Medio |
| Magentic | Tareas abiertas con varios pasos que no conoces de antemano | Alto | Poco |

Empieza por el más sencillo que resuelva el problema. En atención al cliente, *handoff* suele bastar.

---

## 5. Cuándo no usar un workflow

No todo lo que tiene varios agentes necesita un workflow. Dos alternativas más simples:

**Orquestación en C#.** Si el flujo es fijo y corto, llama a los agentes desde tu código:

```csharp
AgentResponse borrador = await redactor.RunAsync(pregunta);
AgentResponse revision = await revisor.RunAsync($"Revisa: {borrador.Text}");
```

No tienes *checkpoints* ni eventos, pero tampoco nada nuevo que aprender.

**Agente como herramienta.** Un agente puede usar a otro como si fuera una herramienta; el modelo decide cuándo llamarlo:

```csharp
AIAgent principal = chatClient.AsAIAgent(
    instructions: "…",
    tools: [especialistaGarantia.AsAIFunction()]);
```

| Señal | Workflow |
|---|---|
| El proceso debe esperar a una persona o a un evento externo | Sí |
| Necesitas reanudar tras un fallo o un reinicio | Sí (*checkpoints* o documento 11) |
| Quieres ver y auditar cada paso | Sí (eventos, diagrama) |
| Son dos o tres llamadas fijas | No: C# normal |
| Un especialista que el modelo consulta a veces | No: agente como herramienta |

Los workflows también se pueden definir en **YAML** con `Microsoft.Agents.AI.Workflows.Declarative`, para que los edite alguien sin compilar. Consulta la [documentación de workflows declarativos](https://learn.microsoft.com/agent-framework/workflows/declarative); esta guía no lo cubre en detalle.

---

## 6. Labs

### `10-workflow-grafo`

El proceso de devoluciones de la sección 2, sin necesidad de modelo (si hay uno configurado, lo usa para redactar el mensaje al cliente).

1. `dotnet run`: procesa tres devoluciones. La de 59,90 € se aprueba sola, la de 45 días se rechaza y la de 599 € te pide aprobarla en la consola.
2. `dotnet run -- --pausar`: la tercera se queda esperando y el programa **termina**.
3. `dotnet run -- --reanudar=dev-1005`: otro proceso recupera el *checkpoint*, vuelve a recibir la petición y termina la devolución.
4. `dotnet run -- --diagrama`: pega la salida en un visor de Mermaid.
5. Cambia el límite de 100 € o añade una rama («producto abierto → revisar estado») y vuelve a ver el diagrama.

### `10-patrones-orquestacion`

`dotnet run -- --patron=secuencial` (o `=concurrente`, `=handoff`, `=grupo`, `=magentic`). Las opciones con valor se escriben con `=` (ver [labs/README.md](../labs/README.md#opciones-en-la-línea-de-comandos)). Necesita un modelo configurado (ver [labs/README.md](../labs/README.md)).

1. Compara la salida de `secuencial` y `concurrente`: ¿quién ve qué?
2. En `handoff`, escribe el caso y luego «¿y cuánto tarda el reembolso?». Quita `EnableReturnToPrevious()` y repite.
3. En `grupo`, cambia las instrucciones del revisor para que sea muy exigente y observa cómo actúa el límite de turnos.
4. En `magentic`, lee el plan antes de aprobarlo y pídele un cambio. Cuenta las llamadas al modelo (con el middleware del documento 03) y compáralas con `concurrente`.

> **Verificación de los labs:** compilan con las versiones indicadas. `10-workflow-grafo` se ejecutó sin modelo (mensaje con plantilla): ramas, aprobación en consola, pausa, reanudación en otro proceso y diagrama. Lo observado en la sección 4 se comprobó con modelos simulados. No se probó con modelos reales.

---

## Resumen

- Un **workflow** fija los pasos en el código; un agente los decide. Úsalos juntos: lógica determinista donde haya reglas y agentes donde haga falta lenguaje.
- Un workflow es un grafo de **ejecutores** (`Executor<TEntrada, TSalida>`) unidos por **aristas**, que pueden tener condiciones. **Constrúyelo en cada ejecución**.
- El **estado** se comparte entre ejecutores con un `scopeName` común y forma parte de los *checkpoints*.
- Un **puerto de petición** detiene el workflow hasta que una persona responde; con *checkpoints* se reanuda en otro proceso y la petición pendiente se vuelve a emitir.
- `AgentWorkflowBuilder` trae los cinco patrones. Elige el más sencillo: secuencial o concurrente para pasos fijos, *handoff* para conversaciones, chat en grupo para iterar, Magentic solo para tareas abiertas y con un modelo capaz.
- Limita siempre las iteraciones y rondas: es lo que separa un sistema multiagente de una factura sorpresa.

**Anterior:** [09 · Agent Harness y *skills*](09-harness-skills.md) · **Siguiente:** [11 · Agentes duraderos](11-agentes-duraderos.md)

## Para saber más

- [Workflows en Agent Framework (Microsoft Learn)](https://learn.microsoft.com/agent-framework/workflows/overview)
- [Estado compartido](https://learn.microsoft.com/agent-framework/workflows/state) y [*checkpoints*](https://learn.microsoft.com/agent-framework/workflows/checkpoints)
- [Persona en el bucle en workflows](https://learn.microsoft.com/agent-framework/workflows/human-in-the-loop)
- [Orquestación *handoff*](https://learn.microsoft.com/agent-framework/workflows/orchestrations/handoff) y [Magentic](https://learn.microsoft.com/agent-framework/workflows/orchestrations/magentic)
- [Visualizar workflows](https://learn.microsoft.com/agent-framework/workflows/visualization)
- [Ejemplos de workflows en .NET (GitHub)](https://github.com/microsoft/agent-framework/tree/main/dotnet/samples/03-workflows)
