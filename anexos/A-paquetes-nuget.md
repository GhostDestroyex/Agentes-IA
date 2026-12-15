# Anexo A · Paquetes NuGet y estado

> **Última verificación:** 2026-12-15, con la API de NuGet (`api.nuget.org`) · **.NET:** 10

Esta tabla recoge los paquetes que usa o menciona la guía, la versión con la que se escribió y su **estado** en esa fecha. Los paquetes de IA cambian cada pocas semanas: antes de empezar un proyecto, comprueba las versiones actuales (sección 3).

**Estados:**

| Estado | Qué significa | ¿En producción? |
|---|---|---|
| **GA** | Versión estable (sin sufijo `-preview`, `-rc` ni `-alpha`). Cambios incompatibles solo en versiones mayores | Sí |
| **RC** | Versión candidata: la API está casi cerrada | Con cuidado; fija la versión |
| **Preview** | La API puede cambiar entre versiones | Solo si aceptas adaptar el código al actualizar |
| **Alfa** | Primeras versiones; puede cambiar mucho o desaparecer | No |
| **Experimental** | Una API concreta dentro de un paquete GA, marcada con un aviso (`MEAI001`, `MAAI001`…) | Igual que preview, solo para esa API |

---

## 1. Paquetes

### Microsoft.Extensions.AI

| Paquete | Versión | Estado | Para qué | Doc. |
|---|---|---|---|---|
| `Microsoft.Extensions.AI.Abstractions` | 11.1.0 | GA | `IChatClient`, `IEmbeddingGenerator`, mensajes y contenidos | [03](../docs/03-microsoft-extensions-ai.md) |
| `Microsoft.Extensions.AI` | 11.1.0 | GA | Pipeline de middleware: invocación de funciones, caché, telemetría, registro | [03](../docs/03-microsoft-extensions-ai.md) |
| `Microsoft.Extensions.AI.OpenAI` | 11.1.0 | GA | Adaptador del SDK de OpenAI a `IChatClient` | [03](../docs/03-microsoft-extensions-ai.md) |
| `Microsoft.Extensions.AI.Evaluation` | 11.1.0 | GA | Base de la evaluación | [16](../docs/16-evaluacion-pruebas.md) |
| `Microsoft.Extensions.AI.Evaluation.Quality` | 11.1.0 | GA | Evaluadores de calidad (los de agentes, experimentales: `AIEVAL001`) | [16](../docs/16-evaluacion-pruebas.md) |
| `Microsoft.Extensions.AI.Evaluation.Reporting` | 11.1.0 | GA | Caché de respuestas e informes en disco | [16](../docs/16-evaluacion-pruebas.md) |
| `Microsoft.Extensions.AI.Evaluation.Reporting.Azure` | 11.1.0 | GA | Almacén de resultados y caché en Azure Storage | [16](../docs/16-evaluacion-pruebas.md) |
| `Microsoft.Extensions.AI.Evaluation.Console` | 11.1.0 | GA | Herramienta `dotnet aieval` (informes HTML) | [16](../docs/16-evaluacion-pruebas.md) |
| `Microsoft.Extensions.AI.Evaluation.Safety` | 11.1.0-preview.1.26607.12 | Preview | Evaluadores de seguridad (servicio de Foundry) | [16](../docs/16-evaluacion-pruebas.md) |
| `Microsoft.Extensions.AI.Evaluation.NLP` | 11.1.0-preview.1.26607.12 | Preview | Métricas clásicas (BLEU, F1…) | [16](../docs/16-evaluacion-pruebas.md) |
| `Microsoft.Extensions.AI.Templates` | 11.1.0-preview.3.26607.12 | Preview | Plantillas de proyecto (`dotnet new aichatweb`…) | [02](../docs/02-entorno.md) |
| `Microsoft.Extensions.VectorData.Abstractions` | 11.1.0 | GA | Abstracción de bases de datos vectoriales | [07](../docs/07-rag.md) |
| `Microsoft.Extensions.DataIngestion` | 11.1.0-preview.1.26607.12 | Preview | Ingesta y troceado de documentos | [07](../docs/07-rag.md) |
| `Microsoft.Extensions.DataIngestion.Markdig` | 11.1.0-preview.1.26607.12 | Preview | Lector de Markdown para la ingesta | [07](../docs/07-rag.md) |
| `Microsoft.Extensions.DataIngestion.MarkItDown` | 11.1.0-preview.1.26607.12 | Preview | Lector de PDF, Word y otros formatos para la ingesta | [07](../docs/07-rag.md) |

### Microsoft Agent Framework

| Paquete | Versión | Estado | Para qué | Doc. |
|---|---|---|---|---|
| `Microsoft.Agents.AI.Abstractions` | 1.29.0 | GA | `AIAgent`, `AgentSession`, `AIContextProvider` | [05](../docs/05-primer-agente-sesiones.md) |
| `Microsoft.Agents.AI` | 1.29.0 | GA | `ChatClientAgent`, middleware, compactación, evaluación local | [05](../docs/05-primer-agente-sesiones.md), [06](../docs/06-contexto-memoria.md) |
| `Microsoft.Agents.AI.Workflows` | 1.29.0 | GA | Workflows en grafo y orquestaciones multiagente | [10](../docs/10-workflows-orquestacion.md) |
| `Microsoft.Agents.AI.Workflows.Declarative` | 1.29.0 | GA | Workflows definidos en YAML | [10](../docs/10-workflows-orquestacion.md) |
| `Microsoft.Agents.AI.Harness` | 1.29.0 | GA | Agent Harness y *skills* | [09](../docs/09-harness-skills.md) |
| `Microsoft.Agents.AI.OpenAI` | 1.29.0 | GA | Agentes sobre las APIs de OpenAI (Responses, Assistants) | [05](../docs/05-primer-agente-sesiones.md) |
| `Microsoft.Agents.AI.Anthropic` | 1.29.0 | GA | Agentes sobre Anthropic | [05](../docs/05-primer-agente-sesiones.md) |
| `Microsoft.Agents.AI.GitHub.Copilot` | 1.28.0 | GA | Agentes sobre GitHub Copilot | [12](../docs/12-a2a-interoperabilidad.md) |
| `Microsoft.Agents.AI.Foundry` | 1.5.0 (GA) / 1.29.0-preview.261207.1 | GA y preview | Agentes y modelos de Microsoft Foundry. La guía usa la preview, más reciente | [12](../docs/12-a2a-interoperabilidad.md) |
| `Microsoft.Agents.AI.Declarative` | 1.29.0-rc1 | RC | Agentes definidos en YAML | — |
| `Microsoft.Agents.AI.A2A` | 1.29.0-rc1 | RC | Cliente A2A: usar un agente remoto como `AIAgent` | [12](../docs/12-a2a-interoperabilidad.md) |
| `Microsoft.Agents.AI.Purview` | 1.29.0-rc1 | RC | Políticas de Microsoft Purview sobre *prompts* y respuestas | [17](../docs/17-seguridad-gobernanza.md) |
| `Microsoft.Agents.AI.DurableTask` | 1.16.1 | GA | Agentes y workflows duraderos en tu proceso | [11](../docs/11-agentes-duraderos.md) |
| `Microsoft.Agents.AI.Hosting.AzureFunctions` | 1.16.1 | GA | Agentes duraderos en Azure Functions | [11](../docs/11-agentes-duraderos.md) |
| `Microsoft.Agents.AI.Hosting` | 1.29.0-preview.261207.1 | Preview | `AddAIAgent`, almacenes de sesiones | [14](../docs/14-hosting-despliegue.md) |
| `Microsoft.Agents.AI.Hosting.AspNetCore` | 1.29.0-preview.261207.1 | Preview | Aislamiento de sesiones por usuario (claims) | [14](../docs/14-hosting-despliegue.md) |
| `Microsoft.Agents.AI.Hosting.AzureStorage` | 1.29.0-preview.261207.1 | Preview | Almacén de sesiones en Azure Blob Storage | [14](../docs/14-hosting-despliegue.md) |
| `Microsoft.Agents.AI.Hosting.A2A.AspNetCore` | 1.29.0-preview.261207.1 | Preview | Publicar un agente por A2A | [12](../docs/12-a2a-interoperabilidad.md) |
| `Microsoft.Agents.AI.Hosting.AGUI.AspNetCore` | 1.29.0-preview.261207.1 | Preview | Publicar un agente por AG-UI | [13](../docs/13-interfaces-usuario.md) |
| `Microsoft.Agents.AI.Foundry.Hosting` | 1.29.0-preview.261207.1 | Preview | Foundry Hosted Agents (el servicio es GA) | [14](../docs/14-hosting-despliegue.md) |
| `Microsoft.Agents.AI.CopilotStudio` | 1.29.0-preview.261207.1 | Preview | Usar agentes de Copilot Studio | [05](../docs/05-primer-agente-sesiones.md) |
| `Microsoft.Agents.AI.Tools.Shell` | 1.29.0-preview.261207.1 | Preview | Herramienta de *shell* para el harness | [09](../docs/09-harness-skills.md) |
| `Microsoft.Agents.AI.Hosting.OpenAI` | 1.29.0-alpha.261207.1 | Alfa | Publicar un agente con la API Responses o Chat Completions | [14](../docs/14-hosting-despliegue.md) |
| `Microsoft.Agents.AI.Mcp` | 1.29.0-alpha.261207.1 | Alfa | Publicar agentes o workflows como herramientas MCP y descubrir *skills* de servidores MCP | [09](../docs/09-harness-skills.md) |
| `Microsoft.Agents.AI.ProjectTemplates` | 1.13.0-preview.1.26560.3 | Preview | Plantillas de proyecto (versión antigua respecto a los paquetes) | [02](../docs/02-entorno.md) |

### Protocolos

| Paquete | Versión | Estado | Para qué | Doc. |
|---|---|---|---|---|
| `ModelContextProtocol` | 2.4.1 | GA | SDK de MCP para C# (cliente y servidor) | [08](../docs/08-mcp.md) |
| `ModelContextProtocol.Core` | 2.4.1 | GA | Núcleo del SDK, sin dependencias de *hosting* | [08](../docs/08-mcp.md) |
| `ModelContextProtocol.AspNetCore` | 2.4.1 | GA | Servidor MCP por HTTP | [08](../docs/08-mcp.md) |
| `ModelContextProtocol.Extensions.Tasks` | 2.4.1 | GA | Extensión de tareas de MCP | [08](../docs/08-mcp.md) |
| `Microsoft.McpServer.ProjectTemplates` | 1.2.1 | GA | Plantilla `dotnet new mcpserver` | [02](../docs/02-entorno.md) |
| `AGUI.Client` / `AGUI.Server` | 1.0.1 | GA | SDK de AG-UI para .NET | [13](../docs/13-interfaces-usuario.md) |
| `A2A` / `A2A.AspNetCore` | 1.0.0-preview4 | Preview | SDK de A2A para .NET (lo usan los paquetes A2A de Agent Framework) | [12](../docs/12-a2a-interoperabilidad.md) |

### Proveedores de modelos

| Paquete | Versión | Estado | Para qué | Doc. |
|---|---|---|---|---|
| `OpenAI` | 2.15.0 | GA | SDK oficial de OpenAI (también Azure OpenAI v1 y servicios compatibles) | [03](../docs/03-microsoft-extensions-ai.md) |
| `Azure.AI.OpenAI` | 2.1.0 (GA) / 2.9.0-beta.1 | GA y beta | SDK de Azure OpenAI. Con el endpoint `/openai/v1/`, la guía usa el SDK `OpenAI` directamente | [03](../docs/03-microsoft-extensions-ai.md) |
| `Anthropic` | 13.21.0 | GA | SDK oficial de Anthropic, con `IChatClient` | [03](../docs/03-microsoft-extensions-ai.md) |
| `Google.GenAI` | 2.5.0 | GA | SDK oficial de Gemini y Vertex AI, con `IChatClient` | [03](../docs/03-microsoft-extensions-ai.md) |
| `Google.Cloud.VertexAI.Extensions` | 1.0.0-beta10 | Preview (beta) | `IChatClient` para Vertex AI, alternativa al anterior | [01](../docs/01-introduccion-ecosistema.md) |
| `OllamaSharp` | 5.5.3 | GA | Modelos locales con Ollama, con `IChatClient` | [03](../docs/03-microsoft-extensions-ai.md) |
| `Microsoft.AI.Foundry.Local` | 2.5.0 | GA | Modelos locales con Foundry Local | [02](../docs/02-entorno.md) |
| `Azure.Identity` | 1.21.0 | GA | Autenticación con Microsoft Entra ID (sin claves) | [02](../docs/02-entorno.md), [17](../docs/17-seguridad-gobernanza.md) |

### RAG

| Paquete | Versión | Estado | Para qué | Doc. |
|---|---|---|---|---|
| `CommunityToolkit.VectorData.InMemory` | 1.0.1 | GA | Almacén vectorial en memoria (labs y pruebas) | [07](../docs/07-rag.md) |
| `CommunityToolkit.VectorData.Qdrant`, `.AzureAISearch`, `.SqlServer` | 1.0.1 | GA | Conectores persistentes | [07](../docs/07-rag.md) |
| `CommunityToolkit.VectorData.PgVector` | 1.0.2 | GA | PostgreSQL con pgvector | [07](../docs/07-rag.md) |
| `CommunityToolkit.VectorData.Redis` | 1.0.0 | GA | Redis | [07](../docs/07-rag.md) |
| `CommunityToolkit.VectorData.AzureCosmosDB` | 1.0.2 | GA | Azure Cosmos DB (NoSQL) | [07](../docs/07-rag.md) |
| `CommunityToolkit.VectorData.AzureDocumentDB` | 1.1.1 | GA | Azure DocumentDB (compatible con MongoDB) | [07](../docs/07-rag.md) |
| `CommunityToolkit.VectorData.Weaviate` | 1.0.1 | GA | Weaviate | [07](../docs/07-rag.md) |
| `CommunityToolkit.VectorData.Chroma` / `.Milvus` | 1.1.0-preview / 1.1.1-preview | Preview | Chroma y Milvus | [07](../docs/07-rag.md) |
| `CommunityToolkit.VectorData.SqliteVec` | 1.0.4-preview | Preview | SQLite con sqlite-vec | [07](../docs/07-rag.md) |
| `Microsoft.ML.Tokenizers` (+ `.Data.O200kBase`) | 3.0.0 | GA | Contar tokens sin llamar al modelo | [06](../docs/06-contexto-memoria.md), [07](../docs/07-rag.md) |

### Infraestructura: Aspire, telemetría, resiliencia y seguridad

| Paquete | Versión | Estado | Para qué | Doc. |
|---|---|---|---|---|
| `Aspire.Hosting.AppHost`, `Aspire.Hosting.Dotnet` | 17.0.1 | GA | AppHost de Aspire 17 (`AddDotnetProject`) | [14](../docs/14-hosting-despliegue.md) |
| `Aspire.Hosting.Docker`, `.Kubernetes`, `.Azure.AppContainers` | 17.0.1 | GA | Destinos de `aspire publish` / `aspire deploy` | [14](../docs/14-hosting-despliegue.md) |
| `Aspire.AppHost.Sdk` | 17.0.1 | Obsoleto | SDK de los AppHost anteriores a Aspire 17 (aviso `ASPIRE012`) | [14](../docs/14-hosting-despliegue.md) |
| `OpenTelemetry`, `.Extensions.Hosting`, `.Exporter.OpenTelemetryProtocol`, `.Exporter.Console` | 1.22.0 | GA | SDK de OpenTelemetry y exportación por OTLP y por consola | [15](../docs/15-observabilidad.md) |
| `OpenTelemetry.Instrumentation.AspNetCore`, `.Http`, `.Runtime` | 1.21.0 | GA | Instrumentación de ASP.NET Core, `HttpClient` y el runtime | [14](../docs/14-hosting-despliegue.md), [15](../docs/15-observabilidad.md) |
| `Microsoft.Extensions.Http.Resilience` | 11.1.0 | GA | Reintentos, tiempos máximos y circuito en `HttpClient` | [14](../docs/14-hosting-despliegue.md) |
| `Microsoft.Extensions.ServiceDiscovery` | 11.1.0 | GA | Descubrimiento de servicios (`https+http://api`) | [14](../docs/14-hosting-despliegue.md) |
| `Microsoft.Extensions.Caching.Memory` | 11.0.1 | GA | Caché en memoria; `MemoryDistributedCache` como `IDistributedCache` local | [18](../docs/18-rendimiento-costes.md) |
| `Microsoft.Extensions.Caching.Hybrid` | 11.1.0 | GA | `HybridCache` | [18](../docs/18-rendimiento-costes.md) |
| `Microsoft.Extensions.Caching.StackExchangeRedis` | 11.0.1 | GA | Redis como `IDistributedCache` (segundo nivel de `HybridCache`) | [18](../docs/18-rendimiento-costes.md) |
| `System.Threading.RateLimiting` | 11.0.1 | GA | Limitadores (incluido en ASP.NET Core) | [18](../docs/18-rendimiento-costes.md) |
| `Microsoft.Extensions.Compliance.Redaction` | 11.1.0 | GA | Ocultar datos personales en los registros | [17](../docs/17-seguridad-gobernanza.md) |
| `Microsoft.AspNetCore.Authentication.JwtBearer` | 10.0.16 (para .NET 10) | GA | Autenticación con JWT en la API | [17](../docs/17-seguridad-gobernanza.md) |
| `Microsoft.DurableTask.Client.AzureManaged`, `.Worker.AzureManaged` | 1.28.0 | GA | Durable Task Scheduler | [11](../docs/11-agentes-duraderos.md) |
| `Microsoft.DurableTask.InProcessTestHost` | 0.2.3-preview.1 | Preview | Probar orquestaciones sin emulador | [11](../docs/11-agentes-duraderos.md) |
| `Microsoft.AspNetCore.Components.AI` | 0.1.0-preview.1.26466.103 | Preview (.NET 11) | Componentes de IA de Blazor | [13](../docs/13-interfaces-usuario.md) |

### Para migrar

| Paquete | Versión | Estado | Nota | Doc. |
|---|---|---|---|---|
| `Microsoft.SemanticKernel` | 1.83.0 | GA | Sigue publicando versiones; su sucesor es Agent Framework | [19](../docs/19-migracion-semantic-kernel.md) |
| `Microsoft.SemanticKernel.Agents.Core` | 1.83.0 | GA | Agentes de Semantic Kernel (orquestaciones en preview, Process Framework en alfa) | [19](../docs/19-migracion-semantic-kernel.md) |
| `Microsoft.Extensions.AI.Ollama` | 9.7.0-preview | **Deprecado** | Sustituido por `OllamaSharp`. No lo uses | [01](../docs/01-introduccion-ecosistema.md) |
| `CommunityToolkit.VectorData.CosmosNoSql`, `.CosmosMongoDB` | 1.0.0 | **Deprecado** | Sustituidos por `.AzureCosmosDB` y `.AzureDocumentDB` | [07](../docs/07-rag.md) |

---

## 2. Avisos de APIs experimentales

Algunas APIs de paquetes GA están marcadas como experimentales. El compilador avisa con un identificador y, con `TreatWarningsAsErrors` (como en los labs), el aviso es un error. Suprímelo **solo donde lo uses**, con `#pragma warning disable` o `<NoWarn>` en el proyecto, y anótalo para revisarlo al actualizar.

| Aviso | Paquete | Ejemplos en la guía |
|---|---|---|
| `MEAI001` | Microsoft.Extensions.AI | `OrderedFailoverChatClient`, `SemanticRoutingChatClient`, reductores de historial |
| `MAAI001` | Microsoft Agent Framework | Partes del harness, `IAgentHostBuilder`, el almacén de sesiones (`AgentSessionStore`), compactación y evaluación de bucles |
| `AIEVAL001` | Microsoft.Extensions.AI.Evaluation | `IntentResolutionEvaluator`, `TaskAdherenceEvaluator`, `ToolCallAccuracyEvaluator` |
| `OPENAI001` | OpenAI | API Responses y herramientas alojadas del SDK de OpenAI |
| `EXTEXP0001` | Microsoft.Extensions.Http.Resilience | `RemoveAllResilienceHandlers` |
| `ASPIRE012` | Aspire | Uso del SDK obsoleto `Aspire.AppHost.Sdk` |

---

## 3. Comprobar las versiones tú mismo

Antes de empezar, y de vez en cuando:

```powershell
dotnet package search Microsoft.Agents.AI --prerelease
```

```powershell
dotnet list package --outdated --include-prerelease
```

```powershell
dotnet list package --vulnerable --include-transitive
```

La última importa: una dependencia transitiva puede tener una vulnerabilidad conocida aunque tus paquetes directos estén al día. Por ejemplo, el *hosting* de A2A y AG-UI de Agent Framework (preview) declaraba `System.Text.Json` 11.0.0, con vulnerabilidades conocidas; la solución es fijar la versión corregida (11.0.1 o posterior) en `Directory.Packages.props`.

Consejos para mantener un proyecto al día:

- **Gestión central de paquetes** (`Directory.Packages.props`): todas las versiones en un fichero, como en los labs.
- **Actualiza juntos los paquetes de una familia** (`Microsoft.Agents.AI.*`, `Microsoft.Extensions.AI.*`, `Aspire.*`): se publican a la vez y dependen entre sí.
- **Fija las versiones preview y alfa** y lee las notas de cada versión antes de actualizar.
- **Ejecuta tus evaluaciones** ([16](../docs/16-evaluacion-pruebas.md)) después de actualizar: un cambio en el SDK de un proveedor puede cambiar el comportamiento sin cambiar la API.

---

**Anexos:** A · Paquetes NuGet · [B · Glosario](B-glosario.md) · [C · Recursos oficiales](C-recursos.md)
