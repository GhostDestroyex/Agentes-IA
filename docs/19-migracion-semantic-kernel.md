# 19 · Migración desde Semantic Kernel y AutoGen

> **Nivel:** Intermedio · **Requisitos previos:** [03](03-microsoft-extensions-ai.md), [04](04-herramientas.md), [05](05-primer-agente-sesiones.md), [10](10-workflows-orquestacion.md)
> **Última verificación:** 2026-12-15 · **.NET:** 10 · **Paquetes:** Microsoft.Agents.AI 1.29.0, Microsoft.SemanticKernel 1.83.0
> **Estado:** Agent Framework **GA** (1.x); Semantic Kernel 1.83.0 sigue publicándose, con sus orquestaciones de agentes en **preview** y el Process Framework en **alfa** · **Lab:** [`19-migracion-sk`](../labs/19-migracion-sk)

## Qué vas a aprender

- Qué relación hay entre Semantic Kernel, AutoGen y Agent Framework, y cuándo merece la pena migrar.
- La equivalencia de conceptos: kernel, plugins, filtros, plantillas, agentes, hilos, orquestaciones y memoria.
- Cómo migrar por fases, con Semantic Kernel y Agent Framework conviviendo en la misma aplicación.
- Qué se rompe sin avisar al mezclarlos, y cómo detectarlo.
- Cómo trasladar los conceptos de AutoGen, aunque su guía oficial sea solo para Python.

---

## 1. Por qué migrar, y cuándo no

**Agent Framework es el sucesor de Semantic Kernel y de AutoGen.** El README de Semantic Kernel lo presenta así, y las dos guías oficiales de migración están en la documentación de Agent Framework. Hereda las piezas que funcionaban (los agentes y los filtros de Semantic Kernel, las orquestaciones multiagente de AutoGen) sobre una base común: **Microsoft.Extensions.AI** ([03](03-microsoft-extensions-ai.md)).

| Situación | Recomendación |
|---|---|
| Proyecto nuevo | Agent Framework directamente |
| Aplicación con Semantic Kernel que funciona y no va a crecer | No hay prisa: Semantic Kernel sigue publicando versiones (1.83.0 en diciembre de 2026). Planifica la migración |
| Aplicación con Semantic Kernel que va a crecer en agentes, herramientas u orquestaciones | Migra por fases (sección 3): lo nuevo en Agent Framework, lo existente poco a poco |
| Uso de piezas de Semantic Kernel en preview o alfa (orquestaciones de agentes, Process Framework) | Migra antes: sus equivalentes en Agent Framework (workflows) son GA |
| Aplicación con AutoGen en .NET | Migra: los paquetes de AutoGen para .NET no llegaron a una versión estable (sección 6) |

**Lo que se gana:** un tipo de agente para todos los proveedores (`ChatClientAgent`), sesiones serializables, middleware en tres niveles, workflows con *checkpoints* y persona en el bucle, alojamiento con protocolos estándar (A2A, AG-UI, MCP, Responses) y telemetría con las convenciones GenAI.

---

## 2. Equivalencia de conceptos

### Semantic Kernel → Agent Framework

| Semantic Kernel | Agent Framework / Microsoft.Extensions.AI | Doc. |
|---|---|---|
| `Kernel` (contenedor de servicios, plugins y filtros) | No hay equivalente: `IChatClient` más la inyección de dependencias de .NET | [03](03-microsoft-extensions-ai.md) |
| `IChatCompletionService` | `IChatClient`. Adaptadores en los dos sentidos: `AsChatClient()` y `AsChatCompletionService()` | [03](03-microsoft-extensions-ai.md) |
| `ITextEmbeddingGenerationService` | `IEmbeddingGenerator<string, Embedding<float>>` | [07](07-rag.md) |
| `ChatHistory` | `List<ChatMessage>`, o la sesión del agente | [05](05-primer-agente-sesiones.md) |
| `PromptExecutionSettings`, `KernelArguments` | `ChatOptions`, `ChatClientAgentRunOptions` | [03](03-microsoft-extensions-ai.md), [05](05-primer-agente-sesiones.md) |
| Plugin con `[KernelFunction]` | Métodos normales con `[Description]` y `AIFunctionFactory.Create`; sin clase de plugin obligatoria | [04](04-herramientas.md) |
| `FunctionChoiceBehavior.Auto()` | El comportamiento por defecto de `ChatClientAgent` (invoca las herramientas solo) | [04](04-herramientas.md) |
| `FunctionChoiceBehavior.Required()` / `None()` | `ChatOptions.ToolMode` = `ChatToolMode.RequireAny` / `ChatToolMode.None` | [04](04-herramientas.md) |
| `IFunctionInvocationFilter`, `IAutoFunctionInvocationFilter` | Middleware de invocación de funciones del agente (`.Use(...)` con `FunctionInvocationContext`) | [05](05-primer-agente-sesiones.md) |
| `IPromptRenderFilter` | Middleware de ejecución del agente, o un `AIContextProvider` para añadir contexto | [05](05-primer-agente-sesiones.md), [06](06-contexto-memoria.md) |
| Plantillas de *prompts* (Handlebars, Liquid, Prompty) | Sin equivalente directo: instrucciones en C# (o renderiza la plantilla con Semantic Kernel y pasa el texto) | — |
| `ChatCompletionAgent`, `OpenAIAssistantAgent`, `AzureAIAgent`… | Un solo tipo, `ChatClientAgent`: `chatClient.AsAIAgent(...)` | [05](05-primer-agente-sesiones.md) |
| `AgentThread` (y sus tipos por proveedor) | `AgentSession`, que crea el propio agente: `await agent.CreateSessionAsync()` | [05](05-primer-agente-sesiones.md) |
| `InvokeAsync` / `InvokeStreamingAsync` | `RunAsync` (un `AgentResponse`) / `RunStreamingAsync` | [05](05-primer-agente-sesiones.md) |
| Orquestaciones de agentes (secuencial, concurrente, chat en grupo, *handoff*, Magentic; preview) | Orquestaciones de los workflows (GA) | [10](10-workflows-orquestacion.md) |
| Process Framework (alfa) | Workflows en grafo con *checkpoints*; agentes duraderos para procesos largos | [10](10-workflows-orquestacion.md), [11](11-agentes-duraderos.md) |
| Conectores de *vector store* | Microsoft.Extensions.VectorData (la misma abstracción) | [07](07-rag.md) |
| Memoria de agentes (búsqueda de texto, Mem0, *whiteboard*) | `AIContextProvider` | [06](06-contexto-memoria.md) |
| Telemetría de Semantic Kernel | `UseOpenTelemetry` en el cliente y en el agente (convenciones GenAI) | [15](15-observabilidad.md) |

### Antes y después

La guía oficial compara cada operación. Lo esencial, en una aplicación de chat con una herramienta:

```csharp
// ANTES · Semantic Kernel
IKernelBuilder constructor = Kernel.CreateBuilder();
constructor.AddOpenAIChatCompletion(modelo, clave);
constructor.Plugins.AddFromObject(new PluginPedidos(repositorio, cliente), "Pedidos");
Kernel kernel = constructor.Build();

ChatCompletionAgent agente = new()
{
    Name = "Asistente",
    Instructions = Instrucciones,
    Kernel = kernel,
    Arguments = new KernelArguments(new PromptExecutionSettings { FunctionChoiceBehavior = FunctionChoiceBehavior.Auto() }),
};

AgentThread hilo = new ChatHistoryAgentThread();
await foreach (AgentResponseItem<ChatMessageContent> respuesta in agente.InvokeAsync(pregunta, hilo))
{
    Console.WriteLine(respuesta.Message);
}
```

```csharp
// DESPUÉS · Agent Framework
AIAgent agente = chatClient.AsAIAgent(
    name: "Asistente",
    instructions: Instrucciones,
    tools: new HerramientasPedidos(repositorio, cliente).Crear());

AgentSession sesion = await agente.CreateSessionAsync();
AgentResponse respuesta = await agente.RunAsync(pregunta, sesion);
Console.WriteLine(respuesta.Text);
```

Lo que desaparece: el kernel, el atributo `[KernelFunction]`, los ajustes de ejecución para activar las herramientas y el tipo de hilo por proveedor.

---

## 3. Migrar por fases

Migrar todo de golpe es arriesgado: cambian el código, el comportamiento y la telemetría a la vez. Semantic Kernel y Agent Framework comparten Microsoft.Extensions.AI, así que **pueden convivir** en la misma aplicación:

```mermaid
flowchart LR
    F0["Fase 0<br/>Medir: evaluación<br/>y telemetría"] --> F1["Fase 1<br/>Lo nuevo, en<br/>Agent Framework"]
    F1 --> F2["Fase 2<br/>Agentes existentes a MAF,<br/>con los plugins sin cambios"]
    F2 --> F3["Fase 3<br/>Plugins a herramientas,<br/>filtros a middleware"]
    F3 --> F4["Fase 4<br/>Quitar Semantic Kernel"]
```

**Fase 0. Medir antes de tocar.** Un conjunto de evaluación ([16](16-evaluacion-pruebas.md)) con las preguntas reales y las herramientas esperadas. Es lo que dirá si la migración cambió el comportamiento.

**Fase 1. Lo nuevo, en Agent Framework.** Los agentes nuevos se escriben ya con Agent Framework. Si la aplicación solo tiene un `IChatCompletionService` registrado, `servicio.AsChatClient()` da el `IChatClient` que necesita el agente.

**Fase 2. Los agentes existentes, con los plugins sin cambios.** `KernelFunction` deriva de `AIFunction`: las funciones de un plugin se pasan como herramientas de un agente de Agent Framework. `WithKernel` las ata al kernel para que conserven sus servicios:

```csharp
List<AITool> funcionesDelKernel = kernel.Plugins
    .SelectMany(plugin => plugin)
    .Select(funcion => (AITool)funcion.WithKernel(kernel))
    .ToList();

AIAgent agente = chatClient.AsAIAgent(instructions: Instrucciones, tools: funcionesDelKernel);
```

Las herramientas se publican con el prefijo del plugin (`Pedidos_consultar_pedido`). Si tus instrucciones, evaluaciones o paneles usan los nombres de las funciones, revísalos.

**Fase 3. Plugins a herramientas y filtros a middleware.** Quita `[KernelFunction]` (deja `[Description]`), crea las funciones con `AIFunctionFactory.Create` y sustituye cada filtro por middleware del agente:

```csharp
AIAgent agente = chatClient
    .AsAIAgent(instructions: Instrucciones, tools: new HerramientasPedidos(repositorio, cliente).Crear())
    .AsBuilder()
    .Use(async (agente, contexto, siguiente, ct) =>   // el antiguo IFunctionInvocationFilter
    {
        auditoria.Registrar(contexto.Function.Name, contexto.Arguments);
        return await siguiente(contexto, ct);
    })
    .Build();
```

**Fase 4. Quitar Semantic Kernel.** Cuando nada usa el kernel, se eliminan los paquetes. Repite la evaluación de la fase 0 y compara.

---

## 4. Lo que se rompe sin avisar

Al mezclar los dos *frameworks*, algunas cosas compilan y funcionan, pero no hacen lo mismo que antes:

| Qué | Qué pasa | Qué hacer |
|---|---|---|
| **Filtros de Semantic Kernel** | Cuando un agente de Agent Framework invoca una función del kernel, **los filtros del kernel no se ejecutan**, ni siquiera con `WithKernel`. El lab lo demuestra: la auditoría queda vacía | Antes de la fase 2, pasa a middleware del agente todo filtro que sea de seguridad o de auditoría |
| **Nombres de las herramientas** | `Plugin_funcion` en lugar del nombre de la función | Revisa instrucciones, evaluaciones y alertas que usen los nombres |
| **Tipos con el mismo nombre** | `FunctionCallContent`, `FunctionResultContent` y `FunctionInvocationContext` existen en los dos espacios de nombres (CS0104) | Alias (`using FunctionCallContent = Microsoft.Extensions.AI.FunctionCallContent;`) o nombres completos |
| **Agentes de Semantic Kernel sobre un `IChatClient`** | En nuestra prueba, un `ChatCompletionAgent` sobre `IChatClient.AsChatCompletionService()` recibió la llamada a la función con el nombre `Pedidos_consultar_pedido`, sin plugin, y no la ejecutó | Migra el agente a Agent Framework en lugar de adaptar el modelo hacia atrás |
| **Telemetría** | Los nombres de las trazas y atributos cambian (convenciones GenAI) | Actualiza paneles y alertas en la misma fase ([15](15-observabilidad.md)) |
| **Hilos guardados** | Un `AgentThread` serializado no se lee como `AgentSession` | Decide si migras las conversaciones abiertas o las dejas terminar en el sistema antiguo |

> **Por qué importa el primero.** Muchas aplicaciones usan filtros de Semantic Kernel para cosas que no pueden fallar en silencio: pedir aprobación, ocultar datos personales o registrar quién hizo qué. Si en la fase 2 las funciones pasan a un agente de Agent Framework, esos controles dejan de aplicarse sin ningún error. Reproduce cada filtro como middleware y pruébalo.

---

## 5. Evaluar la migración

La migración no debería cambiar lo que hace el asistente, pero cambia muchas piezas por debajo: la forma de enviar herramientas, el historial y las opciones por defecto. Comprueba con datos:

1. **Mismo conjunto de evaluación, antes y después** ([16](16-evaluacion-pruebas.md)): herramientas llamadas, argumentos y calidad de las respuestas.
2. **Mismas trazas clave** ([15](15-observabilidad.md)): número de llamadas al modelo por turno y tokens. Una diferencia grande indica que cambió algo del contexto (instrucciones duplicadas, herramientas de más).
3. **Mismos controles**: una prueba por cada filtro migrado a middleware (por ejemplo, que la auditoría registra cada herramienta).

---

## 6. Desde AutoGen

La [guía oficial de migración desde AutoGen](https://learn.microsoft.com/agent-framework/migration-guide/from-autogen) está escrita para **Python**. En .NET, AutoGen no llegó a una versión estable: `AutoGen.Core` se quedó en 0.2.3 y `Microsoft.AutoGen.Core` en 0.4.0-dev (consultados en NuGet el 14 de diciembre de 2026). Si tienes un prototipo de AutoGen en .NET (o en Python y lo vas a pasar a .NET), lo práctico es trasladar los **conceptos**:

| AutoGen | Agent Framework | Doc. |
|---|---|---|
| Clientes de modelo (`OpenAIChatCompletionClient`…) | `IChatClient` de cualquier proveedor | [03](03-microsoft-extensions-ai.md) |
| `AssistantAgent` | `ChatClientAgent` (`AsAIAgent`) | [05](05-primer-agente-sesiones.md) |
| `FunctionTool` | `AIFunction` (`AIFunctionFactory.Create`) | [04](04-herramientas.md) |
| `McpWorkbench` | Herramientas de un cliente MCP | [08](08-mcp.md) |
| `AgentTool` (un agente como herramienta) | `agente.AsAIFunction()` | [06](06-contexto-memoria.md), [10](10-workflows-orquestacion.md) |
| `RoundRobinGroupChat`, `SelectorGroupChat` | Chat en grupo de los workflows | [10](10-workflows-orquestacion.md) |
| `MagenticOneGroupChat` | Orquestación Magentic | [10](10-workflows-orquestacion.md) |
| `Swarm` (traspasos entre agentes) | Orquestación *handoff* | [10](10-workflows-orquestacion.md) |
| `GraphFlow` | Workflow en grafo (ejecutores y aristas) | [10](10-workflows-orquestacion.md) |
| `UserProxyAgent`, intervención humana | Aprobaciones de herramientas y puertos de petición de los workflows | [04](04-herramientas.md), [10](10-workflows-orquestacion.md) |
| `save_state` / `load_state` | Sesiones serializables y *checkpoints* de los workflows | [05](05-primer-agente-sesiones.md), [10](10-workflows-orquestacion.md) |
| Runtime distribuido de AutoGen Core (agentes como actores) | A2A entre servicios; agentes duraderos para procesos largos | [11](11-agentes-duraderos.md), [12](12-a2a-interoperabilidad.md) |

La diferencia de fondo: AutoGen orquesta con **conversaciones** entre agentes y Agent Framework con **workflows** explícitos (grafo, ejecutores, eventos). Los patrones de chat en grupo siguen existiendo, pero lo habitual en Agent Framework es dibujar el flujo. Así es más fácil de probar, de reanudar y de explicar.

---

## 7. Lab

El lab [`19-migracion-sk`](../labs/19-migracion-sk) recorre las fases con el plugin de pedidos de Casa Kilovatio:

```powershell
cd labs/19-migracion-sk
dotnet run -- --simulado
```

| Paso | Qué hace | Qué observar |
|---|---|---|
| 1. Antes | Kernel con el plugin `Pedidos` y un filtro de auditoría; invocación directa de la función | La auditoría registra `Pedidos.consultar_pedido` |
| 2. Coexistencia | Un agente de Agent Framework usa las funciones del kernel sin cambiarlas | La respuesta es correcta, las herramientas llevan prefijo y **la auditoría de Semantic Kernel queda vacía** |
| 3. Migrado | Herramientas nativas y la auditoría como middleware del agente | La auditoría vuelve a registrar la herramienta |

Ejercicios:

1. Ejecuta sin `--simulado` con tu modelo y comprueba que los pasos 2 y 3 responden lo mismo (el paso 1 no llama al modelo).
2. Añade al plugin una función `cancelar_pedido` y protégela con un filtro de Semantic Kernel que la bloquee. En el paso 2, ¿se bloquea? (Hazlo con tu modelo: el simulado no la llama.) Reprodúcelo en el paso 3 con `ApprovalRequiredAIFunction` ([04](04-herramientas.md)).
3. Cambia las instrucciones para que mencionen `consultar_pedido` por su nombre y observa qué pasa en el paso 2 con el nombre con prefijo.

> **Verificación del lab:** ejecutado con el modelo simulado: los tres pasos, incluido que el filtro de Semantic Kernel no se ejecuta cuando la función la invoca un agente de Agent Framework (comprobado también con `kernel.InvokeAsync`, donde sí se ejecuta). Los fragmentos «antes» de Semantic Kernel (`ChatCompletionAgent`, `InvokeAsync`) se compilaron con Semantic Kernel 1.83.0, pero el agente de Semantic Kernel no se ejecutó con el modelo simulado (ver la sección 4). No se probó con modelos reales.

---

## Resumen

- Agent Framework es el sucesor de Semantic Kernel y de AutoGen, sobre Microsoft.Extensions.AI. Semantic Kernel sigue publicando versiones: migra con un plan, no con prisa, salvo que uses sus piezas en preview o alfa.
- El kernel desaparece: `IChatClient`, inyección de dependencias, herramientas como `AIFunction`, un único `ChatClientAgent` y `AgentSession`.
- Migra por fases: mide, escribe lo nuevo en Agent Framework, reutiliza los plugins (`KernelFunction` es un `AIFunction`) y después pásalos a herramientas y middleware.
- **Los filtros de Semantic Kernel no se ejecutan** cuando un agente de Agent Framework invoca sus funciones: migra antes los filtros de seguridad y auditoría.
- Desde AutoGen, traslada los conceptos: chat en grupo, Magentic, *handoff* y `GraphFlow` tienen equivalentes en los workflows.

**Anterior:** [18 · Rendimiento y costes](18-rendimiento-costes.md) · **Siguiente:** [Anexo A · Paquetes NuGet](../anexos/A-paquetes-nuget.md)

## Para saber más

- [Guía de migración desde Semantic Kernel (Microsoft Learn)](https://learn.microsoft.com/agent-framework/migration-guide/from-semantic-kernel)
- [Guía de migración desde AutoGen (Python)](https://learn.microsoft.com/agent-framework/migration-guide/from-autogen)
- [Semantic Kernel y Microsoft Agent Framework (blog de Agent Framework)](https://devblogs.microsoft.com/agent-framework/semantic-kernel-and-microsoft-agent-framework/)
- [Repositorio de Agent Framework](https://github.com/microsoft/agent-framework)
