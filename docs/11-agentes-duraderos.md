# 11 · Agentes duraderos y procesos de larga duración

> **Nivel:** Avanzado · **Requisitos previos:** [05](05-primer-agente-sesiones.md), [10](10-workflows-orquestacion.md)
> **Última verificación:** 2026-12-15 · **.NET:** 10 · **Paquetes:** Microsoft.Agents.AI.DurableTask 1.16.1, Microsoft.Agents.AI.Hosting.AzureFunctions 1.16.1, Microsoft.DurableTask.\*.AzureManaged 1.28.0
> **Estado de las APIs:** extensión duradera **GA** · **Lab:** [`11-durable`](../labs/11-durable) (necesita Docker para el emulador)

## Qué vas a aprender

- Qué problema resuelven los agentes duraderos y cuándo los necesitas.
- Los conceptos de Durable Task que hay debajo: orquestaciones, actividades, eventos externos, temporizadores y entidades.
- Cómo usar agentes dentro de una orquestación y agentes con sesiones guardadas en el backend.
- Las reglas de determinismo que debe cumplir una orquestación.
- Dónde alojarlo: tu propio proceso o Azure Functions, con Durable Task Scheduler.

---

## 1. El problema

Una devolución en Casa Kilovatio dura días: el cliente envía el paquete, el almacén lo recibe, alguien lo revisa y, si el importe es alto, un supervisor aprueba el reembolso. Con lo visto hasta ahora:

- Un agente normal vive en memoria: si el proceso se reinicia (despliegue, caída, escalado), pierde lo que estaba haciendo.
- Los *checkpoints* del documento 10 guardan un workflow, pero **tú** decides cuándo reanudarlo, en qué servidor y qué pasa si dos servidores lo intentan a la vez.
- Mantener un hilo esperando tres días no es una opción.

La **extensión duradera** (*Durable Extension*) de Agent Framework resuelve esto con **Durable Task**: el estado vive en un backend, el proceso puede caer y reiniciarse, varios servidores se reparten el trabajo y, mientras se espera, **no se gasta memoria, CPU ni tokens**.

| Necesitas… | Usa |
|---|---|
| Una conversación normal, que dura minutos | Agente con sesiones (documento 05) |
| Un workflow que pausas y reanudas tú, en un solo servidor | Workflow con *checkpoints* (documento 10) |
| Procesos de horas o días, varios servidores, reintentos y recuperación automática | **Extensión duradera** |

La extensión es GA desde noviembre de 2026 (paquetes 1.16.x, que siguen su propia numeración).

---

## 2. Conceptos de Durable Task

| Concepto | Qué es | En la devolución |
|---|---|---|
| **Orquestación** | El proceso, escrito como código C# normal con `await` | `ProcesoDevolucion` |
| **Actividad** | Un paso con efectos externos (pagos, correos, APIs). Se reintenta si falla | `Reembolsar` |
| **Evento externo** | Un dato que llega de fuera y la orquestación espera | «El almacén recibió el paquete», «el supervisor decide» |
| **Temporizador** | Esperar hasta una fecha o un plazo | Cancelar si el paquete no llega en 14 días |
| **Entidad** | Un objeto con estado, guardado en el backend | La sesión de cada agente duradero |
| **Backend** | Dónde se guarda todo | Durable Task Scheduler (o su emulador) |

### Cómo «espera» una orquestación

Una orquestación no se queda bloqueada. Cada vez que hace `await` sobre una actividad, un evento o un temporizador, **se descarga de memoria** y su historial queda en el backend. Cuando llega lo que esperaba, un *worker* (cualquiera) la **vuelve a ejecutar desde el principio**, pero los `await` que ya tienen resultado en el historial devuelven ese resultado sin repetir nada. A esto se le llama ***replay***.

Por eso funciona tras un reinicio, y por eso hay reglas.

### Reglas de determinismo

El código de una orquestación debe dar **los mismos pasos en el mismo orden** en cada *replay*:

| No hagas en una orquestación | Haz |
|---|---|
| `DateTime.Now`, `DateTime.UtcNow` | `contexto.CurrentUtcDateTime` |
| `Guid.NewGuid()`, `Random` | `contexto.NewGuid()`, o genéralo en una actividad |
| Llamadas HTTP, base de datos, ficheros | Una actividad |
| Llamar a un `IChatClient` o a un `AIAgent` normal | Un **agente duradero** (`contexto.GetAgent`) |
| `Task.Delay`, `Thread.Sleep` | `contexto.CreateTimer` o un evento con plazo |
| Leer configuración que puede cambiar | Pásala en la entrada |

Las actividades sí pueden hacer todo eso, pero **pueden ejecutarse más de una vez** (si el proceso cae justo después de terminar). Hazlas **idempotentes**: en el lab, el reembolso usa el número de pedido como clave para que un reintento no pague dos veces.

Consulta las [restricciones de código de las orquestaciones](https://learn.microsoft.com/azure/azure-functions/durable/durable-functions-code-constraints).

---

## 3. Agentes duraderos

La extensión añade dos cosas a Agent Framework.

### Agentes dentro de una orquestación

Registras los agentes y, dentro de la orquestación, los obtienes con `contexto.GetAgent`:

```csharp
public sealed class ProcesoDevolucion : TaskOrchestrator<SolicitudDevolucion, ResultadoDevolucion>
{
    public override async Task<ResultadoDevolucion> RunAsync(TaskOrchestrationContext contexto, SolicitudDevolucion solicitud)
    {
        // 1. Esperar el paquete, con plazo
        PaqueteRecibido paquete;
        try
        {
            paquete = await contexto.WaitForExternalEvent<PaqueteRecibido>("PaqueteRecibido", solicitud.PlazoPaquete);
        }
        catch (TaskCanceledException)
        {
            return new ResultadoDevolucion(solicitud.Pedido, "cancelada", "El paquete no llegó dentro del plazo.");
        }

        // 2. Un agente revisa la nota del almacén (respuesta estructurada)
        DurableAIAgent inspector = contexto.GetAgent("inspector");
        AgentSession sesion = await inspector.CreateSessionAsync();
        AgentResponse<Inspeccion> inspeccion = await inspector.RunAsync<Inspeccion>($"Nota del almacén: {paquete.NotaAlmacen}…", sesion);

        // 3. Importes altos: esperar al supervisor hasta 48 horas
        if (solicitud.Importe > 100)
        {
            DecisionSupervisor decision = await contexto.WaitForExternalEvent<DecisionSupervisor>("DecisionSupervisor", TimeSpan.FromHours(48));
            // …
        }

        // 4. Reembolsar con reintentos
        string referencia = await contexto.CallActivityAsync<string>(nameof(Reembolsar), solicitud,
            new TaskOptions(new TaskRetryOptions(new RetryPolicy(maxNumberOfAttempts: 3, firstRetryInterval: TimeSpan.FromSeconds(5)))));
        // …
    }
}
```

La respuesta del agente **queda en el historial**: si el proceso se reinicia después de la inspección, en el *replay* no se vuelve a llamar al modelo. Pagas los tokens una vez.

Desde fuera, una API o una consola inicia la orquestación y le envía eventos con `DurableTaskClient`:

```csharp
await durable.ScheduleNewOrchestrationInstanceAsync(nameof(ProcesoDevolucion), solicitud,
    new StartOrchestrationOptions(InstanceId: $"devolucion-{pedido}"));

await durable.RaiseEventAsync($"devolucion-{pedido}", "PaqueteRecibido", new PaqueteRecibido("Llega completo y precintado"));

OrchestrationMetadata? estado = await durable.GetInstanceAsync($"devolucion-{pedido}", getInputsAndOutputs: true);
```

Un identificador propio (`devolucion-1003`) permite consultar y enviar eventos sin guardar nada más. **Comprueba antes si ya hay una en curso** (`GetInstanceAsync(...) is { IsRunning: true }`): en nuestras pruebas con el backend en memoria, programar de nuevo el mismo identificador no dio error.

`contexto.SetCustomStatus("Esperando el paquete")` publica un estado legible que ves con `GetInstanceAsync` y en el panel del backend.

### Agentes con sesiones duraderas

Un agente registrado en la extensión también se puede usar **fuera** de una orquestación. Su sesión se guarda como una **entidad** en el backend, no en memoria:

```csharp
AIAgent atencion = host.Services.GetDurableAgentProxy("atencion");
AgentSession sesion = await atencion.CreateSessionAsync();
await atencion.RunAsync("Hola", sesion);

// La sesión serializada solo es una referencia; el historial está en el backend.
JsonElement referencia = await atencion.SerializeSessionAsync(sesion);
```

Es útil cuando varios servidores atienden la misma conversación o cuando no quieres gestionar tú el almacén de sesiones del documento 05. Al registrar el agente puedes darle un **TTL**: si la sesión no se usa en ese tiempo, se borra.

```csharp
opciones.AddAIAgent(agenteAtencion, timeToLive: TimeSpan.FromDays(30));
```

### Registro

```csharp
services.ConfigureDurableAgents(
    opciones =>
    {
        opciones.AddAIAgent(inspector);
        opciones.AddAIAgent(atencion, timeToLive: TimeSpan.FromDays(30));
    },
    workerBuilder: worker =>
    {
        worker.UseDurableTaskScheduler(conexion);
        worker.AddTasks(registro =>
        {
            registro.AddOrchestrator<ProcesoDevolucion>();
            registro.AddActivity<Reembolsar>();
        });
    },
    clientBuilder: cliente => cliente.UseDurableTaskScheduler(conexion));
```

Los agentes duraderos usan **entidades**. El backend debe soportarlas: Durable Task Scheduler sí; el backend en memoria para pruebas (`Microsoft.DurableTask.InProcessTestHost`, preview), **no** («Durable entities are not supported by the current backend configuration»).

### Workflows duraderos

La extensión también puede ejecutar un workflow del documento 10 como orquestación, con cada paso guardado en el backend:

```csharp
services.ConfigureDurableWorkflows(opciones => opciones.AddWorkflow(ConstruirWorkflow()), workerBuilder: …, clientBuilder: …);

IWorkflowClient workflows = host.Services.GetRequiredService<IWorkflowClient>();
IStreamingWorkflowRun ejecucion = await workflows.StreamAsync("devoluciones", solicitud);
await foreach (WorkflowEvent evento in ejecucion.WatchStreamAsync())
{
    if (evento is DurableWorkflowWaitingForInputEvent espera)
    {
        await ejecucion.SendResponseAsync(espera, new DecisionSupervisor(true, "OK"));
    }
}
```

> **No verificado en esta guía.** Este código compila con la versión 1.16.1, pero con el backend en memoria la ejecución no avanzó, y el emulador no se probó en esta revisión. Úsalo a partir de los [ejemplos oficiales](https://github.com/microsoft/agent-framework-durable-extension).

---

## 4. Dónde se ejecuta

### Backend: Durable Task Scheduler

**Durable Task Scheduler** es el backend gestionado de Azure para Durable Task: guarda el estado, reparte el trabajo entre *workers* e incluye un panel para ver cada orquestación y cada agente.

Para desarrollo hay un **emulador** en Docker:

```powershell
docker run -d --name dts-emulador -p 8080:8080 -p 8082:8082 mcr.microsoft.com/dts/dts-emulator:latest
```

- Puerto 8080: conexión de la aplicación (`Endpoint=http://localhost:8080;TaskHub=default;Authentication=None`).
- Puerto 8082: panel web.
- El emulador guarda el estado **en memoria**: sobrevive a reinicios de tu aplicación, pero no del contenedor.

En Azure, la cadena de conexión usa identidad administrada (`Authentication=ManagedIdentity`), sin claves. Consulta cómo [desarrollar con Durable Task Scheduler](https://learn.microsoft.com/azure/azure-functions/durable/durable-task-scheduler/develop-with-durable-task-scheduler).

### Proceso propio o Azure Functions

| | Proceso propio | Azure Functions |
|---|---|---|
| Paquetes | `Microsoft.Agents.AI.DurableTask` + `Microsoft.DurableTask.Client/Worker.AzureManaged` | `Microsoft.Agents.AI.Hosting.AzureFunctions` |
| Dónde | Consola, servicio, contenedor, Kubernetes, tu API | Azure Functions (plan Flex Consumption) |
| Escalado | Lo gestionas tú (más *workers*) | Automático, incluso a cero |
| Extras | Control total del proceso | Endpoints HTTP generados, disparador de servidor MCP |

En ambos casos el código de agentes y orquestaciones es el mismo.

---

## 5. Pruebas

- **Orquestaciones sin agentes:** `Microsoft.DurableTask.InProcessTestHost` (preview) ejecuta orquestaciones en memoria, sin Docker. Con él verificamos que la devolución espera el paquete y se cancela al vencer el plazo.
- **Orquestaciones con agentes duraderos:** necesitan un backend con entidades. Usa el emulador en las pruebas de integración y un `IChatClient` simulado para no llamar al modelo.
- **Lógica de negocio:** sácala a clases normales y pruébala sin Durable Task. La orquestación solo debería encadenar pasos.

---

## 6. Lab

El lab [`11-durable`](../labs/11-durable) es una consola que hace de *worker* y de cliente a la vez. Necesita un modelo configurado y el emulador en marcha. Si usas otra dirección o un Durable Task Scheduler en Azure, indica la cadena de conexión en `DurableTask:Conexion`.

1. Arranca el emulador (comando de la sección 4) y abre el panel en `http://localhost:8082`.
2. `dotnet run` y escribe `nueva 2001`. Con `estado 2001` verás «Esperando el paquete en el almacén».
3. Escribe `salir`. La orquestación sigue en el backend: compruébalo en el panel.
4. Vuelve a ejecutar `dotnet run` y escribe `paquete 2001 llega completo y precintado`. La devolución se reanuda, el inspector la revisa y, al ser menos de 100 €, se reembolsa.
5. `nueva 1003` (599 €) y `paquete 1003 llega completo`: queda esperando al supervisor. `aprobar 1003` la termina.
6. Repite con `nueva 1003` y `paquete 1003 pantalla rota por un golpe`: el inspector debería rechazarla.
7. `nueva 2001 1` (plazo de un minuto) y no envíes el paquete: a los 60 segundos, `estado 2001` mostrará «cancelada».
8. `chat Hola, soy Marta`, `salir`, `dotnet run`, `chat ¿Cómo me llamo?`: la conversación se recupera del backend.

> **Verificación del lab:** compila con las versiones indicadas. La orquestación (espera del paquete y plazo vencido) se probó aparte, con un backend en memoria. El lab necesita el emulador y **no se ejecutó** en esta revisión (ni con modelos reales).

---

## Resumen

- La **extensión duradera** guarda el estado de agentes, orquestaciones y workflows en un backend: sobreviven a reinicios, se reparten entre servidores y esperan días **sin coste**.
- Una **orquestación** se reanuda haciendo *replay* de su historial: debe ser **determinista**. Los efectos externos van en **actividades**, que deben ser idempotentes.
- `contexto.GetAgent` usa un agente dentro de una orquestación; su respuesta queda en el historial y no se repite.
- `GetDurableAgentProxy` da un agente cuya **sesión vive en el backend**, con TTL opcional.
- El backend es **Durable Task Scheduler** (emulador en Docker para desarrollo). Alójalo en tu propio proceso o en **Azure Functions**.

**Anterior:** [10 · Workflows y orquestación](10-workflows-orquestacion.md) · **Siguiente:** [12 · A2A e interoperabilidad](12-a2a-interoperabilidad.md)

## Para saber más

- [Extensión duradera de Agent Framework (Microsoft Learn)](https://learn.microsoft.com/agent-framework/integrations/durable-extension)
- [Repositorio y ejemplos de la extensión duradera](https://github.com/microsoft/agent-framework-durable-extension)
- [Durable Task Scheduler](https://learn.microsoft.com/azure/azure-functions/durable/durable-task-scheduler/durable-task-scheduler)
- [Restricciones de código de las orquestaciones](https://learn.microsoft.com/azure/azure-functions/durable/durable-functions-code-constraints)
