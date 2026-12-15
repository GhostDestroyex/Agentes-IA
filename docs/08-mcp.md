# 08 · MCP: consumir y publicar herramientas

> **Nivel:** Intermedio · **Requisitos previos:** [04](04-herramientas.md), [05](05-primer-agente-sesiones.md)
> **Última verificación:** 2026-12-15 · **.NET:** 10 · **Paquetes:** ModelContextProtocol 2.4.1, ModelContextProtocol.AspNetCore 2.4.1
> **Estado de las APIs:** SDK estable (especificación MCP 2026-07-28) · **Labs:** [`08-mcp-servidor`](../labs/08-mcp-servidor), [`08-mcp-cliente`](../labs/08-mcp-cliente)

## Qué vas a aprender

- Qué es MCP y qué ha cambiado en la especificación 2026-07-28.
- Cómo publicar herramientas, recursos y *prompts* con un servidor MCP en C#, por stdio y por HTTP.
- Cómo usar las herramientas de un servidor MCP desde un agente.
- Cómo un servidor pide datos o confirmación a la persona (*elicitation*) sin sesiones.
- Cómo proteger un servidor remoto con OAuth.
- Cómo probar y depurar servidores MCP.

---

## 1. Qué es MCP

En el documento 04, las herramientas eran métodos de tu propia aplicación. **MCP** (*Model Context Protocol*) es un protocolo abierto para que las herramientas vivan **fuera** de la aplicación y cualquier cliente pueda usarlas:

```mermaid
flowchart LR
    subgraph Clientes MCP
        A[Tu agente .NET]
        E[Editor de código]
        D[Asistente de escritorio]
    end
    subgraph Servidores MCP
        P[Servidor de pedidos<br/>de Casa Kilovatio]
        G[Servidor de GitHub]
        F[Servidor de ficheros]
    end
    A --> P
    A --> G
    E --> G
    E --> F
    D --> P
```

- **Publicas una vez, lo usa cualquiera:** el mismo servidor de pedidos sirve a tu agente, a un editor de código o a un asistente de escritorio.
- **Reutilizas lo que ya existe:** hay servidores MCP para muchísimos servicios.
- **Separas responsabilidades:** el equipo que conoce la API de pedidos mantiene su servidor; el del agente solo lo usa.

### Qué puede ofrecer un servidor

| Primitiva | Quién decide usarla | Ejemplo |
|---|---|---|
| ***Tools*** (herramientas) | El modelo | `consultar_pedido`, `cancelar_pedido` |
| ***Resources*** (recursos) | La aplicación cliente | La política de devoluciones, para mostrarla o pasarla al modelo |
| ***Prompts*** (plantillas) | La persona, desde su cliente | «Preparar una reclamación sobre el pedido X» |

El servidor también puede pedir algo al cliente:

| Petición del servidor | Para qué | Estado en 2026-07-28 |
|---|---|---|
| ***Elicitation*** | Pedir datos o confirmación a la persona | Vigente, con peticiones de varias vueltas (sección 5) |
| *Sampling* | Pedir al modelo del cliente que genere texto | **Obsoleto** |
| *Roots* | Preguntar qué carpetas puede usar | **Obsoleto** |
| *Logging* | Enviar registros al cliente | **Obsoleto** |

### Qué cambió en la especificación 2026-07-28

| Cambio | Consecuencia |
|---|---|
| **Núcleo sin estado:** desaparecen el saludo inicial (`initialize`) y las sesiones del protocolo (cabecera `Mcp-Session-Id`) | Cada petición es independiente. Un servidor HTTP escala horizontalmente sin afinidad de sesión. Si una herramienta necesita estado, lo guarda la aplicación |
| ***Elicitation* con peticiones de varias vueltas (MRTR)** | El servidor ya no «pregunta y espera»: responde «necesito este dato» y el cliente repite la llamada con la respuesta |
| ***Tasks* como extensión** | Las operaciones largas se usan con el paquete `ModelContextProtocol.Extensions.Tasks` |
| **Autorización:** *Client ID Metadata Documents* como opción preferida | El cliente se identifica con una URL pública; el registro dinámico de clientes pasa a ser la alternativa |
| *Sampling*, *roots* y *logging* obsoletos | Siguen funcionando con avisos, pero no los uses en código nuevo |

El SDK de C# **2.x** implementa esta especificación y sigue siendo compatible con clientes y servidores anteriores: los clientes prueban primero 2026-07-28 y, si el servidor no la admite, vuelven al saludo clásico. En el lab, cliente y servidor negociaron `2026-07-28` tanto por HTTP como por stdio.

---

## 2. Transportes

| Transporte | Cómo funciona | Úsalo para |
|---|---|---|
| **stdio** | El cliente arranca el servidor como proceso hijo y se comunican por la entrada y salida estándar | Herramientas locales: ficheros, comandos, la máquina del usuario |
| **Streamable HTTP** | El servidor es un servicio web | Servidores compartidos, remotos o con varios usuarios |

En stdio, **la salida estándar es el canal del protocolo**: cualquier `Console.WriteLine` o registro en ella rompe la comunicación. Envía los registros a la salida de error.

---

## 3. Publicar un servidor MCP

### Paquetes

| Paquete | Para qué |
|---|---|
| `ModelContextProtocol.Core` | Cliente y servidor de bajo nivel, sin inyección de dependencias |
| `ModelContextProtocol` | Servidor con *hosting*, inyección de dependencias y descubrimiento por atributos; servidor stdio |
| `ModelContextProtocol.AspNetCore` | Servidor HTTP en ASP.NET Core |
| `ModelContextProtocol.Extensions.Tasks` | Operaciones largas (*tasks*) |

La plantilla `dotnet new mcpserver` (documento 02) crea un proyecto listo para empezar.

### Herramientas

Una clase con `[McpServerToolType]` y métodos con `[McpServerTool]`:

```csharp
[McpServerToolType]
public sealed class HerramientasPedidosMcp(RepositorioPedidos repositorio)
{
    [McpServerTool(ReadOnly = true, Idempotent = true), Description("Devuelve el estado de un pedido del cliente.")]
    public string ConsultarPedido([Description("Número del pedido, por ejemplo 1001")] string numeroPedido, RequestContext<CallToolRequestParams> contexto)
    {
        Pedido? pedido = repositorio.Buscar(numeroPedido);
        return pedido is null || pedido.Cliente != Cliente(contexto)
            ? $"No existe ningún pedido {numeroPedido} de este cliente."
            : $"Pedido {pedido.Numero}: {pedido.Producto}, {pedido.Importe:0.00} €, estado {pedido.Estado}.";
    }

    // La identidad sale del usuario autenticado de la petición (contexto.User), nunca de un parámetro que rellena
    // el modelo. En el lab no hay autenticación, así que se usa un cliente de demostración; con OAuth, sería la
    // claim "sub" del token.
    private static string Cliente(RequestContext<CallToolRequestParams> contexto) =>
        contexto.User?.FindFirst("sub")?.Value ?? "cliente-42";
}
```

Lo que conviene saber (comprobado en el lab):

- **Los nombres se convierten a *snake_case*:** el método `ConsultarPedido` se publica como `consultar_pedido`. Para fijar otro nombre, usa `[McpServerTool(Name = "...")]`.
- **El esquema se genera igual que con `AIFunctionFactory`** (documento 04): los `[Description]` y los tipos se convierten en el esquema JSON.
- **Parámetros que rellena el SDK y no aparecen en el esquema:** `McpServer`, `RequestContext<CallToolRequestParams>`, `CancellationToken`, `IProgress<ProgressNotificationValue>` y cualquier servicio registrado en inyección de dependencias.
- **El usuario autenticado está en `contexto.User`.** Un parámetro `ClaimsPrincipal` **falla** cuando no hay autenticación (stdio, o HTTP sin OAuth) con «No service of the requested type was found»; usa `RequestContext` y comprueba si `User` es nulo.
- **Anotaciones:** `ReadOnly`, `Destructive`, `Idempotent` y `OpenWorld` informan al cliente de qué hace la herramienta. Son **pistas**, no garantías: un cliente no debe confiar en ellas si no confía en el servidor.
- **Errores:** una excepción se convierte en un resultado con `IsError = true` y un mensaje genérico («An error occurred invoking 'cancelar_pedido'»). Para que el modelo vea un mensaje concreto, lanza `McpException` o, para errores esperados, devuelve el texto (como en el documento 04).

### Recursos y *prompts*

```csharp
[McpServerResourceType]
public sealed class RecursosPoliticas
{
    [McpServerResource(UriTemplate = "politicas://devoluciones", Name = "Política de devoluciones", MimeType = "text/markdown")]
    [Description("Resumen de la política de devoluciones de Casa Kilovatio.")]
    public static string Devoluciones() =>
        "# Devoluciones\n30 días naturales desde la entrega. Recogida gratuita en la península. " +
        "Reembolso en 3-5 días laborables desde que el producto llega al almacén.";
}

[McpServerPromptType]
public sealed class PromptsAtencion
{
    [McpServerPrompt(Name = "reclamacion"), Description("Prepara una reclamación sobre un pedido.")]
    public static string Reclamacion([Description("Número del pedido")] string numeroPedido) =>
        $"Quiero presentar una reclamación sobre el pedido {numeroPedido}. " +
        "Consulta su estado y explícame qué opciones tengo según la política de devoluciones.";
}
```

Los `UriTemplate` admiten parámetros (`docs://articulos/{id}`) para exponer muchos recursos con un solo método.

### Servidor stdio

```csharp
var host = Host.CreateApplicationBuilder(args);

// En stdio, la salida estándar es el canal del protocolo: los registros deben ir a la salida de error.
host.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

host.Services.AddSingleton<RepositorioPedidos>();
host.Services.AddMcpServer()
    .WithStdioServerTransport()
    .WithTools<HerramientasPedidosMcp>()
    .WithResources<RecursosPoliticas>()
    .WithPrompts<PromptsAtencion>();

await host.Build().RunAsync();
```

### Servidor HTTP

```csharp
var builder = WebApplication.CreateBuilder(args);

// Solo se aceptan peticiones dirigidas a la propia máquina (protección frente a DNS rebinding).
builder.Configuration["AllowedHosts"] = "localhost;127.0.0.1;[::1]";

builder.Services.AddSingleton<RepositorioPedidos>();
builder.Services.AddMcpServer()
    .WithHttpTransport()          // sin estado por defecto desde el SDK 2.0
    .WithTools<HerramientasPedidosMcp>()
    .WithResources<RecursosPoliticas>()
    .WithPrompts<PromptsAtencion>();

WebApplication app = builder.Build();
app.MapMcp("/mcp");
```

Desde el SDK 2.0, el servidor HTTP **no tiene estado** por defecto (`HttpServerSessionMode.Stateless`). Solo si necesitas funciones que dependen de una conexión (notificaciones espontáneas al cliente, suscripción a recursos o *elicitation* clásica), configura `SessionMode` en `WithHttpTransport`: `HttpServerSessionMode.Stateful` (todas las conexiones con sesión; los clientes de la versión 2026-07-28 tienen que volver al saludo clásico) o `StatefulForInitializeClients` (sesión solo para los clientes que la piden con el saludo clásico; los nuevos siguen sin estado). Con sesiones, necesitas afinidad de sesión entre instancias.

> [!WARNING]
> Un servidor MCP local que escucha por HTTP puede ser atacado desde una página web abierta en el navegador del usuario. Escucha solo en `localhost`, limita `AllowedHosts` a la propia máquina y configura CORS de la forma más restrictiva posible.

---

## 4. Usar un servidor MCP desde un agente

```csharp
// 1. Transporte: HTTP (servidor remoto) o stdio (proceso local).
IClientTransport transporte = args.Contains("--stdio")
    ? new StdioClientTransport(new StdioClientTransportOptions
    {
        Name = "PedidosCasaKilovatio",
        Command = "dotnet",
        Arguments = ["run", "--project", Path.Combine("..", "08-mcp-servidor"), "--no-launch-profile", "--", "--stdio"],
    })
    : new HttpClientTransport(new HttpClientTransportOptions
    {
        Name = "PedidosCasaKilovatio",
        Endpoint = new Uri("http://localhost:5100/mcp"),
    });

// 2. Conexión. El manejador de elicitation permite al servidor preguntar directamente a la persona.
await using McpClient mcp = await McpClient.CreateAsync(transporte, new McpClientOptions
{
    Handlers = new McpClientHandlers { ElicitationHandler = PreguntarEnConsola },
});

// 3. Descubrir lo que ofrece el servidor.
IList<McpClientTool> herramientasMcp = await mcp.ListToolsAsync();
```

Cada `McpClientTool` **es un `AIFunction`**: se pasa a un agente (o a `ChatOptions.Tools`) como cualquier otra herramienta. El lab, además, exige aprobación en las herramientas que el servidor marca como destructivas:

```csharp
// 4. Cada McpClientTool es un AIFunction: se pasa al agente como cualquier otra herramienta.
//    Las anotaciones son pistas del servidor, no garantías: aquí, además, se exige aprobación en las destructivas.
List<AITool> herramientas = herramientasMcp
    .Select(h => h.ProtocolTool.Annotations?.DestructiveHint == true ? new ApprovalRequiredAIFunction(h) : (AITool)h)
    .ToList();

AIAgent agente = ConfiguracionLabs.CrearChatClient(args).AsAIAgent(
    name: "AsistenteCasaKilovatio",
    instructions: "Eres el asistente de Casa Kilovatio. Usa las herramientas para consultar y gestionar pedidos.",
    tools: herramientas);
```

También puedes leer recursos y *prompts*:

```csharp
ReadResourceResult politica = await mcp.ReadResourceAsync("politicas://devoluciones");
IList<McpClientPrompt> prompts = await mcp.ListPromptsAsync();
```

### Buenas prácticas como cliente

- **Filtra las herramientas:** un servidor puede ofrecer decenas. Pasa al agente solo las que necesita (por nombre, o con un prefijo propio con `WithName`), y recuerda lo visto en el documento 04 sobre muchas herramientas.
- **Conecta solo con servidores de confianza.** Un servidor MCP puede devolver texto con instrucciones maliciosas, o cambiar la descripción de sus herramientas. Trata sus resultados como datos no fiables (documento 17).
- **No reenvíes credenciales del usuario** a servidores que no las necesitan. En stdio, revisa qué variables de entorno hereda el proceso hijo (`InheritEnvironmentVariables`, `EnvironmentVariables`).
- **Reutiliza la conexión:** crea el `McpClient` una vez y compártelo; no lo crees en cada petición.

---

## 5. *Elicitation*: el servidor pregunta a la persona

A veces el servidor necesita algo de la persona, no del modelo: una confirmación, un dato que falta, una elección. Con *elicitation* el servidor lo pide y el cliente se lo muestra a la persona **sin pasar por el modelo**.

En la especificación 2026-07-28, sin sesiones, funciona con **peticiones de varias vueltas (MRTR)**:

```mermaid
sequenceDiagram
    participant C as Cliente MCP
    participant S as Servidor MCP
    participant P as Persona
    C->>S: tools/call cancelar_pedido(1001)
    S-->>C: input_required: confirmación
    C->>P: ¿Confirmas la cancelación del pedido 1001?
    P-->>C: Sí
    C->>S: tools/call cancelar_pedido(1001) + respuesta
    S-->>C: Pedido 1001 cancelado
```

En el servidor, la herramienta comprueba si la llamada ya trae la respuesta; si no, lanza `InputRequiredException` con lo que necesita:

```csharp
// Especificación 2026-07-28 (sin estado): el servidor devuelve "necesito datos" y el cliente
// repite la llamada con la respuesta (MRTR, peticiones de varias vueltas).
if (servidor.IsMrtrSupported)
{
    if (contexto.Params?.InputResponses?.TryGetValue("confirmacion", out InputResponse? respuesta) == true)
    {
        return respuesta.Deserialize(InputResponse.ElicitResultJsonTypeInfo);
    }

    throw new InputRequiredException(
        new Dictionary<string, InputRequest> { ["confirmacion"] = InputRequest.ForElicitation(peticion) });
}

// Clientes con versiones anteriores del protocolo en conexiones con estado (por ejemplo, stdio).
if (servidor.ClientCapabilities?.Elicitation is not null)
{
    return await servidor.ElicitAsync(peticion, ct);
}
```

La petición describe qué se pide con un esquema sencillo:

```csharp
var peticion = new ElicitRequestParams
{
    Message = mensaje,
    RequestedSchema = new()
    {
        Properties = { ["confirmar"] = new ElicitRequestParams.BooleanSchema { Title = "Confirmar", Default = false } },
        Required = ["confirmar"],
    },
};
```

En el cliente, basta con registrar `ElicitationHandler`: el SDK detecta la respuesta «necesito datos», llama a tu manejador y **repite la llamada automáticamente**:

```csharp
static ValueTask<ElicitResult> PreguntarEnConsola(ElicitRequestParams? peticion, CancellationToken ct)
{
    Console.Write($"🔔 El servidor pregunta: {peticion?.Message} (s/n): ");
    bool si = Console.ReadLine()?.Trim().Equals("s", StringComparison.OrdinalIgnoreCase) == true;

    return ValueTask.FromResult(new ElicitResult
    {
        Action = "accept",
        Content = new Dictionary<string, JsonElement> { ["confirmar"] = JsonSerializer.SerializeToElement(si) },
    });
}
```

Comprobado con el lab por HTTP y por stdio: el manejador se llama una vez por cancelación, y el pedido solo se cancela si la respuesta es afirmativa.

Ten en cuenta que:

- La acción de la respuesta puede ser `accept`, `decline` o `cancel`. Trata todo lo que no sea `accept` con los datos esperados como un «no».
- Puedes devolver también un **estado opaco** (`requestState`) para continuar el trabajo en la siguiente vuelta. Vuelve del cliente, así que **no confíes en él**: vuelve a validar todo en el servidor, como hace el lab con el número de pedido y su propietario.
- En el lab hay **dos barreras** para cancelar: la aprobación del cliente (`ApprovalRequiredAIFunction`) y la confirmación del servidor (*elicitation*). La segunda protege al servidor aunque el cliente no pida aprobación.

---

## 6. Autorización en servidores remotos

Un servidor HTTP con datos de clientes necesita saber **quién** llama. MCP usa **OAuth 2.1**:

1. El cliente llama sin token y recibe un `401` con la dirección de los **metadatos del recurso protegido**.
2. Los metadatos indican qué servidor de autorización usar y con qué permisos (*scopes*).
3. El cliente obtiene un token del servidor de autorización (con el consentimiento del usuario) y repite la llamada.

En el servidor, el SDK añade el esquema `AddMcp` sobre la autenticación habitual de ASP.NET Core:

```csharp
builder.Services.AddAuthentication(opciones =>
    {
        opciones.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        opciones.DefaultChallengeScheme = McpAuthenticationDefaults.AuthenticationScheme;   // responde 401 con los metadatos
    })
    .AddJwtBearer(opciones =>
    {
        opciones.Authority = "https://login.ejemplo.com/";        // tu servidor de autorización (Entra ID, Keycloak…)
        opciones.Audience = "https://mcp.casakilovatio.example/";  // este servidor MCP
    })
    .AddMcp(opciones =>
    {
        // Metadatos del recurso protegido (RFC 9728): dicen al cliente dónde y con qué alcance pedir el token.
        opciones.ResourceMetadata = new ProtectedResourceMetadata
        {
            Resource = "https://mcp.casakilovatio.example/",
            AuthorizationServers = ["https://login.ejemplo.com/"],
            ScopesSupported = ["pedidos.leer", "pedidos.gestionar"],
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddMcpServer().WithHttpTransport().WithToolsFromAssembly();

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapMcp("/mcp").RequireAuthorization();
```

En el cliente, se configura `OAuth` en el transporte. La especificación 2026-07-28 prefiere los ***Client ID Metadata Documents***: el identificador del cliente es la URL de un JSON público que lo describe, en lugar de registrarse dinámicamente en cada servidor (que sigue disponible como alternativa, con `DynamicClientRegistration`):

```csharp
var transporte = new HttpClientTransport(new HttpClientTransportOptions
{
    Endpoint = new Uri("https://mcp.casakilovatio.example/mcp"),
    OAuth = new ClientOAuthOptions
    {
        // Client ID Metadata Document: la URL de un JSON público que describe a tu cliente.
        // Es la opción preferida en la especificación 2026-07-28, en lugar del registro dinámico de clientes.
        ClientMetadataDocumentUri = new Uri("https://app.casakilovatio.example/oauth/client-metadata.json"),
        RedirectUri = new Uri("http://localhost:7071/callback"),
        Scopes = ["pedidos.leer"],
    },
});
```

Recomendaciones:

- **Valida el token en cada petición**, incluida la audiencia: un token emitido para otro servicio no debe valer aquí.
- **No reenvíes el token del usuario** a otras APIs (*token passthrough*). Si el servidor MCP necesita llamar a otra API, obtén un token propio para ella (por ejemplo, con un intercambio de tokens).
- **Usa permisos pequeños:** separa lectura (`pedidos.leer`) de acciones (`pedidos.gestionar`) y compruébalos en cada herramienta.
- **Revisa las dependencias:** al escribir esta guía, `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.16 arrastra una versión de `Microsoft.Bcl.Cryptography` con una vulnerabilidad conocida (aviso `NU1903`). Ejecuta `dotnet list package --vulnerable --include-transitive` y fija una versión corregida si hace falta.

---

## 7. Probar y depurar

- **MCP Inspector:** una herramienta web oficial para conectarse a un servidor, ver sus herramientas, recursos y *prompts*, y llamarlos a mano. Se ejecuta con `npx @modelcontextprotocol/inspector` (necesita Node.js). Es lo primero que conviene probar antes de conectar un agente.
- **Prueba sin modelo:** un `McpClient` y `CallToolAsync` bastan para escribir pruebas automáticas del servidor, como hicimos para verificar este documento.
- **Registros:** en stdio, a la salida de error. En HTTP, los registros de ASP.NET Core muestran cada petición y las excepciones de las herramientas (allí vimos el error del parámetro `ClaimsPrincipal`).
- **Versión del protocolo:** `McpClient.NegotiatedProtocolVersion` indica qué versión se ha negociado; útil cuando un cliente o servidor antiguo se comporta de forma inesperada.

---

## 8. Labs

| Lab | Qué verás |
|---|---|
| [`08-mcp-servidor`](../labs/08-mcp-servidor) | Servidor con herramientas de pedidos (dos de solo lectura y una destructiva con confirmación), un recurso y un *prompt*. `dotnet run` lo publica por HTTP en `http://localhost:5100/mcp`; con `--stdio`, por stdio |
| [`08-mcp-cliente`](../labs/08-mcp-cliente) | Un agente que descubre y usa esas herramientas. Por HTTP (arranca antes el servidor) o con `--stdio` (el cliente arranca el servidor). Ejecútalo desde la carpeta del lab |

Prueba «¿Qué pedidos tengo?» y luego «Cancela el del robot aspirador»: verás primero la aprobación del cliente y después la confirmación que pide el servidor.

> **Verificación de los labs:** compilan con las versiones indicadas y los fragmentos se compilaron aparte. El agente cliente no se probó con modelos reales.

---

## Resumen

- MCP permite publicar herramientas, recursos y *prompts* una vez y usarlos desde cualquier cliente.
- La especificación 2026-07-28 elimina las sesiones del protocolo: **cada petición es independiente**. El SDK 2.x la implementa y es compatible con versiones anteriores.
- Los métodos se publican en *snake_case*; el usuario autenticado está en `RequestContext.User`, nunca en un parámetro que rellena el modelo.
- Un `McpClientTool` es un `AIFunction`: se usa en un agente como cualquier herramienta. Filtra, aprueba lo destructivo y trata sus resultados como no fiables.
- La ***elicitation*** con MRTR permite al servidor pedir confirmación a la persona sin sesiones.
- Los servidores remotos se protegen con OAuth; los *Client ID Metadata Documents* son la forma preferida de identificar al cliente.

**Anterior:** [07 · RAG](07-rag.md) · **Siguiente:** [09 · Agent Harness y *skills*](09-harness-skills.md)

## Para saber más

- [Especificación de MCP](https://modelcontextprotocol.io/specification)
- [Documentación del SDK de C# (v2)](https://csharp.sdk.modelcontextprotocol.io/v2/concepts/getting-started.html)
- [Modo sin estado y con estado en el SDK de C#](https://csharp.sdk.modelcontextprotocol.io/v2/concepts/stateless/stateless.html)
- [Peticiones de varias vueltas (MRTR) en el SDK de C#](https://csharp.sdk.modelcontextprotocol.io/v2/concepts/mrtr/mrtr.html)
- [Anuncio del SDK de C# 2.0](https://devblogs.microsoft.com/dotnet/announcing-v20-of-the-official-mcp-csharp-sdk/)
- [MCP Inspector](https://github.com/modelcontextprotocol/inspector)
