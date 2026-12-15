# 13 · Interfaces de usuario para agentes

> **Nivel:** Intermedio · **Requisitos previos:** [04](04-herramientas.md), [05](05-primer-agente-sesiones.md)
> **Última verificación:** 2026-12-15 · **.NET:** 10 (Blazor Components.AI: 11, preview) · **Paquetes:** AGUI.Client 1.0.1, Microsoft.Agents.AI.Hosting.AGUI.AspNetCore 1.29.0-preview.261207.1
> **Estado de las APIs:** SDK .NET de AG-UI **1.0**; alojamiento AG-UI de Agent Framework en **preview**; `Microsoft.AspNetCore.Components.AI` en **preview** · **Lab:** [`13-agui-blazor`](../labs/13-agui-blazor)

## Qué vas a aprender

- Qué necesita una interfaz de chat con agentes además de mostrar texto.
- Qué es AG-UI y cómo publicar un agente con `MapAGUIServer`.
- Cómo consumirlo desde .NET con `AGUIChatClient` y montar un chat en Blazor con *streaming* y herramientas visibles.
- Cómo pedir una confirmación al usuario desde la interfaz, y por qué eso no sustituye a un control en el servidor.
- Qué opciones hay para Angular, React y Blazor en .NET 11.

---

## 1. Qué necesita una interfaz de agentes

Una interfaz que solo pinta la respuesta final se queda corta:

| Necesidad | Por qué |
|---|---|
| ***Streaming*** | Una respuesta puede tardar segundos; el texto debe aparecer según se genera |
| **Ver las herramientas** | El usuario confía más si ve «🔧 ConsultarPedido(1001)» que si recibe un dato sin saber de dónde sale |
| **Confirmaciones** | Antes de algo irreversible (cancelar, pagar), el usuario debe decir que sí |
| **Errores y cancelación** | La red falla, el modelo tarda, el usuario cierra la página |
| **Estado compartido** | Un carrito, un formulario o un plan que agente e interfaz editan a la vez |

Puedes resolverlo con tu propio protocolo sobre SSE (documento 14) o WebSockets, o con un protocolo estándar: **AG-UI**.

---

## 2. AG-UI

**AG-UI** (*Agent–User Interaction Protocol*) define cómo un agente y una interfaz se comunican: el cliente envía la conversación y las herramientas que ofrece; el servidor responde con una secuencia de **eventos** por SSE (inicio y fin de ejecución, fragmentos de texto, inicio y fin de llamadas a herramientas, estado, errores…). Hay clientes para web (por ejemplo CopilotKit), móvil y .NET.

En .NET tienes dos piezas:

| Paquete | Para qué |
|---|---|
| `AGUI.Server`, `AGUI.Client` (1.0.1) | SDK del protocolo. El cliente es un `IChatClient` (`AGUIChatClient`) |
| `Microsoft.Agents.AI.Hosting.AGUI.AspNetCore` (preview) | Publica un `AIAgent` de Agent Framework como endpoint AG-UI |

### El servidor

```csharp
builder.Services.AddAGUIServer();
// …
AIAgent agente = chatClient.AsAIAgent(name: "AsistenteCasaKilovatio", instructions: "…", tools: herramientas);
app.MapAGUIServer("/agui", agente);
```

Por defecto, el servidor es **sin estado** (no registra un almacén de sesiones): el cliente envía la conversación completa en cada ejecución. Ten en cuenta:

- **Autenticación.** `MapAGUIServer` devuelve un `IEndpointConventionBuilder`: añade `.RequireAuthorization()`. El cliente que envía la conversación puede manipularla, así que la identidad del usuario debe salir del token, no de los mensajes, y las herramientas deben comprobar los permisos (documento 17).
- **Límites.** Limita el tamaño de la petición y el número de mensajes: un cliente puede enviar una conversación enorme y hacerte pagar los tokens.
- No registres un almacén de sesiones para el agente si el cliente ya envía el historial: en nuestras pruebas, con los dos a la vez, el modelo recibía los mensajes **duplicados**.

### El cliente

```csharp
var cliente = new AGUIChatClient(new AGUIChatClientOptions(httpClient, "https://mi-servidor/agui"));
AIAgent agente = cliente.AsAIAgent();
AgentSession sesion = await agente.CreateSessionAsync();

await foreach (AgentResponseUpdate actualizacion in agente.RunStreamingAsync("¿Cómo va el pedido 1001?", sesion))
{
    foreach (AIContent contenido in actualizacion.Contents)
    {
        switch (contenido)
        {
            case TextContent texto: /* añadir al mensaje */ break;
            case FunctionCallContent llamada: /* mostrar «🔧 nombre(argumentos)» */ break;
            case FunctionResultContent resultado: /* mostrar el resultado */ break;
        }
    }
}
```

La sesión del agente cliente guarda la conversación; en cada ejecución envía **solo el mensaje nuevo** a la sesión y `AGUIChatClient` manda el historial completo al servidor. Las llamadas a herramientas del servidor llegan al cliente como contenido, para que la interfaz las muestre.

---

## 3. Herramientas de interfaz y confirmaciones

### Herramientas de interfaz (*frontend tools*)

El cliente también puede ofrecer herramientas: se **declaran** en el cliente, viajan al servidor, el modelo decide llamarlas y **se ejecutan en el cliente**. Sirven para acciones de la interfaz: abrir un diálogo, navegar, leer algo que solo tiene el navegador.

El lab las usa para pedir confirmación antes de cancelar:

```csharp
_agente = _cliente.AsAIAgent(tools: [AIFunctionFactory.Create(ConfirmarAccionAsync, name: "ConfirmarAccion")]);

[Description("Pide al usuario que confirme una acción irreversible, como cancelar un pedido.")]
private async Task<string> ConfirmarAccionAsync(string descripcion)
{
    var confirmacion = new Confirmacion(descripcion);   // la interfaz muestra una tarjeta con dos botones
    _vista.Add(confirmacion);
    await InvokeAsync(StateHasChanged);
    bool confirmada = await confirmacion.Respuesta.Task;  // espera al clic
    return confirmada ? "El usuario ha confirmado la acción." : "El usuario NO ha confirmado la acción. No la realices.";
}
```

Dale un **nombre explícito**: sin `name:`, una función local o lambda se publica con el nombre que genera el compilador (en nuestras pruebas, `_Main_g_ConfirmarAccion_5`), que el modelo no sabrá usar.

### Esto no es un control de seguridad

La herramienta de confirmación depende de que **el modelo la llame** antes de cancelar, y el cliente controla la conversación. Es una buena experiencia de usuario, pero **no impide** que el agente cancele sin preguntar si el modelo se equivoca o alguien manipula la petición.

Para un control real, la aprobación debe aplicarse **en el servidor**: `ApprovalRequiredAIFunction` (documento 04) hace que el servidor no ejecute la herramienta sin una respuesta de aprobación.

> **Aprobaciones del servidor por AG-UI: compruébalas antes de confiar en ellas.** La documentación oficial describe el flujo ([*Human-in-the-loop* con AG-UI](https://learn.microsoft.com/agent-framework/integrations/ag-ui/human-in-the-loop)) y el repositorio de Agent Framework tiene un ejemplo ([Step04_HumanInLoop](https://github.com/microsoft/agent-framework/tree/main/dotnet/samples/02-agents/AGUI/Step04_HumanInLoop)) con adaptadores en el cliente y en el servidor. En nuestra prueba, sin esos adaptadores, la petición de aprobación de una `ApprovalRequiredAIFunction` llegó al cliente como `ToolApprovalRequestContent`, pero la respuesta no volvió al servidor: el `FunctionInvokingChatClient` que incluye `AGUIChatClient` la procesaba en el cliente (falla con «Requested function not found» o «no matching ToolApprovalResponseContent»). Además, Agent Framework solo acepta aprobaciones que él mismo registró en la sesión (`ApprovalResponseBindingChatClient`), lo que exige un almacén de sesiones en el servidor. El patrón oficial no lo hemos probado: sin un modelo real, no podemos confirmar que funcione con estas versiones.

Hasta que lo compruebes con tu modelo, para acciones críticas expón **tu propia API** con la aprobación en el servidor o ejecuta el agente en el mismo proceso que la interfaz, como en los labs de consola.

---

## 4. Blazor

### Chat con Blazor Server y AG-UI (.NET 10)

El lab es un componente Blazor con render interactivo en el servidor (`@rendermode InteractiveServer`) que usa `AGUIChatClient`. Detalles que importan:

- **Actualiza la vista en cada fragmento** con `StateHasChanged()` dentro del `await foreach`.
- **Desde una herramienta de interfaz**, usa `InvokeAsync(StateHasChanged)`: la herramienta se ejecuta dentro del pipeline del agente y puede no estar en el contexto del componente.
- **Cancela al cerrar** la página (`IDisposable` y un `CancellationTokenSource`), o la petición seguirá consumiendo tokens.
- `@bind:event="oninput"` en el cuadro de texto: con el `@bind` por defecto el valor se actualiza al perder el foco y el botón de enviar sigue desactivado al pulsar Intro.
- Muestra los resultados de herramientas como texto plano, no como HTML: pueden contener datos que no controlas.

¿Por qué AG-UI si la interfaz Blazor Server ya se ejecuta en el servidor? En el lab, para enseñar el protocolo. En una aplicación Blazor Server con el agente en el mismo proceso puedes llamar al `AIAgent` directamente, y entonces las aprobaciones del servidor (documento 04) funcionan sin más. AG-UI tiene sentido cuando la interfaz es otra aplicación: Blazor WebAssembly, React, Angular o móvil.

### Blazor en .NET 11: `Microsoft.AspNetCore.Components.AI`

.NET 11 trae componentes de Blazor para interfaces con IA en el paquete `Microsoft.AspNetCore.Components.AI`, todavía en **preview** (0.1.0-preview.1, de septiembre de 2026). Necesita `net11.0`, así que no lo usamos en los labs, que van con .NET 10. Si empiezas un proyecto nuevo en .NET 11, compáralo con un chat propio como el del lab antes de decidir.

### Angular o React

AG-UI es independiente del framework. Un cliente web (por ejemplo, con CopilotKit o el cliente JavaScript de AG-UI) se conecta al mismo endpoint `/agui`. Las mismas reglas: autenticación en el endpoint, herramientas de interfaz para acciones del navegador y controles críticos en el servidor.

---

## 5. Lab

El lab [`13-agui-blazor`](../labs/13-agui-blazor) es una sola aplicación con dos papeles: servidor AG-UI en `/agui` y chat Blazor en `/`, que habla con `/agui` como lo haría una aplicación separada.

1. `dotnet run` y abre `http://localhost:5400`. Para que la interfaz hable con otro servidor AG-UI, indica su dirección en `Agui:Url`.
2. «¿Cómo va el pedido 1001?»: verás la llamada a `ConsultarPedido` y su resultado antes de la respuesta.
3. «Cancélalo»: aparece una tarjeta de confirmación. Pulsa **Rechazar** y comprueba que el pedido sigue igual; repite y pulsa **Confirmar**.
4. Pide «Cancela el pedido 1002» (en reparto): la regla de negocio de la herramienta lo impide aunque confirmes.
5. Abre las herramientas de desarrollo del navegador y busca la petición a `/agui`: es la propia interfaz llamando al endpoint, que en producción necesitaría autenticación.

> **Verificación del lab:** con un modelo simulado, probamos el protocolo con `AGUIChatClient` contra el lab en memoria (consulta, confirmación rechazada, confirmación aceptada y cancelación, historial sin duplicados) y la interfaz en un navegador (render, *streaming* de herramientas, tarjeta de confirmación y cancelación). No se probó con modelos reales.

---

## Resumen

- Una interfaz de agentes necesita *streaming*, herramientas visibles, confirmaciones y manejo de errores.
- **AG-UI** estandariza esa comunicación. Publica un agente con `AddAGUIServer` + `MapAGUIServer` y consúmelo con `AGUIChatClient`.
- Por defecto, el servidor AG-UI es **sin estado**: el cliente envía el historial. Protege el endpoint y limita lo que acepta.
- Las **herramientas de interfaz** se ejecutan en el cliente; úsalas para confirmaciones y acciones del navegador, con nombre explícito.
- Una confirmación en la interfaz **no es un control de seguridad**. Las aprobaciones del servidor por AG-UI necesitan el patrón de la documentación oficial, con adaptadores en cliente y servidor; sin él, en nuestras pruebas, no funcionaron. Compruébalas antes de confiarles una acción crítica.
- `Microsoft.AspNetCore.Components.AI` necesita .NET 11 y sigue en preview.

**Anterior:** [12 · A2A e interoperabilidad](12-a2a-interoperabilidad.md) · **Siguiente:** [14 · Hosting y despliegue](14-hosting-despliegue.md)

## Para saber más

- [AG-UI en Agent Framework (Microsoft Learn)](https://learn.microsoft.com/agent-framework/integrations/ag-ui)
- [Documentación del protocolo AG-UI](https://docs.ag-ui.com) y [sus eventos](https://docs.ag-ui.com/concepts/events)
- [Ejemplos de AG-UI con Agent Framework en .NET](https://github.com/microsoft/agent-framework/tree/main/dotnet/samples/02-agents/AGUI)
- [Repositorio de AG-UI, con el SDK de .NET](https://github.com/ag-ui-protocol/ag-ui)
