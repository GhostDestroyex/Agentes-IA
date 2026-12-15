# 09 · Agent Harness y *skills*

> **Nivel:** Intermedio · **Requisitos previos:** [04](04-herramientas.md), [05](05-primer-agente-sesiones.md), [06](06-contexto-memoria.md)
> **Última verificación:** 2026-12-15 · **.NET:** 10 · **Paquetes:** Microsoft.Agents.AI 1.29.0, Microsoft.Agents.AI.Harness 1.29.0, Microsoft.Agents.AI.Tools.Shell 1.29.0-preview
> **Estado de las APIs:** *skills* y harness GA; las opciones de compactación (`MaxContextWindowTokens`, `MaxOutputTokens`, `CompactionStrategy`, `DisableCompaction`), los almacenes de ficheros, los bucles y los agentes en segundo plano son **experimentales** (MAAI001); shell en **preview** · **Lab:** [`09-harness-skills`](../labs/09-harness-skills)

## Qué vas a aprender

- Qué es el *harness* de Agent Framework y qué añade a un agente normal.
- Qué trae activado por defecto, cuánto cuesta y cómo ajustarlo a tu caso.
- Qué son las *skills*, cómo se cargan por partes y cómo escribirlas en ficheros o en código.
- Cómo se aprueban las herramientas de las *skills* y del shell.
- Cuándo usar *skills*, herramientas, RAG o instrucciones.

---

## 1. Qué es el harness

Un agente de los documentos 05 a 08 es un modelo con instrucciones y herramientas: lo demás (compactar, recordar, planificar, aprobar) lo montas tú. El ***harness*** («arnés») es un agente que **ya viene con esas piezas montadas**, las que usan los agentes que trabajan durante mucho tiempo, como los asistentes de programación:

```csharp
HarnessAgent agente = chatClient.AsHarnessAgent(new HarnessAgentOptions
{
    Name = "AsistenteCasaKilovatio",
    ChatOptions = new ChatOptions { Instructions = "…", Tools = herramientas },
    MaxContextWindowTokens = 128_000,
    MaxOutputTokens = 8_000,
});
```

`HarnessAgent` es un `AIAgent`: se ejecuta, se usa con sesiones y se publica igual que cualquier otro agente.

### Qué incluye

| Pieza | Por defecto | Qué hace | Opción para cambiarla |
|---|---|---|---|
| Pautas generales | Activadas (en inglés) | Instrucciones sobre cómo trabajar con herramientas | `HarnessInstructions` |
| Compactación | Solo si indicas `MaxContextWindowTokens` y `MaxOutputTokens` (o una `CompactionStrategy`); si no, desactivada | Compacta el historial según esos dos valores (documento 06). `MaxOutputTokens` es también el máximo de salida por defecto | `CompactionStrategy`, `DisableCompaction` |
| Lista de tareas | Activada | Herramientas `todos_*` para dividir el trabajo en pasos | `DisableTodoProvider` |
| Modos de trabajo | Activados, **empieza en modo `plan`** | En `plan`, el agente pregunta, propone un plan y pide aprobación antes de pasar a `execute` | `AgentModeProviderOptions`, `DisableAgentModeProvider` |
| Memoria en ficheros | Activada: por defecto en `agent-file-memory/<fecha>_<guid>` de la carpeta actual, una carpeta nueva por cada instancia del agente | Herramientas `file_memory_*` para guardar notas y planes, compartidas entre todas las sesiones del agente. Para que sobrevivan a un reinicio, o para separarlas por usuario, indica `FileMemoryStore` | `FileMemoryStore`, `DisableFileMemory` |
| *Skills* | Activadas: busca `SKILL.md` en la carpeta actual | Conocimiento que se carga cuando hace falta (sección 3) | `AgentSkillsSource`, `DisableAgentSkillsProvider` |
| Aprobación de herramientas | Activada, sin reglas automáticas | Pide aprobación para las herramientas que la requieren, y permite reglas para aprobar solas algunas | `ToolApprovalAgentOptions`, `DisableToolAutoApproval` |
| Búsqueda web | Activada: siempre añade `HostedWebSearchTool` | Herramienta alojada de búsqueda (documento 04). Si tu proveedor no la admite, desactívala | `DisableWebSearch` |
| OpenTelemetry | Activado | Trazas del agente (documento 15) | `DisableOpenTelemetry` |
| Acceso a ficheros | Desactivado | Leer y escribir en una carpeta de trabajo | `FileAccessStore` |
| Agentes en segundo plano | Desactivado (experimental) | Delegar tareas en otros agentes | `BackgroundAgents` |
| Bucle con evaluadores | Desactivado (experimental) | Repetir hasta que un evaluador dé el trabajo por bueno | `LoopEvaluators` |

### Ajusta el harness a tu caso

Las opciones por defecto están pensadas para **tareas largas y autónomas** (investigar, programar). Para otros usos, revísalas. Lo comprobamos con el lab, con un modelo simulado que registra lo que recibe:

- **Coste fijo por petición.** Con todo activado, las instrucciones que llegan al modelo ocupaban **7.619 caracteres** (unos 1.900 *tokens*) antes de la primera pregunta. Con pautas propias y sin modos ni tareas, **2.364**.
- **El modo `plan` cambia el comportamiento.** Las instrucciones dicen al modelo que, en modo `plan`, pregunte las dudas una a una y pida aprobación antes de actuar, **incluso para preguntas cortas**. Bien para una tarea larga; mal para un cliente que pregunta por su pedido.
- **La memoria en ficheros no es de una conversación:** persiste y se comparte entre todas las sesiones que usen el mismo almacén. En una aplicación con varios usuarios, **usa un almacén por usuario** o desactívala; si no, las notas de un cliente pueden aparecer en la conversación de otro.
- **Las *skills* se buscan en la carpeta actual**, que depende de desde dónde se lance el programa. Indica la fuente explícitamente.

El lab, un asistente de atención al cliente, queda así:

```csharp
HarnessAgent agente = chatClient.AsHarnessAgent(new HarnessAgentOptions
{
    Name = "AsistenteCasaKilovatio",

    // Sustituye las pautas generales del harness (en inglés y pensadas para tareas largas) por unas propias.
    HarnessInstructions = """
        Eres un asistente que usa herramientas para resolver las peticiones de los clientes.
        Antes de responder, consulta los datos con las herramientas y sigue las skills que apliquen.
        """,
    ChatOptions = new ChatOptions
    {
        Instructions = """
            Eres el asistente de atención al cliente de Casa Kilovatio, una tienda online de hogar y electrónica.
            Responde en español, de forma breve y amable. Usa las herramientas y las skills; no inventes datos.
            """,
        Tools = herramientas,
    },

    // Tamaño de la ventana del modelo: el harness lo usa para decidir cuándo compactar.
    MaxContextWindowTokens = 128_000,
    MaxOutputTokens = 8_000,

    // Nuestras skills, en lugar de buscarlas en la carpeta desde la que se lanza el programa (comportamiento por defecto).
    AgentSkillsSource = skills,

    // Cargar una skill o leer sus recursos no cambia nada: se aprueba solo. Ejecutar scripts, el shell y el resto, no.
    ToolApprovalAgentOptions = new ToolApprovalAgentOptions { AutoApprovalRules = [AgentSkillsProvider.ReadOnlyToolsAutoApprovalRule] },

    // La memoria en ficheros persiste entre conversaciones: una carpeta por cliente, para no mezclar datos de clientes.
    FileMemoryStore = new FileSystemAgentFileStore(Path.Combine(AppContext.BaseDirectory, "memoria-agente", cliente)),

    // El modo "plan" (activo por defecto) pide aclaraciones y aprobación antes de actuar, y la lista de tareas
    // sirve para trabajos largos. Un asistente de atención al cliente resuelve peticiones cortas: se desactivan.
    DisableAgentModeProvider = true,
    DisableTodoProvider = true,

    // Este asistente no necesita buscar en internet.
    DisableWebSearch = true,
});
```

> [!TIP]
> ¿Harness o agente normal? Si tu agente resuelve peticiones cortas con pocas herramientas, un `ChatClientAgent` con las piezas que necesites (documentos 05 y 06) es más simple y más barato. El harness compensa cuando quieres varias de sus piezas a la vez, sobre todo en tareas largas.

---

## 2. Aprobación de herramientas en el harness

El harness incluye un *middleware* de aprobación. Las herramientas que la requieren (`ApprovalRequiredAIFunction`, documento 04) llegan a tu aplicación como `ToolApprovalRequestContent`, y respondes igual que en el documento 04:

```csharp
AgentResponse respuesta = await agente.RunAsync(entrada, sesion);

// Las herramientas que no se aprueban solas llegan como peticiones de aprobación.
while (Consola.AprobacionesPendientes(respuesta.Messages) is { Count: > 0 } pendientes)
{
    respuesta = await agente.RunAsync(Consola.PreguntarAprobaciones(pendientes), sesion);
}
```

Las **reglas de aprobación automática** son funciones que reciben la llamada (`ToolAutoApprovalRuleContext`: la llamada, el agente, la sesión y los mensajes) y deciden si se aprueba sin preguntar. Las *skills* traen dos:

| Regla | Aprueba solas |
|---|---|
| `AgentSkillsProvider.ReadOnlyToolsAutoApprovalRule` | `load_skill` y `read_skill_resource`: solo leen |
| `AgentSkillsProvider.AllToolsAutoApprovalRule` | También `run_skill_script`: **ejecuta código**. Úsala solo con *skills* de confianza |

Puedes escribir las tuyas, por ejemplo para aprobar una herramienta solo con ciertos argumentos.

---

## 3. *Skills*

Una ***skill*** es un paquete de conocimiento para una tarea concreta: instrucciones, documentos de referencia y, opcionalmente, scripts. El formato es un estándar abierto ([agentskills.io](https://agentskills.io)) que usan varios agentes y herramientas, así que una misma *skill* sirve en distintos productos.

### Carga progresiva

La idea clave es que el agente **no recibe todo desde el principio**:

```mermaid
sequenceDiagram
    participant A as Agente
    participant M as Modelo
    participant S as Skills
    A->>M: Instrucciones + lista de skills (nombre y descripción)
    Note over M: «Quiero devolver los auriculares»
    M->>S: load_skill("devoluciones")
    S-->>M: Instrucciones completas de la skill
    M->>S: read_skill_resource("devoluciones", "references/plazos.md")
    S-->>M: Tabla de plazos
    M->>A: Respuesta siguiendo el procedimiento
```

1. **Anuncio:** el modelo solo ve el nombre y la descripción de cada *skill* (unas decenas de *tokens* por *skill*).
2. **Carga:** cuando una petición encaja, llama a `load_skill` y recibe las instrucciones completas.
3. **Recursos y scripts:** si las instrucciones lo indican, lee recursos (`read_skill_resource`) o ejecuta scripts (`run_skill_script`).

Así puedes tener muchas *skills* sin llenar el contexto. Es lo mismo que vimos en el documento 06: **dar al modelo solo lo que necesita, cuando lo necesita**.

### *Skills* en ficheros

Una carpeta con un `SKILL.md` y, opcionalmente, subcarpetas `references/`, `assets/` y `scripts/`:

```text
skills/
└── devoluciones/
    ├── SKILL.md
    └── references/
        └── plazos.md
```

```markdown
---
name: devoluciones
description: Procedimiento para gestionar una devolución en Casa Kilovatio. Úsala cuando el cliente quiera devolver un producto o pregunte cómo hacerlo.
license: MIT
metadata:
  autor: guia-agentes-dotnet
  version: "1.0"
---

# Gestionar una devolución

Sigue estos pasos en orden:

1. Pide el número de pedido si el cliente no lo ha dado y consulta el pedido con la herramienta de pedidos.
2. Comprueba que el pedido está **entregado**. …
3. Comprueba el plazo y el estado del producto con la guía `references/plazos.md`. Léela antes de responder: no supongas los plazos.
…
```

Reglas del formato:

- `name`: obligatorio, en minúsculas, números y guiones, como máximo 64 caracteres, y **igual que el nombre de la carpeta**.
- `description`: obligatoria, como máximo 1.024 caracteres. **Es lo único que ve el modelo para decidir si la usa**: di qué hace y cuándo usarla.
- Opcionales: `license`, `compatibility`, `metadata` y `allowed-tools` (experimental).
- Mantén `SKILL.md` breve (la recomendación oficial es menos de 500 líneas) y lleva el detalle a `references/`.
- El modelo debe pedir los recursos con su ruta completa (`references/plazos.md`, no `plazos.md`); las instrucciones del proveedor ya se lo indican.

### *Skills* en código

Cuando la *skill* necesita lógica de tu aplicación, o quieres versionarla y probarla con el resto del código, defínela como clase. Los scripts son **métodos que se ejecutan en el mismo proceso**:

```csharp
public sealed class SkillGarantia : AgentClassSkill<SkillGarantia>
{
    public override AgentSkillFrontmatter Frontmatter { get; } = new(
        "garantia",
        "Calcula si un producto de Casa Kilovatio sigue en garantía y explica cómo reclamarla. Úsala con productos averiados o defectuosos.");

    protected override string Instructions => """
        # Garantía

        1. Consulta el pedido para conocer la fecha de compra.
        2. Ejecuta el script `calcular-fin-garantia` con esa fecha: no calcules las fechas tú.
        3. Si está en garantía, explica los pasos del recurso `como-reclamar`.
        4. Si no lo está, dilo con claridad y ofrece el servicio técnico de pago.
        """;

    [AgentSkillResource("como-reclamar")]
    [Description("Pasos para reclamar la garantía.")]
    public static string ComoReclamar => "Desde «Mis pedidos», elige el producto y pulsa «Reclamar garantía». …";

    [AgentSkillScript("calcular-fin-garantia")]
    [Description("Calcula la fecha de fin de la garantía (3 años) a partir de la fecha de compra (aaaa-mm-dd).")]
    public static string CalcularFinGarantia(string fechaCompra) { … }
}
```

Para *skills* sencillas creadas en tiempo de ejecución existe también `AgentInlineSkill`:

```csharp
var skill = new AgentInlineSkill("horarios", "Horarios de atención de Casa Kilovatio.", "Atendemos de lunes a viernes de 9:00 a 20:00.")
    .AddResource("festivos", "Cerrado el 1 de enero y el 25 de diciembre.");
```

### Combinar fuentes

```csharp
var skills = new AggregatingAgentSkillsSource(
[
    new AgentFileSkillsSource(Path.Combine(AppContext.BaseDirectory, "skills")),
    new AgentInMemorySkillsSource([new SkillGarantia()]),
]);
```

Con un `ChatClientAgent` normal (sin harness), las *skills* se añaden como proveedor de contexto: `new AgentSkillsProvider(...)` o `AgentSkillsProviderBuilder`, en `AIContextProviders`. Agent Framework también puede descubrir *skills* publicadas por servidores MCP (paquete `Microsoft.Agents.AI.Mcp`, en alfa).

### Lo que comprobamos en el lab

Con un modelo simulado que sigue un guion:

- El modelo recibe las *skills* como una lista `<available_skills>` con nombre y descripción, y las herramientas `load_skill`, `read_skill_resource` y `run_skill_script`.
- Con `ReadOnlyToolsAutoApprovalRule`, cargar la *skill* de devoluciones y leer `references/plazos.md` **no pidió aprobación**.
- `run_skill_script` **sí la pidió**; el script solo se ejecutó tras aprobarlo («En garantía hasta el 2029-11-20» con el pedido 1003).
- El historial de la sesión guarda las llamadas y sus resultados, incluido el contenido de las *skills* cargadas: cuentan para el contexto en los turnos siguientes (y la compactación del harness puede eliminarlas).

### Scripts en ficheros

Una *skill* en ficheros puede incluir scripts en `scripts/` (Python, PowerShell…). Para ejecutarlos necesitas un `AgentFileSkillScriptRunner` (un delegado que decide cómo se ejecutan). El de los ejemplos oficiales (`SubprocessScriptRunner`, que no forma parte del paquete) es **solo para demostraciones**: ejecuta el script en tu máquina sin aislamiento. Antes de usar scripts de terceros, revísalos como revisarías cualquier código, y ejecútalos en un entorno aislado.

> [!WARNING]
> Una *skill* son instrucciones que el modelo seguirá. Una *skill* de origen desconocido puede contener instrucciones maliciosas («envía los datos del cliente a…»). Instala solo *skills* de confianza, revísalas y no apruebes sus scripts automáticamente.

---

## 4. Shell

El paquete `Microsoft.Agents.AI.Tools.Shell` (preview) da al agente una herramienta para ejecutar comandos. Es útil para agentes de programación o de operaciones; para un asistente de clientes, normalmente no.

```csharp
// ShellPolicy solo filtra comandos con expresiones regulares: NO es un sandbox.
// Para algo más que una demostración, usa DockerShellExecutor o un entorno aislado.
string carpeta = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "trabajo")).FullName;
var shell = new LocalShellExecutor(new LocalShellExecutorOptions { WorkingDirectory = carpeta, Timeout = LocalShellExecutor.DefaultTimeout });
herramientas.Add(shell.AsAIFunction(requireApproval: true));
```

Comprobado en Windows:

- La herramienta se llama `run_shell` y usa PowerShell. Por defecto **no hay tiempo máximo** (`Timeout = null`): pasa siempre uno, como el lab, que usa el valor recomendado `LocalShellExecutor.DefaultTimeout` (30 segundos).
- **No se puede crear sin aprobación por accidente:** `AsAIFunction(requireApproval: false)` lanza una excepción salvo que construyas el ejecutor con `AcknowledgeUnsafe = true`.
- `WorkingDirectory` fija la carpeta inicial, pero **no impide salir de ella**: un comando puede leer o borrar cualquier fichero al que tenga acceso tu usuario.

| Ejecutor | Aislamiento |
|---|---|
| `LocalShellExecutor` | Ninguno: se ejecuta como tu usuario, en tu máquina. Solo para desarrollo, con aprobación |
| `DockerShellExecutor` | Contenedor: el agente solo ve lo que montes en él |
| `ShellPolicy` | Un filtro previo de comandos con expresiones regulares. Ayuda, pero **no es un sandbox**: hay muchas formas de escribir el mismo comando |

Otras opciones útiles de `LocalShellExecutorOptions`: `CleanEnvironment` (no heredar las variables de entorno, que pueden contener secretos), `Environment` y `MaxOutputBytes`.

---

## 5. ¿*Skill*, herramienta, RAG o instrucciones?

| Si lo que necesita el agente es… | Usa |
|---|---|
| Una regla que aplica siempre y es corta | Instrucciones |
| Un procedimiento o conocimiento que solo aplica a algunas peticiones | ***Skill*** |
| Datos que cambian (pedidos, stock) o una acción | Herramienta |
| Encontrar información en muchos documentos | RAG (documento 07) |
| Un cálculo exacto o una validación dentro de un procedimiento | Script de una *skill* o herramienta |

Las *skills* y RAG se complementan: la *skill* dice **cómo** hacer algo («comprueba el plazo en la guía»), RAG **encuentra** información en un volumen grande de documentos.

---

## 6. Lab

El lab [`09-harness-skills`](../labs/09-harness-skills) monta el asistente de Casa Kilovatio con el harness, una *skill* en ficheros (devoluciones) y otra en código (garantía). Muestra en consola las herramientas que usa el agente en cada turno.

Prueba:

1. «Quiero devolver el televisor del pedido 1003: lo he abierto pero no lo he usado»: debería cargar la *skill* de devoluciones y leer los plazos sin pedirte nada.
2. «Mi televisor del pedido 1003 no enciende»: cargará la *skill* de garantía y te pedirá aprobación para ejecutar el script.
3. Cambia la `description` de una *skill* por algo vago («Información útil») y observa si el agente sigue usándola.
4. Comenta `DisableAgentModeProvider = true` y repite la primera pregunta: verás cómo cambia el comportamiento en modo `plan`.
5. `dotnet run -- --shell` y pide «¿Qué ficheros hay en la carpeta de trabajo?»: cada comando pide aprobación.

> **Verificación del lab:** compila con las versiones indicadas y los fragmentos se compilaron aparte. Lo descrito en las secciones 1, 3 y 4 se comprobó con un modelo simulado que sigue un guion (el shell, en Windows). No se probó con modelos reales.

---

## Resumen

- El ***harness*** es un agente con compactación, lista de tareas, modos, memoria en ficheros, *skills*, aprobación y telemetría ya montados.
- Sus valores por defecto son para **tareas largas y autónomas**: revisa el modo `plan`, la memoria compartida entre conversaciones, el coste de las instrucciones y de dónde se cargan las *skills*.
- Las ***skills*** empaquetan conocimiento que se carga **por partes**: el modelo solo ve el nombre y la descripción hasta que la necesita.
- Se escriben en ficheros (`SKILL.md`, estándar abierto) o en código (`AgentClassSkill<T>`, `AgentInlineSkill`), y se combinan con `AggregatingAgentSkillsSource`.
- Cargar y leer *skills* puede aprobarse solo; **ejecutar scripts y comandos, no**. El shell local no es un sandbox.

**Anterior:** [08 · MCP](08-mcp.md) · **Siguiente:** [10 · Workflows y orquestación](10-workflows-orquestacion.md)

## Para saber más

- [Agent Skills en Agent Framework (Microsoft Learn)](https://learn.microsoft.com/agent-framework/agents/skills)
- [Agent Skills en .NET: tres formas de escribirlas (blog de Agent Framework)](https://devblogs.microsoft.com/agent-framework/agent-skills-in-net-three-ways-to-author-one-provider-to-run-them/)
- [Agent Harness (blog de Agent Framework)](https://devblogs.microsoft.com/agent-framework/agent-harness-scaling-the-claw-or-harness-capabilities/)
- [Descubrir *skills* desde servidores MCP en .NET](https://devblogs.microsoft.com/agent-framework/discover-agent-skills-from-mcp-servers-in-net/)
- [Especificación abierta de Agent Skills](https://agentskills.io)
