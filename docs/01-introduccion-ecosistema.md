# 01 · Introducción y mapa del ecosistema .NET para IA

> **Nivel:** Básico · **Requisitos previos:** ninguno
> **Última verificación:** 2026-12-15 · **.NET:** 10 / 11 · **Paquetes:** Microsoft.Extensions.AI 11.1.0, Microsoft.Agents.AI 1.29.0, ModelContextProtocol 2.4.1
> **Estado de las APIs:** GA salvo donde se indique · **Labs:** ninguno (el código de este documento se ha compilado con las versiones indicadas)

## Qué vas a aprender

- Qué es un agente de IA y en qué se diferencia de un chat con un modelo.
- Los cuatro niveles de complejidad, del más simple al multiagente, y cuándo usar cada uno.
- Qué piezas forman hoy la pila de IA de .NET y cómo encajan entre sí.
- Cómo usar cualquier proveedor de modelos con el mismo código.
- Qué pasa con Semantic Kernel y AutoGen.
- Cómo elegir la tecnología adecuada para cada caso.

---

## 1. Qué es un agente

Un **agente de IA** es un programa que usa un modelo de lenguaje para **decidir qué hacer** a fin de cumplir un objetivo. Para ello puede usar **herramientas** (funciones, APIs, bases de datos) y repite el ciclo hasta terminar la tarea.

La diferencia con un chat normal está en esa decisión. En un chat, el modelo solo genera texto. En un agente, el modelo elige qué herramienta usar, con qué datos, y qué hacer con el resultado.

### El ciclo de un agente

```mermaid
flowchart LR
    U([Petición del usuario]) --> M{Modelo:<br/>¿qué hago?}
    M -- Necesito datos<br/>o actuar --> H[Ejecutar herramienta]
    H -- Resultado --> M
    M -- Ya puedo<br/>responder --> R([Respuesta])
```

1. El agente recibe una petición junto con su **contexto**: instrucciones, historial y datos relevantes.
2. El modelo decide si puede responder ya o si necesita usar una herramienta.
3. Si usa una herramienta, el programa la ejecuta y devuelve el resultado al modelo.
4. El ciclo se repite hasta que el modelo tiene lo necesario para responder.

### Componentes

| Componente | Qué es | Ejemplo en un asistente de clientes |
|---|---|---|
| **Modelo** | El modelo de lenguaje que razona y decide | Un modelo de OpenAI, Anthropic, Google o uno local |
| **Instrucciones** | El papel, las reglas y los límites del agente | «Eres el asistente de una tienda online. Nunca prometas reembolsos sin confirmación.» |
| **Herramientas** | Funciones que el agente puede invocar | `ConsultarPedido`, `CancelarPedido`, `AbrirIncidencia` |
| **Contexto y memoria** | Lo que el agente sabe en cada momento: la conversación, datos recuperados y recuerdos de otras sesiones | El historial del chat, las políticas de devolución, las preferencias del cliente |
| **Sesión** | El estado de una conversación concreta, que se puede guardar y retomar | La conversación de un cliente que vuelve al día siguiente |

### Qué no es un agente

- **Un chat sin herramientas.** Si el modelo solo genera texto a partir de lo que le das, es una llamada a un modelo, no un agente.
- **Un proceso con pasos fijos.** Si el orden de los pasos está escrito en el código y el modelo solo rellena huecos, es un *workflow*. Puede contener agentes, pero las decisiones las toma tu código.

Las dos cosas son útiles, y a menudo son **mejor opción** que un agente: son más baratas, más rápidas y más predecibles.

---

## 2. Cuatro niveles: del modelo al sistema multiagente

La regla más importante de esta guía es **empezar por el nivel más simple que resuelva el problema**. Cada nivel añade capacidad, pero también coste, latencia y comportamientos menos predecibles.

| Nivel | Qué es | Úsalo cuando… | Pieza de .NET |
|---|---|---|---|
| **1. Llamada al modelo** | Envías un mensaje y recibes una respuesta | Resumir, clasificar, traducir, extraer datos | `IChatClient` (Microsoft.Extensions.AI) |
| **2. Modelo con herramientas** | El modelo puede invocar funciones tuyas | Responder con datos reales o ejecutar una acción concreta | `IChatClient` + `UseFunctionInvocation()` |
| **3. Agente** | Modelo, instrucciones, herramientas y sesión con un ciclo de decisión | Conversaciones de varios turnos y tareas abiertas donde el camino no se conoce de antemano | `AIAgent` (Microsoft Agent Framework) |
| **4. Workflow o multiagente** | Varios pasos o agentes coordinados | Procesos con etapas, especialistas, aprobaciones humanas o tareas largas | Workflows y orquestaciones de Agent Framework |

### Los tres primeros niveles en código

El siguiente ejemplo muestra los niveles 1 a 3 con el mismo modelo. Usa OpenAI, pero **solo cambia la creación del cliente** para usar otro proveedor (ver la [sección 4](#4-proveedores-de-modelos)).

```csharp
using System.ComponentModel;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI;

// La clave y el modelo vienen de la configuración, nunca del código.
string apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY")!;
string modelo = Environment.GetEnvironmentVariable("OPENAI_MODEL")!;

// Nivel 1: llamada directa al modelo
IChatClient chatClient = new OpenAIClient(apiKey)
    .GetChatClient(modelo)
    .AsIChatClient();

ChatResponse respuesta = await chatClient.GetResponseAsync("¿Qué es un agente de IA?");
Console.WriteLine(respuesta.Text);

// Nivel 2: el modelo puede usar herramientas
IChatClient conHerramientas = chatClient.AsBuilder()
    .UseFunctionInvocation()   // ejecuta las herramientas que pida el modelo
    .Build();

var opciones = new ChatOptions { Tools = [AIFunctionFactory.Create(ConsultarPedido, name: "ConsultarPedido")] };
ChatResponse r2 = await conHerramientas.GetResponseAsync("¿Dónde está mi pedido 1234?", opciones);
Console.WriteLine(r2.Text);

// Nivel 3: agente con instrucciones, herramientas y sesión
AIAgent agente = chatClient.AsAIAgent(
    instructions: "Eres el asistente de atención al cliente de una tienda online.",
    name: "AsistenteClientes",
    tools: [AIFunctionFactory.Create(ConsultarPedido, name: "ConsultarPedido")]);

AgentSession sesion = await agente.CreateSessionAsync();

AgentResponse r3 = await agente.RunAsync("¿Dónde está mi pedido 1234?", sesion);
Console.WriteLine(r3.Text);

// La sesión recuerda el turno anterior: «¿Y cuándo llegará?» se refiere al pedido 1234.
await foreach (AgentResponseUpdate update in agente.RunStreamingAsync("¿Y cuándo llegará?", sesion))
{
    Console.Write(update.Text);
}

[Description("Devuelve el estado de un pedido a partir de su número.")]
static string ConsultarPedido([Description("Número del pedido")] string numeroPedido)
    => $"El pedido {numeroPedido} está en reparto.";
```

Paquetes: `Microsoft.Agents.AI` y `Microsoft.Extensions.AI.OpenAI`.

Fíjate en tres cosas:

- **El nivel 3 se construye sobre el 1.** El agente envuelve el mismo `IChatClient`. Todo lo que aprendas de Microsoft.Extensions.AI sirve para los agentes.
- **Las descripciones importan.** El modelo decide si usa `ConsultarPedido` leyendo su `[Description]`. Una mala descripción produce un agente que no usa sus herramientas o las usa mal (documento 04).
- **La sesión es la memoria de la conversación.** Sin ella, cada llamada empieza de cero (documento 05).

---

## 3. La pila de IA de .NET

Desde 2026, Microsoft organiza la IA en .NET como un conjunto de capas que se apoyan unas en otras. Cada capa se puede usar por separado.

```mermaid
flowchart TB
    subgraph APP["Tu aplicación"]
        UI["Interfaces<br/>Blazor · AG-UI"]
        OPS["Operación<br/>Aspire · OpenTelemetry · Evaluation"]
    end
    subgraph MAF["Microsoft Agent Framework"]
        AG["Agentes<br/>ChatClientAgent · HarnessAgent"]
        WF["Workflows y orquestación<br/>multiagente"]
        HOST["Hosting<br/>ASP.NET Core · Durable · Foundry"]
    end
    subgraph PROT["Protocolos"]
        MCP["MCP<br/>herramientas"]
        A2A["A2A<br/>agente ↔ agente"]
    end
    subgraph DATA["Datos"]
        VD["VectorData"]
        DI["DataIngestion"]
    end
    MEAI["Microsoft.Extensions.AI<br/>IChatClient · IEmbeddingGenerator · middleware"]
    PROV["Proveedores<br/>OpenAI · Azure · Anthropic · Google · locales"]

    APP --> MAF
    MAF --> PROT
    MAF --> DATA
    MAF --> MEAI
    DATA --> MEAI
    MEAI --> PROV
```

### 3.1 Microsoft.Extensions.AI: la base

Es la capa sobre la que se construye todo lo demás. Define **abstracciones comunes** para hablar con cualquier modelo:

- **`IChatClient`:** enviar mensajes y recibir respuestas, con *streaming*, herramientas y salida estructurada.
- **`IEmbeddingGenerator`:** convertir texto en vectores para búsquedas semánticas.
- **Pipeline de middleware:** capas reutilizables alrededor del cliente: invocación de herramientas, caché, registro y trazas con OpenTelemetry.

Se divide en dos paquetes. `Microsoft.Extensions.AI.Abstractions` contiene las interfaces y es lo que implementan los proveedores. `Microsoft.Extensions.AI` contiene el middleware y las utilidades. → **Documento 03.**

### 3.2 Datos: VectorData y DataIngestion

Para que un agente responda con **tus** datos (políticas, manuales, catálogos) se usa RAG (*Retrieval-Augmented Generation*):

- **`Microsoft.Extensions.VectorData`:** una abstracción común para bases de datos vectoriales (Azure AI Search, Qdrant, PostgreSQL, SQL Server, en memoria…). **GA.**
- **`Microsoft.Extensions.DataIngestion`:** leer documentos, trocearlos y enriquecerlos antes de guardarlos. **Preview.**

→ **Documento 07.**

### 3.3 MCP: herramientas estándar

**Model Context Protocol** es un estándar abierto para exponer herramientas, recursos y *prompts* a cualquier agente, de cualquier fabricante. En vez de programar cada integración dentro del agente, publicas un **servidor MCP** y cualquier agente compatible puede usarlo.

El SDK oficial de C# es `ModelContextProtocol` (versión 2.x). Implementa la especificación de julio de 2026, cuyo núcleo **no tiene estado**: ya no hay sesiones de protocolo. → **Documento 08.**

### 3.4 Microsoft Agent Framework: agentes y workflows

Es el framework de Microsoft para construir agentes en .NET y Python. Alcanzó la **versión 1.0 en abril de 2026** y sustituye a Semantic Kernel y AutoGen. Sus piezas principales:

| Pieza | Para qué sirve | Documento |
|---|---|---|
| `AIAgent` / `ChatClientAgent` | El agente básico: un `IChatClient` con instrucciones, herramientas y sesión | 05 |
| Sesiones (`AgentSession`) | Guardar y retomar conversaciones | 05 |
| *Context providers* y compactación | Memoria a largo plazo y control del tamaño del contexto | 06 |
| `HarnessAgent` | Agente preparado para tareas largas: *skills*, shell, planificación, aprobaciones y agentes en segundo plano (GA; el shell, en preview) | 09 |
| Workflows | Procesos en grafo con pasos tipados, *checkpoints* y aprobaciones humanas | 10 |
| Orquestaciones | Patrones multiagente: secuencial, concurrente, *handoff*, *group chat* y *magentic* | 10 |
| Durable Extension | Agentes y workflows que sobreviven a reinicios y esperan días sin consumir recursos | 11 |
| Hosting | Exponer agentes por HTTP, A2A o AG-UI, o desplegarlos en Microsoft Foundry | 12, 13, 14 |

El paquete principal es `Microsoft.Agents.AI`. Los workflows están en `Microsoft.Agents.AI.Workflows`, y cada proveedor o forma de hosting tiene su propio paquete.

### 3.5 Protocolos entre agentes y con la interfaz

- **A2A (*Agent-to-Agent*):** permite que agentes de distintos fabricantes se descubran y se llamen entre sí. En Agent Framework, el cliente está en **Release Candidate** y el hosting en **preview**. → **Documento 12.**
- **AG-UI (*Agent-User Interaction*):** define cómo un agente envía a la interfaz su texto, sus llamadas a herramientas y sus peticiones de aprobación. El SDK de .NET ya está en versión 1.0; la integración con Agent Framework sigue en **preview**. → **Documento 13.**

### 3.6 Operación: lo que hace falta en producción

| Pieza | Para qué sirve | Documento |
|---|---|---|
| **Aspire** (versión 17) | Orquestar la aplicación en local, ver trazas de IA en su panel y desplegar | 02, 14, 15 |
| **OpenTelemetry** | Trazas y métricas de cada llamada al modelo y a las herramientas | 15 |
| **Microsoft.Extensions.AI.Evaluation** | Medir la calidad y la seguridad de las respuestas | 16 |
| **Microsoft Foundry** | Alojar agentes gestionados (*Hosted Agents*) y modelos en Azure | 14 |

---

## 4. Proveedores de modelos

Gracias a `IChatClient`, **el resto del código no depende del proveedor**. Solo cambia cómo se crea el cliente.

| Proveedor | Paquete | Notas |
|---|---|---|
| **OpenAI** | `Microsoft.Extensions.AI.OpenAI` (usa el SDK `OpenAI`) | `AsIChatClient()` sobre el cliente de chat |
| **Azure OpenAI / Microsoft Foundry** | `OpenAI` + `Microsoft.Extensions.AI.OpenAI`, con el endpoint `/openai/v1/` | Autenticación con Microsoft Entra ID recomendada. `Azure.AI.OpenAI` ya no hace falta |
| **Anthropic** | `Anthropic` (SDK oficial) | `AsIChatClient(modelo, maxTokens)`. Agent Framework tiene además `Microsoft.Agents.AI.Anthropic` |
| **Google Gemini / Vertex AI** | `Google.GenAI` (SDK oficial) | `AsIChatClient()`. Alternativa para aplicaciones con varios proveedores: `Google.Cloud.VertexAI.Extensions` (beta) |
| **GitHub Models** | `Microsoft.Extensions.AI.OpenAI` | API compatible con OpenAI. Útil para pruebas gratuitas con límites |
| **Ollama** (local) | `OllamaSharp` | Implementa `IChatClient`. El antiguo `Microsoft.Extensions.AI.Ollama` está deprecado: no lo uses |
| **Foundry Local** (local) | `Microsoft.AI.Foundry.Local` | Descarga y ejecuta modelos en local; expone una API compatible con OpenAI |

### Lo que la abstracción no oculta

Usar la misma interfaz no hace que todos los modelos se comporten igual. Al cambiar de proveedor, revisa:

- **Calidad con herramientas:** no todos los modelos eligen y rellenan herramientas igual de bien.
- **Funciones propias del proveedor:** búsqueda web, intérprete de código o servidores MCP alojados solo existen en algunos.
- ***Prompt caching*:** cada proveedor lo aplica a su manera, y afecta mucho al coste.
- **Salida estructurada y límites:** tamaño de contexto, límites de peticiones y formatos admitidos.

La guía señala en cada documento lo que depende del proveedor. → **Documentos 02 y 03.**

---

## 5. Semantic Kernel y AutoGen

Hasta 2025, las opciones de Microsoft para crear agentes eran **Semantic Kernel** y **AutoGen**. Ambos se han unificado en **Microsoft Agent Framework**, creado por los mismos equipos.

- **Estado:** los dos están en **mantenimiento**. Reciben correcciones de errores y de seguridad, pero no funciones nuevas.
- **Soporte:** Microsoft se comprometió a mantener Semantic Kernel al menos un año después de la versión 1.0 de Agent Framework (abril de 2026) y mientras siga teniendo un uso significativo.
- **Qué hacer:**
  - **Proyectos nuevos:** Agent Framework.
  - **Proyectos existentes:** pueden seguir con Semantic Kernel, pero conviene planificar la migración en la próxima refactorización. → **Documento 19.**

Encontrarás mucho contenido en internet sobre Semantic Kernel. Los conceptos (plugins, funciones, filtros) siguen siendo útiles, pero **los nombres de las APIs no coinciden** con los de Agent Framework.

---

## 6. Cómo elegir la tecnología

```mermaid
flowchart TD
    A[¿Qué necesitas?] --> B{¿El modelo necesita<br/>datos o acciones<br/>de tu sistema?}
    B -- No --> L1["Nivel 1: IChatClient"]
    B -- Sí --> C{¿Es una conversación<br/>de varios turnos o una<br/>tarea abierta?}
    C -- No --> L2["Nivel 2: IChatClient<br/>+ herramientas"]
    C -- Sí --> D{¿Hay varios pasos,<br/>especialistas o<br/>aprobaciones humanas?}
    D -- No --> L3["Nivel 3: un agente<br/>(AIAgent)"]
    D -- Sí --> E{¿El proceso dura<br/>horas o días?}
    E -- No --> L4["Nivel 4: workflow u<br/>orquestación"]
    E -- Sí --> L5["Nivel 4 + Durable<br/>Extension"]
```

Y, de forma transversal:

| Si además necesitas… | Usa | Documento |
|---|---|---|
| Que responda con tus documentos | RAG con VectorData y DataIngestion | 07 |
| Reutilizar herramientas entre agentes o aplicaciones | Un servidor MCP | 08 |
| Que agentes de otros equipos o fabricantes lo llamen | A2A | 12 |
| Una interfaz web con *streaming* y aprobaciones | AG-UI y Blazor | 13 |
| Conversaciones largas sin disparar el coste | Compactación y memoria | 06 |

---

## 7. Estado de madurez (diciembre de 2026)

Las versiones se consultaron en NuGet el 15 de diciembre de 2026; las preview aparecen abreviadas (la versión exacta está en el [anexo A](../anexos/A-paquetes-nuget.md)). **GA** significa versión estable y lista para producción. **RC** significa versión candidata: la API está casi cerrada. **Preview** significa que la API puede cambiar.

| Pieza | Paquete principal | Versión | Estado |
|---|---|---|---|
| Microsoft.Extensions.AI | `Microsoft.Extensions.AI` | 11.1.0 | GA |
| VectorData | `Microsoft.Extensions.VectorData.Abstractions` | 11.1.0 | GA |
| DataIngestion | `Microsoft.Extensions.DataIngestion` | 11.1.0-preview | Preview |
| Evaluation | `Microsoft.Extensions.AI.Evaluation` | 11.1.0 | GA (evaluadores de agentes experimentales) |
| Agent Framework | `Microsoft.Agents.AI` | 1.29.0 | GA |
| Workflows | `Microsoft.Agents.AI.Workflows` | 1.29.0 | GA |
| Durable Extension | `Microsoft.Agents.AI.DurableTask` | 1.16.1 | GA (noviembre de 2026) |
| A2A (cliente) | `Microsoft.Agents.AI.A2A` | 1.29.0-rc1 | RC |
| A2A (hosting) | `Microsoft.Agents.AI.Hosting.A2A.AspNetCore` | 1.29.0-preview | Preview |
| AG-UI en Agent Framework | `Microsoft.Agents.AI.Hosting.AGUI.AspNetCore` | 1.29.0-preview | Preview |
| AG-UI SDK | `AGUI.Server` / `AGUI.Client` | 1.0.1 | GA |
| Foundry Hosted Agents | `Microsoft.Agents.AI.Foundry.Hosting` | 1.29.0-preview | Servicio GA, paquete en preview |
| Componentes de IA para Blazor | `Microsoft.AspNetCore.Components.AI` | 0.1.0-preview.1 | Preview (.NET 11) |
| MCP C# SDK | `ModelContextProtocol` | 2.4.1 | GA |
| Aspire | `Aspire.Hosting.AppHost` | 17.0.1 | GA |
| Semantic Kernel | `Microsoft.SemanticKernel` | 1.83.0 | GA (en mantenimiento) |

El [anexo A](../anexos/A-paquetes-nuget.md) recoge todos los paquetes de la guía, con su versión y estado.

> **Verificación:** el código de la sección 2 compila con las versiones indicadas. No se ejecutó con modelos reales ni hacen falta claves para compilarlo.

---

## Resumen

- Un **agente** es un modelo que decide qué herramientas usar para cumplir un objetivo, dentro de un ciclo que se repite hasta terminar.
- Hay **cuatro niveles**: llamada al modelo, modelo con herramientas, agente, y workflow o multiagente. Empieza siempre por el más simple que funcione.
- La pila de .NET se apoya en **Microsoft.Extensions.AI**. Sobre ella están **MCP** para las herramientas y **Microsoft Agent Framework** para los agentes y los workflows.
- Con `IChatClient` puedes usar **cualquier proveedor** sin cambiar el resto del código, pero los modelos no se comportan igual.
- **Semantic Kernel y AutoGen** están en mantenimiento. Para proyectos nuevos, usa Agent Framework.

**Anterior:** [Índice](../README.md) · **Siguiente:** [02 · Preparación del entorno](02-entorno.md)

## Para saber más

- [Ecosistema de IA en .NET (Microsoft Learn)](https://learn.microsoft.com/dotnet/ai/dotnet-ai-ecosystem)
- [Microsoft.Extensions.AI (Microsoft Learn)](https://learn.microsoft.com/dotnet/ai/microsoft-extensions-ai)
- [Microsoft Agent Framework (Microsoft Learn)](https://learn.microsoft.com/agent-framework/overview/)
- [Repositorio de Microsoft Agent Framework](https://github.com/microsoft/agent-framework)
- [Especificación de Model Context Protocol](https://modelcontextprotocol.io/specification)
- [SDK de MCP para C#](https://github.com/modelcontextprotocol/csharp-sdk)
- [Semantic Kernel y Microsoft Agent Framework (anuncio)](https://devblogs.microsoft.com/semantic-kernel/semantic-kernel-and-microsoft-agent-framework/)
