# 14 · Hosting y despliegue

> **Nivel:** Intermedio · **Requisitos previos:** [05](05-primer-agente-sesiones.md), [12](12-a2a-interoperabilidad.md), [13](13-interfaces-usuario.md)
> **Última verificación:** 2026-12-15 · **.NET:** 10 · **Paquetes:** Aspire 17.0.1, Microsoft.Agents.AI 1.29.0, Microsoft.Agents.AI.Hosting 1.29.0-preview.261207.1
> **Estado:** Aspire 17 **GA**; `Microsoft.Agents.AI.Hosting` **preview** y `Microsoft.Agents.AI.Hosting.OpenAI` **alfa**; el servicio Foundry Hosted Agents es **GA**, pero su paquete de .NET (`Microsoft.Agents.AI.Foundry.Hosting`) sigue en **preview** · **Código:** fragmentos en el documento; la práctica parte de los labs 12 y 13

## Qué vas a aprender

- Dónde puede vivir un agente: tu API, un proceso en segundo plano, Foundry Hosted Agents o Azure Functions.
- Qué cambia al poner un agente detrás de una API: sesiones, concurrencia, *streaming* y tiempos máximos.
- Cómo describir la aplicación con un AppHost de Aspire 17 y los «*service defaults*».
- Cómo desplegar con `aspire publish` y `aspire deploy` (Docker Compose, Kubernetes, Azure Container Apps) o con contenedores.
- Cómo gestionar la configuración por entorno y escalar a varias instancias.

---

## 1. Dónde alojar un agente

Un agente de Agent Framework es una clase de .NET: puede vivir en cualquier proceso. La decisión es **quién opera la infraestructura** y **cómo llegan las peticiones**.

| Opción | Cuándo | Lo gestionas tú | Doc. |
|---|---|---|---|
| **Tu API de ASP.NET Core** | El agente forma parte de tu aplicación: tu autenticación, tus rutas, tus datos | Todo: rutas, identidad, sesiones, despliegue, escalado | Este, 13 |
| **Proceso en segundo plano** (`BackgroundService`) | Tareas sin usuario esperando: clasificar, resumir, procesar una cola | La cola, los reintentos y los errores | Este |
| **Foundry Hosted Agents** | Quieres que Microsoft opere el contenedor, el escalado y las sesiones | El código del agente y su configuración en Foundry | Este |
| **Azure Functions** con agentes duraderos | Procesos largos que esperan a personas o a otros sistemas | La orquestación; Functions y Durable Task Scheduler el resto | [11](11-agentes-duraderos.md) |

El **protocolo** con el que hablan los clientes es una decisión aparte: tu propia API, Responses de OpenAI, A2A ([12](12-a2a-interoperabilidad.md)), AG-UI ([13](13-interfaces-usuario.md)) o MCP ([08](08-mcp.md)).

---

## 2. Un agente detrás de una API

Si el agente vive detrás de tu propia API de ASP.NET Core (por ejemplo, con HTTP y Server-Sent Events), lo importante no son las rutas, sino cuatro decisiones que se repiten en cualquier agente alojado:

| Decisión | Por qué | Cómo |
|---|---|---|
| **El agente es un singleton; el estado está en la sesión** | El agente no guarda nada entre peticiones: se puede reiniciar o tener varias instancias | Serializa la sesión (`SerializeSessionAsync`) en un almacén en cada turno y recupérala en el siguiente ([05](05-primer-agente-sesiones.md)) |
| **Un turno a la vez por conversación** | Dos peticiones sobre la misma sesión perderían mensajes | Un `SemaphoreSlim` por conversación (solo vale para una instancia, ver sección 7) |
| **El usuario sale de la autenticación** | El modelo no puede actuar como otro cliente | El claim `sub` del token; las herramientas se crean para ese cliente |
| **Streaming y tiempos máximos acordes** | Una respuesta tarda segundos o minutos | SSE, y la web no reintenta los `POST` |

### Sesiones con `Microsoft.Agents.AI.Hosting` (preview)

Si no necesitas un protocolo propio, Agent Framework registra agentes con nombre en la inyección de dependencias y los publica con protocolos estándar. `AddAIAgent` registra el agente como **servicio con clave** (su nombre) y devuelve un constructor para configurar dónde se guardan las sesiones:

```csharp
// dotnet add package Microsoft.Agents.AI.Hosting --prerelease
// dotnet add package Microsoft.Agents.AI.Hosting.OpenAI --prerelease   (alfa)
#pragma warning disable MAAI001 // IAgentHostBuilder y AgentSessionStore son experimentales
var builder = WebApplication.CreateBuilder(args);

var asistente = builder.AddAIAgent("asistente", (servicios, nombre) =>
    servicios.GetRequiredService<IChatClient>().AsAIAgent(name: nombre, instructions: Instrucciones));

if (builder.Environment.IsDevelopment())
{
    // Solo para desarrollo: las sesiones se pierden al reiniciar.
    asistente.WithInMemorySessionStore(o => o.AllowMissingIsolationKey = true);
}
else
{
    // Tu implementación de AgentSessionStore sobre una base de datos (o la de Azure Blob Storage,
    // paquete Microsoft.Agents.AI.Hosting.AzureStorage, preview).
    asistente.WithSessionStore((servicios, _) => servicios.GetRequiredService<AgentSessionStore>());
}

builder.AddOpenAIResponses();
WebApplication app = builder.Build();
app.MapOpenAIResponses(asistente);   // endpoint /responses compatible con la API Responses de OpenAI
app.Run();
```

El almacén **aísla las sesiones** por una clave que da un `IsolationKeyProvider`: el mismo identificador de conversación con dos usuarios distintos son dos sesiones distintas. Con autenticación por claims, `services.UseClaimsBasedAgentIsolation()` (paquete `Microsoft.Agents.AI.Hosting.AspNetCore`, preview) usa la identidad del usuario. Si guardas tú las sesiones, haz lo mismo a mano: guarda el propietario de cada conversación y compruébalo en cada petición, porque **un identificador de conversación no demuestra que la conversación sea tuya**.

> **Paquetes en preview y alfa.** `Microsoft.Agents.AI.Hosting` está en preview y `Microsoft.Agents.AI.Hosting.OpenAI` en alfa; además, `IAgentHostBuilder` y `AgentSessionStore` son experimentales (`MAAI001`): fija las versiones y revisa las notas de cada versión antes de actualizar. Al compilar este ejemplo, NuGet avisó de una dependencia transitiva con una vulnerabilidad conocida (`System.Text.Json` 11.0.0). Revisa siempre `dotnet list package --vulnerable --include-transitive` y fija la versión corregida si hace falta.

---

## 3. Procesos en segundo plano

No todos los agentes responden a una persona. Clasificar reseñas, resumir incidencias o enriquecer fichas de producto son tareas de una cola. Un `BackgroundService` lee la cola y ejecuta el agente para cada elemento:

```csharp
public sealed class ClasificadorResenas(
    Channel<ResenaRecibida> cola, [FromKeyedServices("clasificador")] AIAgent agente, ILogger<ClasificadorResenas> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await foreach (ResenaRecibida resena in cola.Reader.ReadAllAsync(ct))
        {
            try
            {
                // Cada reseña es una tarea independiente: una sesión nueva, sin historial.
                AgentResponse<Clasificacion> r = await agente.RunAsync<Clasificacion>(
                    $"Producto: {resena.Producto}\nReseña: {resena.Texto}", cancellationToken: ct);
                logger.LogInformation("Reseña de {Producto}: {Tono}", resena.Producto, r.Result.Tono);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // Un fallo con una reseña no detiene el servicio. En producción: reintentos y cola de errores.
                logger.LogError(e, "No se pudo clasificar la reseña de {Producto}.", resena.Producto);
            }
        }
    }
}
```

```csharp
builder.Services.AddSingleton(Channel.CreateBounded<ResenaRecibida>(100));
builder.AddAIAgent("clasificador", (sp, nombre) => sp.GetRequiredService<IChatClient>().AsAIAgent(
    name: nombre, instructions: "Clasifica el tono de la reseña: positivo, neutro o negativo."));
builder.Services.AddHostedService<ClasificadorResenas>();
```

En producción, el `Channel` en memoria se sustituye por una cola duradera (Azure Service Bus, RabbitMQ, una tabla): si el proceso se reinicia, el trabajo pendiente no se pierde. Si cada tarea **espera** a una persona o a otro sistema durante horas, no la mantengas en memoria: usa un agente o un workflow duradero ([11](11-agentes-duraderos.md)).

Tres cuidados propios de los agentes en segundo plano:

- **Límite de gasto.** Nadie ve las respuestas en directo: un error en un bucle puede consumir tokens durante horas. Limita la concurrencia, el número de reintentos y vigila el coste ([15](15-observabilidad.md), [18](18-rendimiento-costes.md)).
- **Datos no confiables.** Una reseña la escribe cualquiera: puede contener instrucciones para el modelo. Un agente que clasifica no necesita herramientas que cambien nada ([17](17-seguridad-gobernanza.md)).
- **Salida estructurada.** `RunAsync<T>` devuelve un objeto que tu código valida. Es más fácil de procesar que el texto libre, y se puede rechazar si no cumple el formato.

---

## 4. Aspire 17: la aplicación completa en local

Un asistente real son varios procesos: la API, la web, quizá un servidor MCP, una base de datos y una caché. **Aspire** los describe en código (el *AppHost*), los arranca juntos y muestra registros, trazas y métricas en su panel.

### El AppHost

Desde **Aspire 17**, un AppHost de C# es un proyecto normal (`Microsoft.NET.Sdk`) con dos paquetes explícitos. El SDK `Aspire.AppHost.Sdk` está obsoleto (aviso [ASPIRE012](https://aspire.dev/diagnostics/aspire012/)) y los proyectos se añaden por ruta con `AddDotnetProject`. Las rutas `src/CasaKilovatio.*` de esta sección son de ejemplo; en la práctica (sección 8) usarás las carpetas de `labs/`.

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Aspire.Hosting.AppHost" Version="17.0.1" />
    <PackageReference Include="Aspire.Hosting.Dotnet" Version="17.0.1" />
  </ItemGroup>
</Project>
```

```csharp
// src/CasaKilovatio.AppHost/AppHost.cs
var builder = DistributedApplication.CreateBuilder(args);

var api = builder.AddDotnetProject("api", "../CasaKilovatio.Api/CasaKilovatio.Api.csproj")
    .WithHttpHealthCheck("/health");

builder.AddDotnetProject("web", "../CasaKilovatio.Web/CasaKilovatio.Web.csproj")
    .WithReference(api)      // la web encuentra la API como https+http://api
    .WaitFor(api)            // y no arranca hasta que la API está sana
    .WithExternalHttpEndpoints();

builder.Build().Run();
```

Para ejecutarlo hace falta la **CLI de Aspire**: desde Aspire 17, un AppHost de C# se ejecuta con ella.

```powershell
aspire run --apphost src/CasaKilovatio.AppHost/CasaKilovatio.AppHost.csproj
```

La instalación está en [aspire.dev](https://aspire.dev/get-started/install-cli/).

> **Antes de Aspire 17** se usaban `Aspire.AppHost.Sdk`, `AddProject<Projects.X>()` y referencias de proyecto. Muchos ejemplos de internet siguen así. `AddProject<T>` está obsoleto en Aspire 17. Para migrar, `aspire update` actualiza los paquetes, pero no quita el SDK antiguo: sigue la guía de ASPIRE012.

### Service defaults

Cada servicio llama a `builder.AddServiceDefaults()` y `app.MapDefaultEndpoints()`, de un proyecto compartido (en el ejemplo, `CasaKilovatio.ServiceDefaults`) que configura lo mismo en todos:

| Qué | Cómo |
|---|---|
| Trazas, métricas y registros con OpenTelemetry | Instrumentación de ASP.NET Core, `HttpClient` y el runtime, más las fuentes `CasaKilovatio.*` del agente ([15](15-observabilidad.md)). Se exportan por OTLP si existe `OTEL_EXPORTER_OTLP_ENDPOINT`, que Aspire pone solo |
| Comprobaciones de estado | `/health` (todo) y `/alive` (el proceso). Solo en Development: revelan el estado del servicio |
| Resiliencia HTTP | `AddStandardResilienceHandler` en todos los `HttpClient`: reintentos, tiempo máximo y circuito |
| Descubrimiento de servicios | `https+http://api` se resuelve con la configuración que inyecta Aspire (o `services:api:http` sin Aspire) |

**Los reintentos estándar no sirven para hablar con un agente.** El manejador estándar reintenta y corta a los 30 segundos en total. Un mensaje al asistente es un `POST` que no se debe repetir: se duplicaría y se cobraría dos veces. Además, su respuesta en *streaming* dura más de 30 segundos. Para ese cliente, sustituye el manejador:

```csharp
#pragma warning disable EXTEXP0001 // RemoveAllResilienceHandlers es experimental
builder.Services.AddHttpClient<ClienteAsistente>(http => http.BaseAddress = new Uri("https+http://api"))
    .RemoveAllResilienceHandlers()
    .AddStandardResilienceHandler(o =>
    {
        o.Retry.DisableForUnsafeHttpMethods();             // no reintenta POST, PUT, DELETE…
        o.AttemptTimeout.Timeout = TimeSpan.FromMinutes(2);
        o.TotalRequestTimeout.Timeout = TimeSpan.FromMinutes(3);
        o.CircuitBreaker.SamplingDuration = TimeSpan.FromMinutes(4);
    });
#pragma warning restore EXTEXP0001
```

Las llamadas **al modelo** no pasan por aquí: los SDK de cada proveedor (OpenAI, Anthropic…) tienen su propio `HttpClient` y sus reintentos ([18](18-rendimiento-costes.md)).

### Secretos y parámetros

El AppHost no debe contener claves. Declara **parámetros**, y Aspire los pide al ejecutar o los lee de la configuración (user-secrets del AppHost, variables `Parameters__*`):

```csharp
var clave = builder.AddParameter("openai-key", secret: true);

builder.AddDotnetProject("api", "../CasaKilovatio.Api/CasaKilovatio.Api.csproj")
    .WithEnvironment("Modelo__ApiKey", clave);
```

En Azure, mejor sin clave: **identidad administrada** del contenedor con permiso sobre el recurso del modelo ([17](17-seguridad-gobernanza.md)). Los labs, para simplificar, leen el modelo de user-secrets.

---

## 5. Desplegar

### Con Aspire: `aspire publish` y `aspire deploy`

El AppHost también describe el despliegue. Se añade un **entorno de destino** y la CLI genera los artefactos (`aspire publish`) o, además, despliega (`aspire deploy`):

| Destino | En el AppHost | Paquete | Qué hace `aspire deploy` |
|---|---|---|---|
| Docker Compose | `builder.AddDockerComposeEnvironment("compose")` | `Aspire.Hosting.Docker` | Genera `docker-compose.yaml` y `.env`, construye las imágenes y ejecuta `docker compose up` |
| Kubernetes | `builder.AddKubernetesEnvironment("k8s")` | `Aspire.Hosting.Kubernetes` | Genera charts de Helm y los instala en el clúster (necesita `kubectl` y Helm) |
| Azure Container Apps | `builder.AddAzureContainerAppEnvironment("aca")` | `Aspire.Hosting.Azure.AppContainers` | Crea los recursos de Azure, publica las imágenes y despliega |

```csharp
builder.AddAzureContainerAppEnvironment("aca");

builder.AddDotnetProject("api", "../CasaKilovatio.Api/CasaKilovatio.Api.csproj")
    .WithReplicas(2);
```

```powershell
aspire deploy --apphost src/CasaKilovatio.AppHost/CasaKilovatio.AppHost.csproj --environment Production
```

En Azure, `aspire deploy` usa por defecto las credenciales de la CLI de Azure (`az login`), y en CI una conexión de servicio. La guía de cada destino está en [aspire.dev/deployment](https://aspire.dev/deployment/).

### Sin Aspire: contenedores con el SDK de .NET

Cualquier proyecto web se publica como imagen de contenedor sin `Dockerfile`:

```powershell
dotnet publish src/CasaKilovatio.Api -c Release /t:PublishContainer
```

La imagen se despliega donde quieras: Azure Container Apps, App Service, Kubernetes o tu servidor. La configuración (proveedor, modelo…) se pasa con **variables de entorno** (`Modelo__Proveedor`, `Modelo__Modelo`…), y las claves desde el almacén de secretos de la plataforma.

### Foundry Hosted Agents

**Microsoft Foundry Agent Service** puede alojar el contenedor de tu agente: Foundry gestiona el escalado, el ciclo de vida de las sesiones y la publicación por los protocolos Responses e Invocations (y en canales de Microsoft 365). El flujo de la documentación oficial usa la Azure Developer CLI:

```powershell
azd ai agent init -t <ruta-o-url-del-azure.yaml> --src . --deploy-mode container
```

```powershell
azd provision
```

```powershell
azd deploy
```

El servicio es **GA**, pero el paquete de .NET `Microsoft.Agents.AI.Foundry.Hosting` sigue en **preview** y su API está cambiando. La documentación muestra `AgentHost.CreateBuilder`, `AddFoundryResponses` y `MapFoundryResponses`, pero esos métodos **no están** en la última versión publicada en NuGet (1.29.0-preview.261207.1, comprobada el 14 de diciembre de 2026). Esa versión sí incluye `AddFoundryAgentSessionStore` y `AddFoundryToolboxService`. Por eso esta guía no da código para Foundry Hosted Agents: parte del [ejemplo oficial](https://learn.microsoft.com/agent-framework/hosting/foundry-hosted-agent) y fija la versión del paquete.

**Cuándo elegirlo:** si tu agente es un servicio independiente y quieres que otro opere la infraestructura. **Cuándo no:** si el agente forma parte de tu aplicación (tu autenticación, tus datos, tu API), como el de Casa Kilovatio: aloja el agente en tu propia API.

---

## 6. Configuración por entorno

La misma imagen se ejecuta en desarrollo, en pruebas y en producción. Lo que cambia va en la configuración:

| Valor | Desarrollo | Producción |
|---|---|---|
| Proveedor y modelo | user-secrets u Ollama local | Variables de entorno o configuración de la plataforma |
| Claves | user-secrets | Identidad administrada o almacén de secretos (Key Vault) |
| Autenticación | Ninguna o un esquema de pruebas | JWT con tu proveedor de identidad |
| Telemetría con contenido | Se puede activar para depurar | Desactivada (datos personales) |
| `/health` y `/alive` | Publicados | En un puerto interno o protegidos |

Haz que los valores peligrosos **no puedan llegar a producción por descuido**. Por ejemplo, un servidor como el del lab 12, sin autenticación y con sesiones en memoria sin clave de aislamiento, debería negarse a arrancar fuera de Development:

```csharp
if (!builder.Environment.IsDevelopment())
{
    throw new InvalidOperationException(
        "Sin autenticación y con sesiones en memoria (AllowMissingIsolationKey): solo en Development.");
}
```

Añade una prueba que lo verifique, para que nadie lo quite sin darse cuenta.

---

## 7. Escalar a varias instancias

Un agente sin estado en memoria escala añadiendo instancias, **siempre que todo lo compartido esté fuera del proceso**:

| Pieza | Con una instancia | Con varias |
|---|---|---|
| Sesiones (conversaciones) | Ficheros o memoria | Base de datos o caché distribuida (una implementación de `AgentSessionStore` o tu propio almacén) |
| Un turno a la vez por conversación | `SemaphoreSlim` | Concurrencia optimista (ETag o versión al guardar) o un bloqueo distribuido |
| Aprobaciones pendientes | En la sesión | En la sesión: ya funciona, porque la sesión está en el almacén compartido |
| Límite de mensajes por cliente | `AddRateLimiter` en memoria (por instancia) | Un limitador compartido (por ejemplo, con Redis) o en la puerta de entrada (API Management) |
| Base de conocimiento | Almacén vectorial en memoria, ingesta al arrancar | Almacén vectorial persistente e ingesta en un proceso aparte ([07](07-rag.md)) |

Y tres detalles que aparecen al poner un agente detrás de una infraestructura real:

- **Streaming a través de proxies.** Algunos proxies y balanceadores acumulan la respuesta antes de enviarla o cortan conexiones inactivas. Comprueba que el SSE llega por partes y ajusta los tiempos de inactividad del balanceador.
- **Parada ordenada.** Al desplegar, una instancia puede detenerse con respuestas a medias. La sesión solo se guarda si el turno termina bien, así que la conversación queda como estaba y el cliente puede repetir. Si quieres que termine lo que está en curso, amplía `HostOptions.ShutdownTimeout`.
- **El modelo también tiene límites.** Diez instancias comparten la misma cuota de tokens por minuto del proveedor. Escalar la API no sirve si el cuello de botella es el modelo ([18](18-rendimiento-costes.md)).

---

## 8. Práctica

No hay un lab propio, pero dos labs ya son aplicaciones ASP.NET Core y sirven de base: el servidor de [`12-a2a-servidor`](../labs/12-a2a-servidor/) y la web de [`13-agui-blazor`](../labs/13-agui-blazor/).

Los labs usan gestión central de paquetes (`labs/Directory.Packages.props`). En los proyectos que crees dentro de `labs/`, quita el atributo `Version` de cada `PackageReference` y añade el paquete como `PackageVersion` en ese fichero (versiones en el [anexo A](../anexos/A-paquetes-nuget.md)); si no, la restauración falla con el error NU1008.

1. Crea un proyecto de *service defaults* con `dotnet new aspire-servicedefaults` (sección 4) y llámalo desde el lab 13 con `builder.AddServiceDefaults()` y `app.MapDefaultEndpoints()`. Sustituye la resiliencia del cliente `agui` como en la sección 4: la estándar reintentaría el `POST` y lo cortaría a los 10 segundos. Comprueba las comprobaciones de estado en Development.
2. Instrumenta el `IChatClient` y el agente del lab 13 con `UseOpenTelemetry(sourceName: "CasaKilovatio.Labs")` ([15](15-observabilidad.md)) y registra esa fuente en los *service defaults*. Sin esto, el panel solo muestra las peticiones HTTP.
3. Crea un AppHost que arranque el lab 13 con `AddDotnetProject("web", "../13-agui-blazor/Lab13.AguiBlazor.csproj")` y le pase la clave del modelo como parámetro secreto. Ejecútalo con `aspire run` y busca en el panel un turno completo: la petición HTTP, `invoke_agent` y `chat`.
4. Añade `builder.AddDockerComposeEnvironment("compose")` al AppHost (paquete `Aspire.Hosting.Docker`) y ejecuta `aspire publish`. Revisa el `docker-compose.yaml` y el `.env` generados: ¿qué parámetros pide?
5. Sin Aspire: publica el lab 13 como contenedor con `dotnet publish -c Release /t:PublishContainer`. Pásale la configuración del modelo por variables de entorno (`Modelo__Proveedor`, `Modelo__Modelo`…) y también `ASPNETCORE_URLS=http://+:8080`: sin ella, el lab escucha en `localhost:5400` dentro del contenedor y no se puede llegar a él desde fuera.
6. Añade al servidor del lab 12, que usa sesiones en memoria sin clave de aislamiento, la comprobación de la sección 6. Ejecútalo con `dotnet run --no-launch-profile -e ASPNETCORE_ENVIRONMENT=Production` y comprueba que se niega a arrancar.

> **Verificación:** los fragmentos compilan. Los de `AddAIAgent`, el `BackgroundService` y los entornos de Docker Compose, Kubernetes y Container Apps se compilaron aparte, y se comprobó que `AddAIAgent` registra el agente como servicio con clave. El AppHost, los *service defaults* y la resiliencia del cliente se compilaron en una solución de prueba que no forma parte del repositorio. La comprobación de entorno de la sección 6 se probó en el lab 12 (paso 6 de la práctica): con Production, el servidor no arranca. **No se ejecutaron** el AppHost (requiere la CLI de Aspire, que no está instalada en el equipo de verificación), `aspire publish`, `aspire deploy`, `dotnet publish /t:PublishContainer` ni un despliegue en Foundry, ni los pasos 1 a 5 de esta práctica. Tampoco se probó con un modelo real.

---

## Resumen

- Un agente puede vivir en tu API, en un proceso en segundo plano, en Foundry Hosted Agents o en Azure Functions (agentes duraderos). El protocolo es una decisión aparte.
- Detrás de una API: el agente es un singleton, el estado va en la sesión de cada conversación, un turno a la vez, y el usuario sale de la autenticación.
- `Microsoft.Agents.AI.Hosting` (preview) registra agentes con nombre, guarda sesiones aisladas por usuario y los publica con protocolos estándar.
- Aspire 17: AppHost con `Microsoft.NET.Sdk`, `Aspire.Hosting.AppHost`, `Aspire.Hosting.Dotnet` y `AddDotnetProject`. Se ejecuta con la CLI de Aspire.
- Los *service defaults* dan telemetría, comprobaciones de estado y resiliencia. Para hablar con un agente, no reintentes los `POST` y amplía los tiempos máximos.
- `aspire publish` y `aspire deploy` despliegan en Docker Compose, Kubernetes o Azure Container Apps. Sin Aspire, `dotnet publish /t:PublishContainer`.
- Para varias instancias, todo lo compartido fuera del proceso: sesiones, bloqueos, límites y base de conocimiento.

**Anterior:** [13 · Interfaces de usuario](13-interfaces-usuario.md) · **Siguiente:** [15 · Observabilidad](15-observabilidad.md)

## Para saber más

- [Alojar aplicaciones de Agent Framework (Microsoft Learn)](https://learn.microsoft.com/agent-framework/hosting/)
- [Self-hosting: sesiones, aislamiento y protocolos](https://learn.microsoft.com/agent-framework/hosting/self-hosting/)
- [Foundry Hosted Agents](https://learn.microsoft.com/agent-framework/hosting/foundry-hosted-agent)
- [El AppHost de Aspire](https://aspire.dev/get-started/app-host/) y [service defaults](https://aspire.dev/get-started/csharp-service-defaults/)
- [Despliegue con Aspire](https://aspire.dev/deployment/) ([Docker Compose](https://aspire.dev/deployment/docker-compose/), [Kubernetes](https://aspire.dev/deployment/kubernetes/), [Azure](https://aspire.dev/deployment/azure/))
- [Publicar contenedores con el SDK de .NET](https://learn.microsoft.com/dotnet/core/containers/sdk-publish)
