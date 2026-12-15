# 15 · Observabilidad

> **Nivel:** Intermedio · **Requisitos previos:** [03](03-microsoft-extensions-ai.md), [05](05-primer-agente-sesiones.md)
> **Última verificación:** 2026-12-15 · **.NET:** 10 · **Paquetes:** Microsoft.Agents.AI 1.29.0, Microsoft.Extensions.AI 11.1.0, OpenTelemetry 1.22.0
> **Estado:** instrumentación de MEAI y Agent Framework **GA**; las **convenciones semánticas GenAI** de OpenTelemetry siguen **en desarrollo** (los nombres pueden cambiar) · **Lab:** [`15-observabilidad`](../labs/15-observabilidad)

## Qué vas a aprender

- Qué hay que observar en un agente y por qué no basta con los registros.
- Cómo activar las trazas y métricas de OpenTelemetry en `IChatClient` y en `AIAgent`.
- Qué contiene cada traza según las convenciones GenAI y qué datos sensibles quedan fuera por defecto.
- Cómo añadir telemetría propia: trazas de negocio, coste estimado y métricas.
- Cómo verlo todo en el panel de Aspire y qué alertas configurar.

---

## 1. Qué hay que observar

Un agente es una caja negra que decide sola qué hacer. Cuando un cliente dice «el asistente me ha dicho algo raro», necesitas reconstruir **qué pasó en ese turno**:

| Pregunta | Dónde está la respuesta |
|---|---|
| ¿Qué herramientas llamó y con qué argumentos? | Trazas `execute_tool` |
| ¿Cuántas llamadas al modelo hizo? ¿Cuánto tardó cada una? | Trazas `chat` dentro de `invoke_agent` |
| ¿Cuántos tokens gastó? ¿Cuánto costó? | Atributos `gen_ai.usage.*` y métricas |
| ¿Falló una herramienta o el modelo? | Estado de error de la traza y registros asociados |
| ¿Está empeorando la latencia o el coste? | Métricas `gen_ai.client.*` y las propias |

**OpenTelemetry** es el estándar para recogerlo: trazas (qué pasó y en qué orden), métricas (agregados en el tiempo) y registros, correlacionados por el identificador de traza. Microsoft.Extensions.AI y Agent Framework ya generan telemetría con las **convenciones semánticas GenAI**: solo hay que activarla y decidir adónde enviarla.

> **Convenciones en desarrollo.** Las convenciones GenAI siguen marcadas como *Development* y desde junio de 2026 viven en su propio repositorio ([semantic-conventions-genai](https://github.com/open-telemetry/semantic-conventions-genai)). Los nombres de este documento son los que emiten las versiones indicadas; si construyes paneles o alertas sobre ellos, revísalos al actualizar paquetes.

---

## 2. Activar la telemetría

Hay dos capas que instrumentar, y conviene hacerlo en las dos:

```csharp
IChatClient modelo = clienteDelProveedor
    .AsBuilder()
    .UseOpenTelemetry(sourceName: "CasaKilovatio.Modelo")   // una traza "chat" por llamada al modelo
    .Build();

AIAgent agente = modelo
    .AsAIAgent(name: "AsistenteCasaKilovatio", instructions: "…", tools: herramientas)
    .AsBuilder()
    .UseOpenTelemetry(sourceName: "CasaKilovatio.Agente")   // "invoke_agent" y una "execute_tool" por herramienta
    .Build();
```

`UseOpenTelemetry` crea un `ActivitySource` y un `Meter` con el nombre que le das. Después, registra esos nombres en el SDK de OpenTelemetry:

```csharp
using TracerProvider trazas = Sdk.CreateTracerProviderBuilder()
    .SetResourceBuilder(ResourceBuilder.CreateDefault().AddService("CasaKilovatio.Api"))
    .AddSource("CasaKilovatio.*")      // admite comodines
    .AddOtlpExporter()                 // al panel de Aspire, a un colector o a tu proveedor
    .Build();

using MeterProvider metricas = Sdk.CreateMeterProviderBuilder()
    .AddMeter("CasaKilovatio.*")
    .AddOtlpExporter()
    .Build();
```

En una aplicación ASP.NET Core usa `builder.Services.AddOpenTelemetry().WithTracing(…).WithMetrics(…)`, o los *service defaults* de Aspire (documento 14), que ya configuran el exportador OTLP a partir de `OTEL_EXPORTER_OTLP_ENDPOINT`.

### Lo que se obtiene

Un turno del lab, con una herramienta, produce este árbol:

```text
atender_cliente                      648 ms                      ← traza propia (sección 4)
  invoke_agent AsistenteCasaKilovatio  638 ms  tokens 332→80
    chat gpt-…                         351 ms  tokens 161→40     ← el modelo decide llamar a la herramienta
    execute_tool consultar_pedido       30 ms
    chat gpt-…                         210 ms  tokens 171→40     ← el modelo redacta la respuesta
```

Atributos principales (comprobados con los paquetes de este documento):

| Traza | Atributos |
|---|---|
| `invoke_agent {nombre}` | `gen_ai.operation.name`, `gen_ai.agent.id`, `gen_ai.agent.name`, `gen_ai.provider.name`, `gen_ai.request.model`, `gen_ai.usage.input_tokens` y `output_tokens` (suma del turno) |
| `chat {modelo}` | `gen_ai.request.model`, `gen_ai.response.model`, `gen_ai.usage.*`, `gen_ai.tool.definitions`, `server.address` |
| `execute_tool {herramienta}` | `gen_ai.tool.name`, `gen_ai.tool.call.id`, `gen_ai.tool.description`, `gen_ai.tool.type` |

Y dos métricas por cada fuente: `gen_ai.client.token.usage` (histograma de tokens, con `gen_ai.token.type` = `input` u `output`) y `gen_ai.client.operation.duration` (segundos).

### Datos sensibles

Por defecto, las trazas **no** incluyen el contenido: ni las instrucciones, ni los mensajes, ni los argumentos o resultados de las herramientas. Con `EnableSensitiveData = true` se añaden `gen_ai.system_instructions`, `gen_ai.input.messages`, `gen_ai.output.messages`, `gen_ai.tool.call.arguments` y `gen_ai.tool.call.result`:

```csharp
.UseOpenTelemetry(sourceName: "CasaKilovatio.Agente", configure: o => o.EnableSensitiveData = entorno.IsDevelopment())
```

Actívalo **solo en desarrollo**. En producción, esos atributos llevarían datos personales de los clientes (nombres, direcciones, pedidos) a tu sistema de telemetría, con otra retención y otros permisos (documento 17). Si necesitas analizar conversaciones reales, hazlo con un almacén pensado para ello y con la base legal correspondiente, no con trazas.

---

## 3. Dónde verlo: el panel de Aspire

El panel de Aspire recibe OTLP y muestra trazas, métricas y registros, con una vista específica para las llamadas GenAI (mensajes, herramientas y tokens de cada paso).

- **Con un AppHost de Aspire** (documento 14), el panel arranca con la aplicación y los proyectos ya envían su telemetría.
- **Sin AppHost**, arráncalo solo:

  ```powershell
  docker run --rm -it -d -p 18888:18888 -p 4317:18889 -p 4318:18890 --name aspire-dashboard mcr.microsoft.com/aspire/dashboard:latest
  ```

  o con la CLI de Aspire: `aspire dashboard run`. Abre `http://localhost:18888` con el enlace de acceso que aparece en los registros del contenedor (`docker logs aspire-dashboard`) y envía la telemetría a `http://localhost:4317`.

> La imagen del panel cambió de repositorio: ahora es `mcr.microsoft.com/aspire/dashboard`. La antigua, `mcr.microsoft.com/dotnet/aspire-dashboard`, aparece todavía en muchos ejemplos.

En producción, el mismo OTLP va a Azure Monitor (Application Insights), Grafana, Datadog, Honeycomb… Cambia el exportador, no la instrumentación.

---

## 4. Telemetría propia

La instrumentación de los paquetes explica **cómo** respondió el agente. Para saber **qué significa** para tu negocio, añade la tuya.

### Una traza por turno

Agrupa todo lo que hace el agente para responder a un mensaje, con los datos que te servirán para buscar:

```csharp
private static readonly ActivitySource Fuente = new("CasaKilovatio.Api");

using Activity? turno = Fuente.StartActivity("atender_cliente");
turno?.SetTag("gen_ai.conversation.id", conversacionId);
turno?.SetTag("casakilovatio.canal", "web");
// … agente.RunStreamingAsync(…) …
```

No pongas en las etiquetas el identificador del cliente ni nada que permita identificarlo, salvo que tu sistema de telemetría esté autorizado a guardarlo. Un identificador de conversación opaco basta para buscar la traza cuando un cliente reclama.

### Coste estimado

Las convenciones GenAI miden tokens, no dinero. El lab añade un middleware que multiplica los tokens por una tabla de precios, registra la métrica `casakilovatio.llm.coste` y añade el coste a la traza `chat`:

```csharp
IChatClient modelo = cliente.AsBuilder()
    .UseOpenTelemetry(sourceName: "CasaKilovatio.Modelo")          // capa externa: crea la traza "chat"
    .Use(interno => new CosteEstimado(interno, medidor, precioEntrada, precioSalida))  // capa interna: la completa
    .Build();
```

El orden importa: la primera capa añadida es la más externa, así que cuando se ejecuta `CosteEstimado`, `Activity.Current` ya es la traza `chat`. Ten en cuenta que es una **estimación**: no incluye descuentos por caché de *prompts*, tokens de razonamiento facturados aparte ni cambios de tarifa. La factura del proveedor manda.

### Métricas de negocio

```csharp
Counter<long> turnos = medidor.CreateCounter<long>("casakilovatio.turnos", unit: "{turno}");
turnos.Add(1, new KeyValuePair<string, object?>("resultado", "ok"));
```

Otras útiles: conversaciones que terminan en una persona del equipo, aprobaciones pedidas y rechazadas, herramientas que devuelven «no encontrado». Usa un prefijo propio (`casakilovatio.`) para no chocar con las convenciones.

### Registros correlacionados

Con `AddOpenTelemetry` en el `ILoggerFactory`, cada registro lleva el identificador de la traza en curso. Un `LogWarning` dentro de una herramienta aparece en el panel junto a su `execute_tool`.

---

## 5. Alertas

| Señal | Métrica | Ejemplo de umbral |
|---|---|---|
| Latencia | `gen_ai.client.operation.duration` (p95) de `invoke_agent` | > 10 s durante 10 min |
| Errores | Trazas `invoke_agent` o `chat` con estado de error | > 2 % de los turnos |
| Coste | `casakilovatio.llm.coste` por hora | > el doble de la media de la semana |
| Bucles | Llamadas `chat` por `invoke_agent` | > 8 en un turno: el agente no termina |
| Tokens por turno | Atributo `gen_ai.usage.input_tokens` de la traza `invoke_agent` (o la métrica `gen_ai.client.token.usage` con `gen_ai.token.type=input`) | Crece sin parar: el historial no se compacta (documento 06) |

Un aumento brusco de llamadas a una herramienta concreta, o de herramientas que fallan por permisos, también puede indicar un intento de abuso (documento 17).

---

## 6. Lab

El lab [`15-observabilidad`](../labs/15-observabilidad) es un agente con dos herramientas de pedidos, instrumentado en todas las capas. Al terminar cada turno imprime la traza como un árbol.

1. `dotnet run -- --simulado`. Sin modelo ni coste, verás tres turnos con su árbol de trazas.
2. Añade precios: `dotnet run -- --simulado --Precios:EntradaPorMillon=2 --Precios:SalidaPorMillon=8`. Aparece el coste por llamada y el total.
3. `--detalle` imprime cada tramo con todos sus atributos y las métricas. Busca `gen_ai.usage.input_tokens` y `casakilovatio.coste_eur`.
4. Añade `--sensible` y compara: ahora salen los mensajes, los argumentos y los resultados.
5. Arranca el panel de Aspire (sección 3) y ejecuta con `--otlp`. Abre la traza de la consulta del pedido 2001 y busca el aviso registrado dentro de `execute_tool`.
6. Ejecuta sin `--simulado`, con tu modelo, y compara latencias y tokens reales.

> **Verificación del lab:** ejecutado con el modelo simulado: árbol de trazas, atributos GenAI, métricas, coste estimado y datos sensibles. El envío por OTLP se ejecutó sin errores, pero sin panel escuchando: no se comprobó la vista en el panel de Aspire. No se probó con modelos reales.

---

## Resumen

- Instrumenta las dos capas: `UseOpenTelemetry` en el `IChatClient` (trazas `chat`) y en el `AIAgent` (`invoke_agent` y `execute_tool`).
- Registra las fuentes y medidores en el SDK de OpenTelemetry y exporta por OTLP: al panel de Aspire en desarrollo, a tu proveedor en producción.
- Las convenciones GenAI siguen en desarrollo: los nombres pueden cambiar.
- El contenido de los mensajes no se guarda salvo con `EnableSensitiveData`, que solo debe activarse en desarrollo.
- Añade telemetría propia: una traza por turno, el coste estimado y métricas de negocio, con un prefijo propio.
- Alerta sobre latencia, errores, coste, bucles y crecimiento de tokens.

**Anterior:** [14 · Hosting y despliegue](14-hosting-despliegue.md) · **Siguiente:** [16 · Evaluación y pruebas](16-evaluacion-pruebas.md)

## Para saber más

- [Observabilidad en Agent Framework (Microsoft Learn)](https://learn.microsoft.com/agent-framework/agents/observability)
- [Convenciones semánticas GenAI de OpenTelemetry](https://opentelemetry.io/docs/specs/semconv/gen-ai/)
- [Panel de Aspire en modo independiente](https://aspire.dev/dashboard/standalone/)
- [OpenTelemetry para .NET](https://opentelemetry.io/docs/languages/dotnet/)
