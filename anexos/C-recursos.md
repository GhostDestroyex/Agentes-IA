# Anexo C · Recursos oficiales

> **Última verificación de los enlaces:** 2026-12-15

Fuentes oficiales para profundizar o comprobar si algo ha cambiado desde que se escribió la guía. Cuando la guía y la documentación oficial no coincidan, **manda la documentación oficial**; abre una incidencia en el repositorio de la guía para corregirla.

---

## 1. Para mantenerse al día

| Recurso | Qué encontrarás |
|---|---|
| [Agent Framework en GitHub](https://github.com/microsoft/agent-framework) | Código, notas de cada versión, incidencias y [ejemplos de .NET](https://github.com/microsoft/agent-framework/tree/main/dotnet) |
| [Blog de Agent Framework](https://devblogs.microsoft.com/agent-framework/) | Anuncios de funciones nuevas y cambios de estado (preview → GA) |
| [Blog de .NET](https://devblogs.microsoft.com/dotnet/) | Novedades de .NET, Microsoft.Extensions.AI y los SDK de MCP |
| [dotnet/extensions](https://github.com/dotnet/extensions/tree/main/src/Libraries) | Código fuente de Microsoft.Extensions.AI, Evaluation, VectorData y DataIngestion |
| [NuGet](https://www.nuget.org/) | Versiones y estado de cada paquete (ver el [anexo A](A-paquetes-nuget.md#3-comprobar-las-versiones-tú-mismo)) |

---

## 2. .NET y Microsoft.Extensions.AI

| Recurso | Doc. |
|---|---|
| [Descargar .NET](https://dotnet.microsoft.com/download) | [02](../docs/02-entorno.md) |
| [IA en .NET: visión general del ecosistema](https://learn.microsoft.com/dotnet/ai/dotnet-ai-ecosystem) | [01](../docs/01-introduccion-ecosistema.md) |
| [Microsoft.Extensions.AI](https://learn.microsoft.com/dotnet/ai/microsoft-extensions-ai) y su [referencia de la API](https://learn.microsoft.com/dotnet/api/microsoft.extensions.ai) | [03](../docs/03-microsoft-extensions-ai.md) |
| [Plantillas de IA para .NET](https://learn.microsoft.com/dotnet/ai/quickstarts/ai-templates) | [02](../docs/02-entorno.md) |
| [Llamadas a funciones](https://learn.microsoft.com/dotnet/ai/quickstarts/use-function-calling) | [04](../docs/04-herramientas.md) |
| [Bases de datos vectoriales](https://learn.microsoft.com/dotnet/ai/conceptual/vector-databases) e [ingesta de datos](https://learn.microsoft.com/dotnet/ai/conceptual/data-ingestion) | [07](../docs/07-rag.md) |
| [Bibliotecas de evaluación](https://learn.microsoft.com/dotnet/ai/evaluation/libraries) y [ejemplos](https://github.com/dotnet/ai-samples/tree/main/src/microsoft-extensions-ai-evaluation) | [16](../docs/16-evaluacion-pruebas.md) |
| [Secretos de usuario en desarrollo](https://learn.microsoft.com/aspnet/core/security/app-secrets) | [02](../docs/02-entorno.md) |
| [Limitación de peticiones en ASP.NET Core](https://learn.microsoft.com/aspnet/core/performance/rate-limit) | [18](../docs/18-rendimiento-costes.md) |
| [HybridCache](https://learn.microsoft.com/aspnet/core/performance/caching/hybrid) | [18](../docs/18-rendimiento-costes.md) |
| [Cumplimiento y ocultación de datos](https://learn.microsoft.com/dotnet/core/extensions/compliance) | [17](../docs/17-seguridad-gobernanza.md) |
| [Publicar contenedores con el SDK de .NET](https://learn.microsoft.com/dotnet/core/containers/sdk-publish) | [14](../docs/14-hosting-despliegue.md) |
| [Asignación de orígenes de paquetes](https://learn.microsoft.com/nuget/consume-packages/package-source-mapping) | [02](../docs/02-entorno.md) |
| [Community Toolkit de IA](https://github.com/CommunityToolkit/AI) (conectores `CommunityToolkit.VectorData.*`) | [07](../docs/07-rag.md) |

---

## 3. Microsoft Agent Framework

| Recurso | Doc. |
|---|---|
| [Introducción](https://learn.microsoft.com/agent-framework/overview/) | [01](../docs/01-introduccion-ecosistema.md) |
| [Agentes](https://learn.microsoft.com/agent-framework/agents/), [conversaciones](https://learn.microsoft.com/agent-framework/agents/conversations/) y [middleware](https://learn.microsoft.com/agent-framework/agents/middleware/) | [05](../docs/05-primer-agente-sesiones.md) |
| [Compactación](https://learn.microsoft.com/agent-framework/agents/conversations/compaction) | [06](../docs/06-contexto-memoria.md) |
| [Herramientas](https://learn.microsoft.com/agent-framework/agents/tools/) y [aprobación de herramientas](https://learn.microsoft.com/agent-framework/agents/tools/tool-approval) | [04](../docs/04-herramientas.md) |
| [*Skills*](https://learn.microsoft.com/agent-framework/agents/skills) | [09](../docs/09-harness-skills.md) |
| [Workflows](https://learn.microsoft.com/agent-framework/workflows/overview), [persona en el bucle](https://learn.microsoft.com/agent-framework/workflows/human-in-the-loop) y [*checkpoints*](https://learn.microsoft.com/agent-framework/workflows/checkpoints) | [10](../docs/10-workflows-orquestacion.md) |
| [Orquestación *handoff*](https://learn.microsoft.com/agent-framework/workflows/orchestrations/handoff) y [Magentic](https://learn.microsoft.com/agent-framework/workflows/orchestrations/magentic) | [10](../docs/10-workflows-orquestacion.md) |
| [Extensión duradera](https://learn.microsoft.com/agent-framework/integrations/durable-extension) y su [repositorio](https://github.com/microsoft/agent-framework-durable-extension) | [11](../docs/11-agentes-duraderos.md) |
| [Integración con A2A](https://learn.microsoft.com/agent-framework/integrations/a2a) y con [AG-UI](https://learn.microsoft.com/agent-framework/integrations/ag-ui) | [12](../docs/12-a2a-interoperabilidad.md), [13](../docs/13-interfaces-usuario.md) |
| [Microsoft Foundry](https://learn.microsoft.com/agent-framework/agents/providers/microsoft-foundry) y [GitHub Copilot](https://learn.microsoft.com/agent-framework/agents/providers/github-copilot) como proveedores | [12](../docs/12-a2a-interoperabilidad.md) |
| [Hosting](https://learn.microsoft.com/agent-framework/hosting/) y [Foundry Hosted Agents](https://learn.microsoft.com/agent-framework/hosting/foundry-hosted-agent) | [14](../docs/14-hosting-despliegue.md) |
| [Observabilidad](https://learn.microsoft.com/agent-framework/agents/observability) | [15](../docs/15-observabilidad.md) |
| [Evaluación](https://learn.microsoft.com/agent-framework/agents/evaluation) | [16](../docs/16-evaluacion-pruebas.md) |
| [Microsoft Purview](https://learn.microsoft.com/agent-framework/integrations/purview) | [17](../docs/17-seguridad-gobernanza.md) |
| [Migrar desde Semantic Kernel](https://learn.microsoft.com/agent-framework/migration-guide/from-semantic-kernel) y [desde AutoGen](https://learn.microsoft.com/agent-framework/migration-guide/from-autogen) (solo Python) | [19](../docs/19-migracion-semantic-kernel.md) |

---

## 4. Protocolos

| Recurso | Doc. |
|---|---|
| [Especificación de MCP](https://modelcontextprotocol.io/specification) y sus [buenas prácticas de seguridad](https://modelcontextprotocol.io/specification/2026-07-28/basic/security_best_practices) | [08](../docs/08-mcp.md), [17](../docs/17-seguridad-gobernanza.md) |
| [SDK de MCP para C#](https://github.com/modelcontextprotocol/csharp-sdk) y su [documentación](https://csharp.sdk.modelcontextprotocol.io/v2/concepts/getting-started.html) | [08](../docs/08-mcp.md) |
| [MCP Inspector](https://github.com/modelcontextprotocol/inspector) | [08](../docs/08-mcp.md) |
| [Especificación de A2A](https://a2a-protocol.org/latest/specification/) y [SDK de .NET](https://github.com/a2aproject/a2a-dotnet) | [12](../docs/12-a2a-interoperabilidad.md) |
| [Documentación de AG-UI](https://docs.ag-ui.com) y [repositorio](https://github.com/ag-ui-protocol/ag-ui) | [13](../docs/13-interfaces-usuario.md) |
| [Agent Skills](https://agentskills.io) (formato abierto de *skills*) | [09](../docs/09-harness-skills.md) |

---

## 5. Aspire y despliegue

| Recurso | Doc. |
|---|---|
| [Instalar la CLI de Aspire](https://aspire.dev/get-started/install-cli/) | [14](../docs/14-hosting-despliegue.md) |
| [AppHost](https://aspire.dev/get-started/app-host/) y [*service defaults*](https://aspire.dev/get-started/csharp-service-defaults/) | [14](../docs/14-hosting-despliegue.md) |
| [Despliegue](https://aspire.dev/deployment/): [Docker Compose](https://aspire.dev/deployment/docker-compose/), [Kubernetes](https://aspire.dev/deployment/kubernetes/) y [Azure](https://aspire.dev/deployment/azure/) | [14](../docs/14-hosting-despliegue.md) |
| [Panel de Aspire independiente](https://aspire.dev/dashboard/standalone/) | [15](../docs/15-observabilidad.md) |
| [Durable Task Scheduler](https://learn.microsoft.com/azure/azure-functions/durable/durable-task-scheduler/durable-task-scheduler) y [desarrollo con el emulador](https://learn.microsoft.com/azure/azure-functions/durable/durable-task-scheduler/develop-with-durable-task-scheduler) | [11](../docs/11-agentes-duraderos.md) |
| [Restricciones del código de orquestación](https://learn.microsoft.com/azure/azure-functions/durable/durable-functions-code-constraints) | [11](../docs/11-agentes-duraderos.md) |

---

## 6. Proveedores de modelos

| Proveedor | Consola | Documentación útil para la guía |
|---|---|---|
| OpenAI | [platform.openai.com](https://platform.openai.com) | [Caché de *prompts*](https://platform.openai.com/docs/guides/prompt-caching), [API por lotes](https://platform.openai.com/docs/guides/batch) |
| Anthropic | [platform.claude.com](https://platform.claude.com) | [Caché de *prompts*](https://docs.claude.com/en/docs/build-with-claude/prompt-caching), [procesamiento por lotes](https://docs.claude.com/en/docs/build-with-claude/batch-processing) |
| Google (Gemini y Vertex AI) | [AI Studio](https://aistudio.google.com) · [Google Cloud](https://console.cloud.google.com) | [Caché de contexto](https://ai.google.dev/gemini-api/docs/caching) |
| Microsoft Foundry y Azure OpenAI | [ai.azure.com](https://ai.azure.com) | [Detección de *jailbreak*](https://learn.microsoft.com/azure/ai-services/content-safety/concepts/jailbreak-detection) |
| GitHub Models | — | [Documentación](https://docs.github.com/github-models) |
| Ollama (local) | [ollama.com](https://ollama.com) | [Modelos con herramientas](https://ollama.com/search?c=tools) |
| Foundry Local | — | [Primeros pasos](https://learn.microsoft.com/azure/foundry-local/get-started) |

---

## 7. Observabilidad, seguridad y normativa

| Recurso | Doc. |
|---|---|
| [OpenTelemetry para .NET](https://opentelemetry.io/docs/languages/dotnet/) | [15](../docs/15-observabilidad.md) |
| [Convenciones semánticas GenAI](https://opentelemetry.io/docs/specs/semconv/gen-ai/) y su [repositorio](https://github.com/open-telemetry/semantic-conventions-genai) | [15](../docs/15-observabilidad.md) |
| [OWASP Top 10 para aplicaciones con LLM](https://genai.owasp.org/llm-top-10/) | [17](../docs/17-seguridad-gobernanza.md) |
| [Reglamento (UE) 2024/1689 de Inteligencia Artificial](https://eur-lex.europa.eu/eli/reg/2024/1689/oj) y su [modificación de 2026](https://eur-lex.europa.eu/eli/reg/2026/1744/oj) | [17](../docs/17-seguridad-gobernanza.md) |

> La guía no es asesoramiento jurídico. Para saber qué obligaciones del Reglamento de IA se aplican a tu caso, consulta con quien se ocupe del cumplimiento normativo en tu organización.

---

**Anexos:** [A · Paquetes NuGet](A-paquetes-nuget.md) · [B · Glosario](B-glosario.md) · C · Recursos oficiales
