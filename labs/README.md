# Labs

Proyectos pequeños y ejecutables, uno por concepto. Cada uno acompaña a un documento de la guía y se puede ejecutar por separado.

> [!WARNING]
> Llamar a modelos en la nube **cuesta dinero**. Para probar gratis, usa un modelo local con Ollama (ver más abajo). Los labs marcados como «solo proveedores compatibles» necesitan un proveedor en la nube.

## Requisitos

- SDK de .NET 10 (`dotnet --version`, dentro del repositorio, debe mostrar 10.0.x).
- Un modelo: una clave de OpenAI, Azure OpenAI, Anthropic o Google, o un modelo local con [Ollama](https://ollama.com).

## Configurar el modelo (una sola vez)

Todos los labs leen la misma configuración, la sección `Modelo`, desde **user-secrets** con el identificador `agentes-ia-dotnet-labs`. Los secretos se guardan en tu perfil de usuario, **fuera del repositorio**.

### Opción A: comandos sueltos

```powershell
dotnet user-secrets set "Modelo:Proveedor" "OpenAI" --id agentes-ia-dotnet-labs
dotnet user-secrets set "Modelo:Modelo" "nombre-del-modelo" --id agentes-ia-dotnet-labs
dotnet user-secrets set "Modelo:ApiKey" "tu-clave" --id agentes-ia-dotnet-labs
```

### Opción B: desde un fichero

Copia [`configuracion.example.json`](configuracion.example.json) **fuera del repositorio**, rellénalo y cárgalo de una vez:

```powershell
Get-Content C:\ruta\fuera\del\repo\configuracion.json | dotnet user-secrets set --id agentes-ia-dotnet-labs
```

### Valores según el proveedor

| Proveedor | `Proveedor` | `Modelo` | `ApiKey` | Otros valores |
|---|---|---|---|---|
| OpenAI | `OpenAI` | Nombre del modelo | Clave de OpenAI | — |
| Servicio compatible con OpenAI (GitHub Models, Foundry Local…) | `OpenAI` | Nombre del modelo | Clave o token, si lo pide | `Endpoint`: dirección del servicio |
| Azure OpenAI / Microsoft Foundry | `AzureOpenAI` | Nombre del **despliegue** | Clave, o vacía para usar Microsoft Entra ID | `Endpoint`: `https://<recurso>.openai.azure.com/openai/v1/` |
| Anthropic | `Anthropic` | Nombre del modelo | Clave de Anthropic | `MaxTokensSalida` (opcional) |
| Google Gemini | `Gemini` | Nombre del modelo | Clave de Gemini | — |
| Google Vertex AI | `VertexAI` | Nombre del modelo | — | `Proyecto`, `Region`; credenciales con `gcloud auth application-default login` |
| Ollama (local) | `Ollama` | Modelo descargado, p. ej. `llama3.2` | — | `Endpoint` si no es `http://localhost:11434` |

Para Azure sin clave, inicia sesión con `az login` (o Visual Studio): se usa `DefaultAzureCredential`.

### Cambiar de proveedor sin tocar los secretos

Las variables de entorno y los argumentos tienen prioridad sobre los user-secrets:

```powershell
dotnet run -- --Modelo:Proveedor=Ollama --Modelo:Modelo=llama3.2
```

### Modelo de *embeddings* (RAG)

El lab `07-rag` necesita además un modelo de *embeddings*, en la sección `Embeddings`. Normalmente basta con indicar el modelo: el proveedor, la clave y la dirección se toman de la sección `Modelo`.

```powershell
dotnet user-secrets set "Embeddings:Modelo" "text-embedding-3-small" --id agentes-ia-dotnet-labs
```

Anthropic no ofrece *embeddings*. Si usas Claude para el chat, indica otro proveedor para los *embeddings*, por ejemplo uno local:

```powershell
ollama pull nomic-embed-text
```

```powershell
dotnet user-secrets set "Embeddings:Proveedor" "Ollama" --id agentes-ia-dotnet-labs
```

```powershell
dotnet user-secrets set "Embeddings:Modelo" "nomic-embed-text" --id agentes-ia-dotnet-labs
```

Si cambias de modelo de *embeddings*, hay que volver a ingerir los documentos: los vectores de modelos distintos no son comparables.

## Probar gratis con Ollama

1. Instala [Ollama](https://ollama.com) y descarga un modelo que admita herramientas, por ejemplo `ollama pull llama3.2`.
2. Configura `Modelo:Proveedor` = `Ollama` y `Modelo:Modelo` = `llama3.2`.

Los modelos locales pequeños son más lentos y se equivocan más con las herramientas que los grandes modelos en la nube. Sirven para aprender el mecanismo, no para juzgar la calidad.

## Ejecutar los labs desde un solo proyecto

El [lanzador](00-lanzador/Program.cs) reúne todos los labs en un menú. Desde la raíz del repositorio:

```powershell
dotnet run --project labs/00-lanzador
```

Eliges un lab y una de sus variantes (por ejemplo, `--simulado` o un patrón de orquestación). El lanzador lo ejecuta y, al terminar, vuelves al menú. **Ctrl+C** detiene el lab en curso y te devuelve al menú.

- **Cada lab sigue siendo un proceso aparte.** El lanzador hace lo mismo que `dotnet run` dentro de su carpeta, así que todo funciona igual que ejecutándolo por separado. Incluye lo que ocurre entre procesos: retomar una sesión, reanudar un *checkpoint* o conectar un cliente con su servidor.
- **Servidores.** Para el cliente MCP por HTTP (`08-mcp-cliente`) y el cliente A2A (`12-a2a-cliente`), el lanzador arranca antes el servidor en segundo plano, espera a que responda y lo detiene al salir del cliente. Su salida va a un fichero de registro en la carpeta temporal.
- **Avisos.** Antes de ejecutar, comprueba lo que necesita el lab y te avisa si falta: el modelo, el de *embeddings*, un proveedor con herramientas alojadas o el emulador de Docker del lab 11. No instala ni arranca nada por ti.

También puedes ejecutar un lab directamente, sin menú. El primer argumento es el nombre de la carpeta o su principio; el resto se pasa al lab:

```powershell
dotnet run --project labs/00-lanzador -- 15 --simulado
```

```powershell
dotnet run --project labs/00-lanzador -- --lista
```

Ejecutar cada lab por su cuenta (`dotnet run --project labs/NN-nombre`) sigue funcionando igual.

## Labs disponibles

| Lab | Qué se prueba | Documento | ¿Funciona con modelo local? |
|---|---|---|---|
| [`03-proveedores`](03-proveedores) | El mismo código con cualquier proveedor: respuesta completa, *streaming*, conversación y salida estructurada | 03 | Sí |
| [`03-middleware`](03-middleware) | Pipeline de `IChatClient` con caché, middleware propio, trazas de OpenTelemetry y registro, con inyección de dependencias | 03 | Sí |
| [`04-herramientas-aprobacion`](04-herramientas-aprobacion) | Herramientas propias con dependencias inyectadas y aprobación humana antes de cancelar un pedido | 04 | Sí (con un modelo que admita herramientas) |
| [`04-herramientas-alojadas`](04-herramientas-alojadas) | Búsqueda web e intérprete de código ejecutados por el proveedor | 04 | No: pensado para OpenAI / Azure OpenAI con la API Responses; con otros proveedores, compruébalo |
| [`05-sesiones`](05-sesiones) | Primer agente con middleware y sesiones que se guardan en disco y se retoman al volver a ejecutar | 05 | Sí (con un modelo que admita herramientas) |
| [`06-compactacion`](06-compactacion) | Compara las estrategias de compactación sobre una conversación de prueba, **sin modelo**; con `--chat`, un agente que compacta | 06 | Sí (la comparación no necesita modelo) |
| [`06-memoria`](06-memoria) | Memoria a largo plazo con un proveedor de contexto propio, y derecho al olvido | 06 | Sí |
| [`07-rag`](07-rag) | Ingesta de documentos, búsqueda vectorial y respuestas con fuentes; en cada turno o como herramienta | 07 | Sí (necesita también un modelo de *embeddings*) |
| [`08-mcp-servidor`](08-mcp-servidor) | Servidor MCP de pedidos por HTTP o stdio, con confirmación del usuario (*elicitation*) | 08 | No necesita modelo |
| [`08-mcp-cliente`](08-mcp-cliente) | Un agente que usa las herramientas del servidor MCP | 08 | Sí (con un modelo que admita herramientas) |
| [`09-harness-skills`](09-harness-skills) | Agent Harness con una *skill* en ficheros y otra en código, aprobación de herramientas y shell opcional | 09 | Sí (con un modelo que admita herramientas) |
| [`10-workflow-grafo`](10-workflow-grafo) | Workflow de devoluciones con ejecutores, ramas condicionales, aprobación del supervisor y *checkpoints*: se pausa y se reanuda en otro proceso | 10 | Sí; sin modelo usa una plantilla para el mensaje final |
| [`10-patrones-orquestacion`](10-patrones-orquestacion) | Los cinco patrones (secuencial, concurrente, chat en grupo, Magentic y *handoff*) con los agentes de la tienda | 10 | Sí (con un modelo que admita herramientas); Magentic necesita un modelo capaz |
| [`11-durable`](11-durable) | Devolución duradera con Durable Task: espera el paquete con plazo, inspección con un agente, aprobación del supervisor y reembolso idempotente; agente con sesión duradera | 11 | Sí. **Necesita Docker** para el emulador de Durable Task Scheduler |
| [`12-a2a-servidor`](12-a2a-servidor) / [`12-a2a-cliente`](12-a2a-cliente) | Publicar un agente por A2A (JSON-RPC y HTTP+JSON, con *agent card*) y descubrirlo y usarlo desde otro proceso | 12 | Sí |
| [`13-agui-blazor`](13-agui-blazor) | Servidor AG-UI y chat en Blazor con *streaming*, herramientas visibles y confirmación en la interfaz | 13 | Sí (con un modelo que admita herramientas) |
| [`15-observabilidad`](15-observabilidad) | Trazas, métricas y registros de OpenTelemetry con las convenciones GenAI, coste estimado y envío al panel de Aspire | 15 | Sí; con `--simulado`, sin modelo |
| [`16-evaluacion`](16-evaluacion) | Evaluación con un conjunto de casos: comprobaciones deterministas de Agent Framework y, con `--juez`, evaluadores de calidad con caché e informe | 16 | Sí; con `--simulado`, sin modelo (el juez necesita un modelo capaz) |
| [`17-prompt-injection`](17-prompt-injection) | Inyección indirecta en reseñas: cancelación y exfiltración, y cuatro defensas combinables | 17 | Con `--simulado` (modelo «crédulo») o con tu modelo |
| [`18-rendimiento-costes`](18-rendimiento-costes) | Cuatro experimentos medidos: caché de respuestas, modelo según la tarea, paralelismo con límite y respaldo por tiempo | 18 | Sí; con `--simulado`, dos modelos ficticios |
| [`19-migracion-sk`](19-migracion-sk) | De Semantic Kernel a Agent Framework por fases: el plugin sin cambios en un agente nuevo, y filtros a middleware | 19 | Sí (con un modelo que admita herramientas); con `--simulado`, sin modelo |

El documento 14 (hosting y despliegue) no tiene lab propio: su [práctica](../docs/14-hosting-despliegue.md#8-práctica) añade *service defaults*, un AppHost de Aspire y contenedores a los labs 12 y 13.

### Opciones en la línea de comandos

Los labs aceptan opciones propias, como `--simulado` u `--otlp`, y valores de configuración con la forma `--Clave=valor` (por ejemplo, `--Modelo:Modelo=otro-modelo`). Solo los argumentos con `=` se leen como configuración, así que se pueden combinar en cualquier orden: `dotnet run -- --simulado --Precios:EntradaPorMillon=2`.

## Compilar todos los labs

```powershell
dotnet build labs/Labs.slnx
```

## Estructura

```
labs/
├── Directory.Build.props      ← .NET 10, nullable y avisos como errores en todos los labs
├── Directory.Packages.props   ← versiones de todos los paquetes en un solo sitio
├── configuracion.example.json ← plantilla de configuración (sin claves reales)
├── shared/Labs.Shared/        ← configuración y creación del IChatClient según el proveedor
│   └── Tienda/                ← pedidos inventados y modelo simulado de la tienda (labs con --simulado)
├── 00-lanzador/               ← menú para ejecutar cualquier lab desde un solo proyecto
└── NN-nombre/                 ← un lab por concepto
```
