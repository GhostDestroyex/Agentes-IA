# 12 · Interoperabilidad: A2A y otros SDK de agentes

> **Nivel:** Intermedio-avanzado · **Requisitos previos:** [05](05-primer-agente-sesiones.md), [08](08-mcp.md)
> **Última verificación:** 2026-12-15 · **.NET:** 10 · **Paquetes:** Microsoft.Agents.AI.A2A 1.29.0-rc1, Microsoft.Agents.AI.Hosting.A2A.AspNetCore 1.29.0-preview.261207.1, A2A 1.0.0-preview4, Microsoft.Agents.AI.GitHub.Copilot 1.28.0
> **Estado de las APIs:** cliente A2A en **RC**; alojamiento A2A en **preview** y experimental (MEAI001, MAAI001) · **Labs:** [`12-a2a-servidor`](../labs/12-a2a-servidor), [`12-a2a-cliente`](../labs/12-a2a-cliente)

## Qué vas a aprender

- Qué es A2A y en qué se diferencia de MCP.
- Cómo publicar un agente por A2A con su tarjeta (*agent card*) y cómo descubrir y usar un agente remoto.
- Por qué el agente publicado necesita un almacén de sesiones y aislamiento por usuario.
- Qué medidas de seguridad tomar al llamar a agentes de otros.
- Cómo usar desde Agent Framework agentes de otros SDK: GitHub Copilot y Microsoft Foundry.

---

## 1. A2A y MCP

Los dos protocolos conectan un agente con algo externo, pero a niveles distintos:

| | MCP (documento 08) | A2A |
|---|---|---|
| Qué conecta | Un agente con **herramientas y datos** | Un agente con **otro agente** |
| Quién decide | El agente que llama: la herramienta hace lo que se le pide | El agente remoto razona por su cuenta |
| Interacción | Llamada y resultado | Conversación con contexto, tareas que pueden durar, *streaming* |
| Descubrimiento | Lista de herramientas del servidor | Tarjeta en `/.well-known/agent-card.json` |
| Ejemplo | «Consulta el pedido 1003» | «Servicio técnico: el cliente dice que su robot no carga, ¿qué hacemos?» |

Usa **A2A** cuando el otro lado es un agente con su propio conocimiento y su propio equipo, desplegado aparte y quizá escrito con otra tecnología (Python, Java, otro framework). Usa **MCP** cuando el otro lado son funciones.

**A2A** (*Agent2Agent*) es un protocolo abierto de la Linux Foundation. La versión 1.0 de la especificación es estable; el SDK de .NET (`A2A`) sigue en preview y Agent Framework lo envuelve para que un agente remoto sea un `AIAgent` más.

---

## 2. Publicar un agente

### La tarjeta

La **tarjeta del agente** dice quién es, qué sabe hacer y cómo llamarlo. Es lo primero que lee otro agente:

```csharp
public static AgentCard Tarjeta(string url) => new()
{
    Name = "ServicioTecnicoCasaKilovatio",
    Description = "Servicio técnico de Casa Kilovatio: garantía, averías y reparaciones.",
    Version = "1.0.0",
    DefaultInputModes = ["text/plain"],
    DefaultOutputModes = ["text/plain"],
    Capabilities = new() { Streaming = true },
    Skills =
    [
        new() { Id = "garantia", Name = "Consultar la garantía", Description = "Explica qué cubre la garantía y cuánto dura.",
                Examples = ["¿Mi cafetera de hace dos años sigue en garantía?"] },
        new() { Id = "averias", Name = "Diagnosticar una avería", Description = "Orienta sobre una avería y cómo abrir una reparación." },
    ],
    SupportedInterfaces =
    [
        new() { Url = url, ProtocolBinding = ProtocolBindingNames.JsonRpc, ProtocolVersion = "1.0" },
        new() { Url = url, ProtocolBinding = ProtocolBindingNames.HttpJson, ProtocolVersion = "1.0" },
    ],
};
```

Las *skills* de la tarjeta son descripciones para el que llama, no código: escríbelas igual de claras que la `description` de una herramienta. `SupportedInterfaces` anuncia los enlaces de protocolo; A2A 1.0 define JSON-RPC, HTTP+JSON (REST) y gRPC.

### El servidor

```csharp
var builder = WebApplication.CreateBuilder(args);

IAgentHostBuilder agente = builder
    .AddAIAgent("ServicioTecnicoCasaKilovatio", (servicios, nombre) => AgenteGarantia.Crear(modelo))
    .WithInMemorySessionStore(aislamiento => aislamiento.AllowMissingIsolationKey = true)   // ver más abajo
    .AddA2AServer(opciones => opciones.ServerOptions = new A2AServerOptions { SupportsStreaming = true });

WebApplication app = builder.Build();
app.MapA2AJsonRpc(agente, "/");
app.MapA2AHttpJson(agente, "/");
app.MapWellKnownAgentCard(AgenteGarantia.Tarjeta("http://localhost:5300"));
```

### Sesiones: el detalle que más importa

**Sin almacén de sesiones, el agente publicado no recuerda nada.** En nuestras pruebas, registrando el agente con `builder.AddA2AServer(agente)` y un cliente que reutilizaba la misma sesión, el modelo recibía **un solo mensaje** en cada turno: el almacén por defecto (`NoopAgentSessionStore`) no guarda nada. Al registrarlo con `.WithInMemorySessionStore(...)`, el segundo turno llegó con **tres mensajes** (la pregunta anterior, su respuesta y la nueva). Otras formas de registrar el agente pueden usar otro almacén por defecto: compruébalo con la tuya.

El almacén separa las sesiones por **clave de aislamiento**: así un llamante no puede continuar la conversación de otro aunque adivine su identificador. Sin configurar la clave, la primera petición falla («An agent isolation key is required for this agent's sessions»). Tienes dos opciones:

| Situación | Configuración |
|---|---|
| Con autenticación (lo normal fuera de tu máquina) | `builder.Services.UseClaimsBasedAgentIsolation()` (paquete `Microsoft.Agents.AI.Hosting.AspNetCore`, preview): la clave sale de la identidad del usuario |
| Desarrollo local, sin autenticación | `AllowMissingIsolationKey = true`, como el lab. **No lo uses en producción** |

`WithInMemorySessionStore` pierde las sesiones al reiniciar y no se comparte entre servidores. Para producción, `WithSessionStore(...)` con tu propio `AgentSessionStore` sobre una base de datos.

Todas estas APIs de alojamiento son **experimentales** (MEAI001 y MAAI001): el lab las acepta en su `.csproj`.

---

## 3. Usar un agente remoto

### Descubrir

```csharp
AgentCard tarjeta = await new A2ACardResolver(new Uri("http://localhost:5300")).GetAgentCardAsync();
// tarjeta.Name, tarjeta.Skills, tarjeta.SupportedInterfaces…
```

`A2ACardResolver` lee `/.well-known/agent-card.json` y limita el tamaño de la respuesta.

### Convertirlo en un `AIAgent`

```csharp
#pragma warning disable MAAI001 // AllowAgentCardHostsInsecureHttp es experimental
AIAgent remoto = tarjeta.AsAIAgent(
    allowedHosts: ["localhost"],
    agentOptions: new A2AAgentOptions { AllowAgentCardHostsInsecureHttp = true });   // solo para localhost
#pragma warning restore MAAI001

AgentSession sesion = await remoto.CreateSessionAsync();
AgentResponse respuesta = await remoto.RunAsync("¿Mi cafetera de hace dos años sigue en garantía?", sesion);

await foreach (AgentResponseUpdate parte in remoto.RunStreamingAsync("¿Y si se cayó al suelo?", sesion))
{
    Console.Write(parte.Text);
}
```

- **`allowedHosts` es obligatorio** y limita a qué servidores se conectará el cliente, diga lo que diga la tarjeta. Una tarjeta manipulada no puede redirigir tus peticiones (y tus datos) a otro sitio.
- HTTP sin cifrar se rechaza salvo que lo permitas con `AllowAgentCardHostsInsecureHttp` (experimental). Úsalo solo con `localhost`.
- La sesión (`A2AAgentSession`) guarda el `ContextId` de A2A, que es lo que el servidor usa para encontrar la conversación.

### Como herramienta de otro agente

Un agente local puede consultar al remoto cuando lo necesite, igual que con cualquier agente (documento 10):

```csharp
AIAgent recepcion = modelo.AsAIAgent(
    name: "recepcion",
    instructions: "Para dudas de garantía o averías, consulta al servicio técnico.",
    tools: [remoto.AsAIFunction()]);
```

También puedes meter agentes remotos en un workflow: para Agent Framework son `AIAgent` normales.

---

## 4. Seguridad

Un agente remoto es **código y datos de otro**. Lo que devuelve es texto que tu agente leerá, así que es una vía de **inyección de instrucciones** (documento 17).

| Riesgo | Medida |
|---|---|
| Tarjeta falsa o manipulada | `allowedHosts` con los dominios que esperas; HTTPS siempre fuera de `localhost` |
| Respuestas con instrucciones ocultas | Trata la respuesta como datos: no le des a ese agente herramientas destructivas sin aprobación |
| Exponer datos de un cliente a un tercero | Envía solo lo necesario; revisa qué datos salen y el acuerdo con el proveedor |
| Acceso no autorizado a tu agente publicado | Autenticación en los endpoints (`RequireAuthorization()`), declarada en `SecuritySchemes` de la tarjeta, y `UseClaimsBasedAgentIsolation()` |
| Host falso en peticiones a tu servidor | `AllowedHosts` en la configuración de ASP.NET Core (el lab devuelve 400 a cualquier otro) |
| Coste descontrolado | Límites de llamadas y tiempo; un agente remoto puede tardar o encadenar llamadas |

---

## 5. Otros SDK de agentes

Agent Framework trata como `AIAgent` agentes construidos con otros SDK. El código que los usa (sesiones, workflows, herramientas) no cambia.

### GitHub Copilot

`Microsoft.Agents.AI.GitHub.Copilot` (1.28.0) convierte el runtime de GitHub Copilot en un agente:

```csharp
await using CopilotClient copilot = new();
await copilot.StartAsync();
AIAgent agente = copilot.AsAIAgent(instructions: "…", tools: [...]);
```

Necesita un runtime de Copilot autenticado (normalmente la CLI instalada) y una licencia. Es un agente pensado para programar, con acceso a ficheros y shell: la propia documentación recomienda ejecutarlo en un contenedor. No lo probamos en esta guía.

### Microsoft Foundry

`Microsoft.Agents.AI.Foundry` (GA 1.5.0; la guía usa la preview 1.29.0, más reciente) conecta con agentes y modelos de un proyecto de Microsoft Foundry:

```csharp
AIAgent agente = new AIProjectClient(new Uri(endpointProyecto), new DefaultAzureCredential())
    .AsAIAgent(model: "nombre-del-despliegue", instructions: "…", name: "Asistente");
```

Úsalo si tu organización gestiona agentes, modelos y evaluaciones en Foundry. Para usar solo un modelo, basta con su `IChatClient` (documento 03).

### Claude Agent SDK

El Claude Agent SDK de Anthropic **no tiene paquete .NET** en Agent Framework a fecha de esta revisión. Para usar modelos Claude desde .NET, usa su `IChatClient` (documento 03) o `Microsoft.Agents.AI.Anthropic`. Si un equipo ya tiene un agente con ese SDK en Python o TypeScript, **publícalo por A2A** y úsalo desde .NET como en la sección 3: para eso existe el protocolo.

---

## 6. Labs

Necesitas dos terminales.

1. En la primera, `dotnet run` en [`12-a2a-servidor`](../labs/12-a2a-servidor) (necesita un modelo configurado). Abre `http://localhost:5300/.well-known/agent-card.json` en el navegador.
2. En la segunda, `dotnet run` en [`12-a2a-cliente`](../labs/12-a2a-cliente) (con `agente=<url>` apuntas a otro servidor). Verás la tarjeta, una pregunta directa, una segunda pregunta en *streaming* que depende de la primera y, si el cliente también tiene un modelo configurado, un agente local que usa al remoto como herramienta.
3. En el servidor, quita `.WithInMemorySessionStore(...)` y repite: la segunda respuesta ya no sabrá de qué cafetera hablas.
4. En el cliente, cambia `allowedHosts` por `["ejemplo.invalid"]`: la conexión se rechaza.
5. Con otra cabecera `Host` (por ejemplo, `curl -H "Host: ejemplo.com" http://localhost:5300/.well-known/agent-card.json`), el servidor responde 400.

> **Verificación de los labs:** ejecutamos el código del servidor con un modelo simulado y el cliente del lab contra él: tarjeta, descubrimiento, llamada directa, *streaming*, conservación del contexto (3 mensajes en el segundo turno), rechazo de un `Host` ajeno y, en el cliente, rechazo de un host fuera de `allowedHosts` y de HTTP sin `AllowAgentCardHostsInsecureHttp` («None of the addresses listed in the agent card are allowed»). El último paso del programa cliente (agente local que usa al remoto como herramienta) y las respuestas con modelos reales no se ejecutaron. Los fragmentos de la sección 5 (GitHub Copilot y Foundry) se compilaron aparte, pero no se ejecutaron.

---

## Resumen

- **A2A** conecta agentes con agentes; **MCP**, agentes con herramientas. Los dos se complementan.
- Un agente se publica con **`AddA2AServer`**, los endpoints `MapA2AJsonRpc` / `MapA2AHttpJson` y su **tarjeta** en `/.well-known/agent-card.json`.
- **Registra un almacén de sesiones** o el agente publicado olvidará cada mensaje, y aísla las sesiones por usuario con autenticación.
- En el cliente, `A2ACardResolver` + `AsAIAgent` convierten un agente remoto en un `AIAgent`. **Limita siempre `allowedHosts`** y usa HTTPS.
- Agentes de GitHub Copilot y Foundry también son `AIAgent`. Para agentes escritos con otros SDK sin paquete .NET, A2A es el puente.

**Anterior:** [11 · Agentes duraderos](11-agentes-duraderos.md) · **Siguiente:** [13 · Interfaces de usuario](13-interfaces-usuario.md)

## Para saber más

- [A2A en Agent Framework (Microsoft Learn)](https://learn.microsoft.com/agent-framework/integrations/a2a)
- [Especificación de A2A](https://a2a-protocol.org/latest/specification/)
- [SDK de A2A para .NET (GitHub)](https://github.com/a2aproject/a2a-dotnet)
- [Proveedor GitHub Copilot](https://learn.microsoft.com/agent-framework/agents/providers/github-copilot) y [Microsoft Foundry](https://learn.microsoft.com/agent-framework/agents/providers/microsoft-foundry)
