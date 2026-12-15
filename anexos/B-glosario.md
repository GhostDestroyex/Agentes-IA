# Anexo B · Glosario

> **Última verificación:** 2026-12-15

Términos que usa la guía, en orden alfabético. Cuando un término se suele usar en inglés, la guía lo deja así (en cursiva en el texto) y aquí aparece con su traducción. La última columna indica dónde se explica.

Saltar a: [A](#a) · [C](#c) · [D](#d) · [E](#e) · [F](#f) · [G](#g) · [H](#h) · [I](#i) · [L](#l) · [M](#m) · [O](#o) · [P](#p) · [R](#r) · [S](#s) · [T](#t) · [V](#v) · [W](#w)

---

## A

| Término | Definición | Doc. |
|---|---|---|
| **A2A** (*Agent2Agent*) | Protocolo abierto para que agentes de distintos proveedores se descubran y se llamen entre sí. Cada agente publica una tarjeta (`AgentCard`) con lo que sabe hacer | [12](../docs/12-a2a-interoperabilidad.md) |
| **AG-UI** (*Agent-User Interaction*) | Protocolo entre un agente y su interfaz: eventos de texto en *streaming*, llamadas a herramientas, estado compartido y confirmaciones | [13](../docs/13-interfaces-usuario.md) |
| **Agente** | Programa que usa un modelo de lenguaje para decidir qué hacer: responde, llama a herramientas y repite hasta terminar. En Agent Framework, la clase base es `AIAgent` | [01](../docs/01-introduccion-ecosistema.md), [05](../docs/05-primer-agente-sesiones.md) |
| **Agente duradero** | Agente o workflow cuyo estado se guarda en cada paso, de modo que sobrevive a reinicios y puede esperar días | [11](../docs/11-agentes-duraderos.md) |
| **`AgentResponse` / `AgentResponseUpdate`** | Respuesta completa de un agente, y cada fragmento de la respuesta cuando se recibe en *streaming* | [05](../docs/05-primer-agente-sesiones.md) |
| **`AgentSession`** | Estado de una conversación con un agente. Se serializa para guardarla y continuarla después | [05](../docs/05-primer-agente-sesiones.md) |
| **`AIContextProvider`** | Pieza de Agent Framework que añade contexto (instrucciones, mensajes, herramientas) antes de cada llamada al modelo y aprende de la respuesta. Base de la memoria y del RAG | [06](../docs/06-contexto-memoria.md) |
| **`AIFunction`** | Herramienta que el modelo puede llamar, en Microsoft.Extensions.AI. Se crea a partir de un método con `AIFunctionFactory.Create` | [04](../docs/04-herramientas.md) |
| **Almacén de sesiones** (`AgentSessionStore`) | Dónde guarda un agente publicado sus sesiones entre peticiones. Sin él, cada petición empieza de cero | [05](../docs/05-primer-agente-sesiones.md), [12](../docs/12-a2a-interoperabilidad.md), [14](../docs/14-hosting-despliegue.md) |
| **AppHost** | Proyecto de Aspire que describe los servicios de una aplicación y cómo se conectan | [14](../docs/14-hosting-despliegue.md) |
| **Aprobación humana** (*human in the loop*) | Una persona confirma una acción antes de ejecutarla. Se marca envolviendo la herramienta en `ApprovalRequiredAIFunction` | [04](../docs/04-herramientas.md), [10](../docs/10-workflows-orquestacion.md) |
| **Aspire** | Herramientas de .NET para orquestar una aplicación distribuida en local (AppHost), verla en un panel de telemetría y desplegarla | [14](../docs/14-hosting-despliegue.md), [15](../docs/15-observabilidad.md) |

## C

| Término | Definición | Doc. |
|---|---|---|
| **Caché de *prompts*** (*prompt caching*) | El proveedor reutiliza el principio de un *prompt* que ya ha procesado y cobra menos por esos tokens. Requiere que el principio no cambie | [06](../docs/06-contexto-memoria.md), [18](../docs/18-rendimiento-costes.md) |
| **Caché de respuestas** | Guardar la respuesta a una petición idéntica para no volver a llamar al modelo (`UseDistributedCache`) | [03](../docs/03-microsoft-extensions-ai.md), [18](../docs/18-rendimiento-costes.md) |
| ***Chat client*** | Cliente de un modelo de chat con una interfaz común: `IChatClient` | [03](../docs/03-microsoft-extensions-ai.md) |
| ***Checkpoint*** (punto de control) | Estado guardado de un workflow, desde el que se puede reanudar, incluso en otro proceso | [10](../docs/10-workflows-orquestacion.md) |
| ***Chunking*** (troceado) | Dividir los documentos en fragmentos para indexarlos y recuperarlos en un RAG | [07](../docs/07-rag.md) |
| **Clave de aislamiento** | Valor (normalmente, el usuario autenticado) que separa en el almacén las sesiones de cada llamante, para que nadie pueda continuar la conversación de otro | [12](../docs/12-a2a-interoperabilidad.md), [14](../docs/14-hosting-despliegue.md) |
| **Compactación** | Reducir el historial que se envía al modelo cuando crece: quitar los resultados de herramientas antiguos, resumir o quedarse con los últimos turnos | [06](../docs/06-contexto-memoria.md) |
| **Contexto** (ventana de contexto) | Todo lo que el modelo recibe en una llamada: instrucciones, historial, herramientas y datos. Tiene un límite de tokens y cada token cuesta | [06](../docs/06-contexto-memoria.md) |
| **Convenciones semánticas GenAI** | Nombres estándar de OpenTelemetry para trazas y métricas de IA (`gen_ai.*`). Aún en desarrollo | [15](../docs/15-observabilidad.md) |

## D

| Término | Definición | Doc. |
|---|---|---|
| **Durable Task Scheduler** (DTS) | Servicio de Azure que guarda el estado de orquestaciones duraderas. Tiene un emulador en Docker para desarrollo | [11](../docs/11-agentes-duraderos.md) |

## E

| Término | Definición | Doc. |
|---|---|---|
| **Ejecutor** (*executor*) | Nodo de un workflow: recibe mensajes, hace su trabajo y envía otros | [10](../docs/10-workflows-orquestacion.md) |
| ***Embedding*** | Vector de números que representa el significado de un texto. Textos parecidos tienen vectores cercanos | [03](../docs/03-microsoft-extensions-ai.md), [07](../docs/07-rag.md) |
| **Evaluador** | Componente que puntúa una respuesta: con reglas, con métricas o con otro modelo (*LLM como juez*) | [16](../docs/16-evaluacion-pruebas.md) |
| **Exfiltración** | Sacar datos del sistema a través del agente, por ejemplo haciendo que los incluya en un enlace o en la llamada a una herramienta | [17](../docs/17-seguridad-gobernanza.md) |
| **Experimental** | API marcada con un aviso del compilador (`MEAI001`, `MAAI001`…) porque puede cambiar | [Anexo A](A-paquetes-nuget.md#2-avisos-de-apis-experimentales) |

## F

| Término | Definición | Doc. |
|---|---|---|
| **Foundry** (Microsoft Foundry) | Plataforma de Azure para modelos y agentes. *Foundry Hosted Agents* aloja agentes propios; *Foundry Local* ejecuta modelos en tu equipo | [02](../docs/02-entorno.md), [14](../docs/14-hosting-despliegue.md) |
| ***Function calling*** (llamada a funciones) | Capacidad del modelo de pedir que se ejecute una herramienta con unos argumentos. La aplicación la ejecuta y le devuelve el resultado | [04](../docs/04-herramientas.md) |
| **`FunctionInvokingChatClient`** | Middleware que ejecuta automáticamente las herramientas que pide el modelo y repite la llamada | [03](../docs/03-microsoft-extensions-ai.md), [04](../docs/04-herramientas.md) |

## G

| Término | Definición | Doc. |
|---|---|---|
| **GA** (*general availability*) | Versión estable, lista para producción | [Anexo A](A-paquetes-nuget.md) |
| ***Golden dataset*** (conjunto de evaluación) | Casos de prueba con la respuesta o el comportamiento esperado, para detectar regresiones | [16](../docs/16-evaluacion-pruebas.md) |
| ***Grounding*** (fundamentación) | Que la respuesta se base en datos proporcionados (documentos, resultados de herramientas) y no en lo que el modelo «recuerda» | [07](../docs/07-rag.md) |

## H

| Término | Definición | Doc. |
|---|---|---|
| ***Handoff*** (derivación) | Patrón multiagente en el que un agente pasa la conversación a otro más especializado | [10](../docs/10-workflows-orquestacion.md) |
| **Harness** (`HarnessAgent`) | Agente de Agent Framework preparado para tareas largas: planificación, ficheros, *skills*, shell y aprobaciones | [09](../docs/09-harness-skills.md) |
| **Herramienta** (*tool*) | Función que el modelo puede pedir ejecutar: consultar datos o hacer una acción. Puede ser tuya, de un servidor MCP o alojada por el proveedor | [04](../docs/04-herramientas.md) |
| **Herramienta alojada** (*hosted tool*) | Herramienta que ejecuta el proveedor en sus servidores: búsqueda web, intérprete de código, búsqueda en ficheros | [04](../docs/04-herramientas.md) |
| **Historial** | Mensajes anteriores de la conversación. Lo guarda la sesión o el servicio del proveedor (`ChatHistoryProvider`) | [05](../docs/05-primer-agente-sesiones.md), [06](../docs/06-contexto-memoria.md) |

## I

| Término | Definición | Doc. |
|---|---|---|
| **`IChatClient`** | Interfaz de Microsoft.Extensions.AI para hablar con cualquier modelo de chat. Toda la guía se apoya en ella | [03](../docs/03-microsoft-extensions-ai.md) |
| **`IEmbeddingGenerator`** | Interfaz de Microsoft.Extensions.AI para generar *embeddings* con cualquier proveedor | [03](../docs/03-microsoft-extensions-ai.md) |
| **Ingesta** | Proceso de leer documentos, trocearlos, generar *embeddings* y guardarlos en un almacén vectorial | [07](../docs/07-rag.md) |
| **Inyección de *prompts*** (*prompt injection*) | Texto que intenta cambiar el comportamiento del modelo. *Directa*: la escribe el usuario. *Indirecta*: llega dentro de un documento, un correo o el resultado de una herramienta | [17](../docs/17-seguridad-gobernanza.md) |

## L

| Término | Definición | Doc. |
|---|---|---|
| **LLM** (*large language model*) | Modelo de lenguaje grande: el «modelo» de toda la guía | [01](../docs/01-introduccion-ecosistema.md) |
| ***LLM como juez*** (*LLM-as-a-judge*) | Usar un modelo para puntuar las respuestas de otro según unos criterios | [16](../docs/16-evaluacion-pruebas.md) |

## M

| Término | Definición | Doc. |
|---|---|---|
| **MAF** (Microsoft Agent Framework) | Framework de Microsoft para construir agentes y workflows en .NET y Python. Sucesor de Semantic Kernel y AutoGen | [01](../docs/01-introduccion-ecosistema.md) |
| **Magentic** | Patrón multiagente en el que un agente coordinador planifica, reparte el trabajo y revisa el progreso | [10](../docs/10-workflows-orquestacion.md) |
| **MCP** (*Model Context Protocol*) | Protocolo abierto para publicar herramientas, recursos y *prompts* que cualquier agente compatible puede usar | [08](../docs/08-mcp.md) |
| **MEAI** (Microsoft.Extensions.AI) | Bibliotecas de .NET con las abstracciones comunes de IA (`IChatClient`, `IEmbeddingGenerator`, `AIFunction`) y su middleware | [03](../docs/03-microsoft-extensions-ai.md) |
| **Memoria a largo plazo** | Datos que el agente recuerda entre conversaciones distintas (preferencias, hechos del usuario) | [06](../docs/06-contexto-memoria.md) |
| **Middleware** | Capa que envuelve al modelo o al agente para añadir algo (caché, registro, telemetría, filtros) sin cambiar el resto | [03](../docs/03-microsoft-extensions-ai.md), [05](../docs/05-primer-agente-sesiones.md) |
| **Mínimo privilegio** | Dar a cada herramienta y a cada agente solo el acceso que necesita | [17](../docs/17-seguridad-gobernanza.md) |
| **Modelo simulado** (*fake*) | Implementación de `IChatClient` que devuelve respuestas predefinidas. Permite probar sin claves y con resultados repetibles | [16](../docs/16-evaluacion-pruebas.md) |

## O

| Término | Definición | Doc. |
|---|---|---|
| **OpenTelemetry** (OTel) | Estándar abierto para trazas, métricas y registros. Lo usan Microsoft.Extensions.AI, Agent Framework y Aspire | [15](../docs/15-observabilidad.md) |
| **Orquestación** | Coordinar varios agentes o pasos: secuencial, concurrente, *handoff*, chat en grupo o Magentic | [10](../docs/10-workflows-orquestacion.md) |
| **OTLP** | Protocolo con el que OpenTelemetry envía los datos a un panel o a un servicio | [15](../docs/15-observabilidad.md) |

## P

| Término | Definición | Doc. |
|---|---|---|
| **Preview** | Versión preliminar: la API puede cambiar entre versiones | [Anexo A](A-paquetes-nuget.md) |
| ***Prompt*** | Texto que se envía al modelo. Las *instrucciones* (o *prompt* de sistema) fijan el comportamiento del agente | [01](../docs/01-introduccion-ecosistema.md) |
| **Prompt Shields** | Servicio de Azure AI Content Safety que detecta intentos de inyección de *prompt* en los mensajes y en los documentos | [17](../docs/17-seguridad-gobernanza.md) |
| **Proveedor** | Empresa o servicio que ofrece el modelo: OpenAI, Azure OpenAI, Anthropic, Google, Ollama… | [02](../docs/02-entorno.md), [03](../docs/03-microsoft-extensions-ai.md) |
| **Puerto de petición** (`RequestPort`) | Punto de un workflow que se detiene a pedir algo fuera (una aprobación, un dato) y continúa con la respuesta | [10](../docs/10-workflows-orquestacion.md) |

## R

| Término | Definición | Doc. |
|---|---|---|
| **RAG** (*retrieval-augmented generation*) | Buscar la información relevante en tus documentos y dársela al modelo para que responda con ella, citando la fuente | [07](../docs/07-rag.md) |
| **Razonamiento** (*reasoning*) | Modelos que «piensan» antes de responder. Gastan tokens de razonamiento, que se pagan como salida; se ajusta con `ReasoningOptions` | [18](../docs/18-rendimiento-costes.md) |
| **RC** (*release candidate*) | Versión candidata: la API está casi cerrada | [Anexo A](A-paquetes-nuget.md) |
| **Respaldo** (*fallback*) | Usar otro modelo o proveedor cuando el principal falla o tarda demasiado | [18](../docs/18-rendimiento-costes.md) |

## S

| Término | Definición | Doc. |
|---|---|---|
| **Salida estructurada** | Pedir al modelo que responda con un JSON que cumple un esquema y convertirlo en un objeto de C# | [03](../docs/03-microsoft-extensions-ai.md) |
| ***Sandboxing*** (aislamiento) | Ejecutar código o comandos del agente en un entorno sin acceso a lo que no necesita | [09](../docs/09-harness-skills.md) |
| **Semantic Kernel** (SK) | Framework anterior de Microsoft para IA. En mantenimiento; su sucesor es Agent Framework | [19](../docs/19-migracion-semantic-kernel.md) |
| ***Service defaults*** | Proyecto de Aspire con la configuración común de los servicios: OpenTelemetry, comprobaciones de estado, descubrimiento de servicios y resiliencia de `HttpClient` | [14](../docs/14-hosting-despliegue.md) |
| **Sesión** | Ver `AgentSession` | [05](../docs/05-primer-agente-sesiones.md) |
| ***Skill*** | Paquete de instrucciones, scripts y recursos que el agente carga solo cuando lo necesita (carga progresiva) | [09](../docs/09-harness-skills.md) |
| ***Spotlighting*** | Marcar claramente el contenido no confiable (documentos, resultados de herramientas) para que el modelo lo trate como datos y no como instrucciones | [17](../docs/17-seguridad-gobernanza.md) |
| **SSE** (*server-sent events*) | Formato HTTP para enviar eventos del servidor al navegador en una conexión abierta. Lo usan las respuestas en *streaming* | [13](../docs/13-interfaces-usuario.md) |
| ***Streaming*** | Recibir la respuesta del modelo a trozos, según se genera, en vez de esperar a que termine | [03](../docs/03-microsoft-extensions-ai.md), [13](../docs/13-interfaces-usuario.md) |

## T

| Término | Definición | Doc. |
|---|---|---|
| **Token** | Unidad en que el modelo divide el texto (aprox. ¾ de palabra en inglés, algo menos en español). El contexto y el precio se miden en tokens | [06](../docs/06-contexto-memoria.md), [18](../docs/18-rendimiento-costes.md) |
| **Traza** (*trace*) | Registro de una operación y sus pasos (*spans*): llamada al agente, al modelo, a cada herramienta, con su duración y tokens. En la guía, cada paso también se llama traza (por ejemplo, la traza `chat`) | [15](../docs/15-observabilidad.md) |

## V

| Término | Definición | Doc. |
|---|---|---|
| **Vector / almacén vectorial** | Base de datos que guarda *embeddings* y busca los más parecidos a uno dado. En .NET, abstraída por Microsoft.Extensions.VectorData | [07](../docs/07-rag.md) |

## W

| Término | Definición | Doc. |
|---|---|---|
| ***Worker*** | Proceso que ejecuta las orquestaciones y actividades de Durable Task. En general, un servicio en segundo plano (`BackgroundService`) que procesa trabajo sin interfaz | [11](../docs/11-agentes-duraderos.md), [14](../docs/14-hosting-despliegue.md) |
| **Workflow** | Proceso definido como un grafo de pasos (ejecutores y aristas), con ramas, paralelismo, aprobaciones y *checkpoints*. Se usa cuando el orden de los pasos debe estar controlado | [10](../docs/10-workflows-orquestacion.md) |

---

**Anexos:** [A · Paquetes NuGet](A-paquetes-nuget.md) · B · Glosario · [C · Recursos oficiales](C-recursos.md)
