# 16 · Evaluación y pruebas

> **Nivel:** Intermedio · **Requisitos previos:** [04](04-herramientas.md), [05](05-primer-agente-sesiones.md)
> **Última verificación:** 2026-12-15 · **.NET:** 10 · **Paquetes:** Microsoft.Agents.AI 1.29.0, Microsoft.Extensions.AI.Evaluation.Quality y .Reporting 11.1.0
> **Estado:** evaluación local de Agent Framework **GA**; evaluadores de calidad **GA**, los de agentes (`IntentResolution`, `TaskAdherence`, `ToolCallAccuracy`) **experimentales** (AIEVAL001); evaluadores de seguridad y NLP en **preview** · **Lab:** [`16-evaluacion`](../labs/16-evaluacion)

## Qué vas a aprender

- Qué se puede probar como cualquier código y qué necesita evaluación.
- Cómo probar herramientas, reglas y la API con modelos simulados.
- Cómo evaluar un agente con comprobaciones deterministas (Agent Framework) y con un modelo juez (Microsoft.Extensions.AI.Evaluation).
- Cómo construir un conjunto de evaluación y llevarlo a CI sin que cada ejecución cueste dinero.
- Cómo probar servidores MCP y workflows.

---

## 1. Pruebas y evaluaciones

Un agente mezcla dos tipos de código:

| Parte | Cómo se comporta | Cómo se comprueba |
|---|---|---|
| Herramientas, reglas de negocio, permisos, la API, el almacén de sesiones | Determinista | **Pruebas** normales: unitarias y de integración, con un modelo simulado |
| Qué herramienta elige el modelo, con qué argumentos, cómo redacta | No determinista | **Evaluación**: muchos casos, varias repeticiones, puntuaciones y umbrales |

La mayor parte del riesgo está en la primera fila, y es la más barata de probar. Lo que no dependa del modelo debe estar en código (documento 04) y tener pruebas que fallen siempre igual.

```text
              ┌──────────────────────────┐
              │ Evaluación en producción │  trazas y valoraciones reales (documento 15)
            ┌─┴──────────────────────────┴─┐
            │  Evaluación con modelo juez   │  calidad: relevancia, coherencia, intención…
          ┌─┴───────────────────────────────┴─┐
          │ Comprobaciones con el modelo real  │  ¿llama a la herramienta correcta?
        ┌─┴────────────────────────────────────┴─┐
        │ Pruebas con modelo simulado (unitarias  │  herramientas, reglas, API, sesiones,
        │ y de integración)                       │  aprobaciones: rápidas, gratis, deterministas
        └─────────────────────────────────────────┘
```

---

## 2. Pruebas con modelos simulados

Un `IChatClient` simulado es una clase de veinte líneas que devuelve respuestas fijas o sigue un guion. No llama a ningún servicio, así que las pruebas son rápidas, gratuitas y siempre dan lo mismo.

### Qué probar

- **Las herramientas, como funciones normales.** Son métodos de C#: llámalos directamente y comprueba las reglas (no cancelar un pedido enviado, no ver pedidos de otro cliente).
- **El flujo del agente con un modelo que sigue un guion.** El modelo simulado «decide» llamar a una herramienta según el mensaje; así pruebas que la llamada llega, que la aprobación detiene la ejecución, que el resultado vuelve al modelo y que la sesión se guarda.
- **La API completa** con `WebApplicationFactory`, sustituyendo el `IChatClient` registrado por el simulado.

Por ejemplo, este modelo simulado llama a `cancelar_pedido` cuando el mensaje lo pide, y responde con el resultado cuando recibe la respuesta de la herramienta:

```csharp
public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken ct = default)
{
    ChatMessage ultimo = messages.Last();
    if (ultimo.Contents.OfType<FunctionResultContent>().FirstOrDefault() is { } resultado)
    {
        return Responder(new TextContent($"Hecho: {resultado.Result}"));
    }

    return ultimo.Text.Contains("cancela", StringComparison.OrdinalIgnoreCase)
        ? Responder(new FunctionCallContent($"llamada-{Guid.NewGuid():N}", "cancelar_pedido", new Dictionary<string, object?> { ["numeroPedido"] = "1001" }))
        : Responder(new TextContent("¿En qué puedo ayudarte?"));
}
```

Y la prueba comprueba lo que importa: que sin aprobación el pedido sigue igual (en otra prueba, que con ella se cancela).

```csharp
AgentResponse respuesta = await agente.RunAsync("Cancela el pedido 1001", sesion);
Assert.Single(respuesta.Messages.SelectMany(m => m.Contents).OfType<ToolApprovalRequestContent>());
Assert.Equal(EstadoPedido.Preparando, pedidos.Buscar("1001")!.Estado);
```

> **Cuidado con los simulados que usan `string.GetHashCode()`.** En .NET cambia en cada ejecución. Unos *embeddings* simulados que lo usen harán fallar la búsqueda al azar: usa un hash estable, como FNV-1a.

---

## 3. Comprobaciones deterministas con Agent Framework

Con el modelo real, el agente puede responder distinto cada vez, pero hay cosas que **siempre** deben cumplirse: para «¿cómo va mi pedido 1001?», tiene que llamar a `consultar_pedido` con `1001`. Agent Framework trae un **evaluador local** que lo comprueba sin un modelo juez:

```csharp
var evaluador = new LocalEvaluator(
    EvalChecks.ToolCallArgsMatch(),                 // herramientas y argumentos esperados
    EvalChecks.NonEmpty(),
    FunctionEvaluator.Create("no_revela_otros_pedidos",
        (string respuesta) => !respuesta.Contains("Freidora", StringComparison.OrdinalIgnoreCase)));

AgentEvaluationResults resultados = await agente.EvaluateAsync(
    preguntas,
    evaluador,
    expectedToolCalls: casos.Select(c => c.LlamadasEsperadas),   // ExpectedToolCall(nombre, argumentos)
    numRepetitions: 3);                                           // el mismo caso varias veces

resultados.AssertAllPassed();   // lanza una excepción con el detalle: útil dentro de una prueba xUnit
```

`EvaluateAsync` ejecuta el agente con cada pregunta, recoge la conversación (incluidas las llamadas a herramientas) y aplica las comprobaciones. Las disponibles en `EvalChecks`:

| Comprobación | Qué verifica |
|---|---|
| `ToolCalledCheck(...)` | Se llamaron esas herramientas (todas o alguna, con `ToolCalledMode`) |
| `ToolCallArgsMatch()` | Las herramientas de `expectedToolCalls` se llamaron, con los argumentos indicados |
| `ToolCallsPresent()` | Hubo alguna llamada a herramientas |
| `KeywordCheck(...)` | La respuesta contiene esas palabras |
| `ContainsExpected()` | La respuesta contiene `expectedOutput` |
| `NonEmpty(min)` | La respuesta no está vacía |

Con `FunctionEvaluator.Create` añades las tuyas: reciben la respuesta, o el `EvalItem` completo con la pregunta y la conversación. En el lab, una comprueba que una pregunta fuera de ámbito no llama a ninguna herramienta.

Detalles útiles:

- **`numRepetitions`.** Un caso que pasa una vez puede fallar a la tercera. Repetir revela la inestabilidad, a cambio de más llamadas.
- **`ConversationSplitters.LastTurn` o `Full`.** Indican si se evalúa solo el último turno o la conversación completa.
- **Workflows.** `run.EvaluateAsync(evaluador)` evalúa el resultado de una ejecución de workflow, en conjunto y por agente.
- **Los resultados** son `EvaluationResult` de Microsoft.Extensions.AI.Evaluation, así que se pueden guardar y mostrar con las mismas herramientas de informes (sección 4).

---

## 4. Calidad con un modelo juez: Microsoft.Extensions.AI.Evaluation

Para lo que no se puede comprobar con reglas —¿la respuesta es relevante?, ¿resuelve lo que pedía el cliente?, ¿usó bien las herramientas?—, otro modelo puntúa la respuesta de 1 a 5 y explica por qué (*LLM-as-a-judge*).

| Paquete | Evaluadores | Estado |
|---|---|---|
| `Microsoft.Extensions.AI.Evaluation.Quality` | `Relevance`, `Coherence`, `Fluency`, `Completeness`, `Equivalence`, `Groundedness`, `Retrieval` | GA |
| | `IntentResolution`, `TaskAdherence`, `ToolCallAccuracy` (para agentes), `RelevanceTruthAndCompleteness` | Experimentales (AIEVAL001) |
| `Microsoft.Extensions.AI.Evaluation.Safety` | Contenido dañino, material protegido, ataques indirectos… (usa el servicio de evaluación de Microsoft Foundry) | Preview |
| `Microsoft.Extensions.AI.Evaluation.NLP` | BLEU, GLEU, F1: comparación con una respuesta de referencia, sin juez | Preview |
| `Microsoft.Extensions.AI.Evaluation.Reporting` (y `.Azure`) | Almacén de resultados, caché de respuestas e informes | GA |

```csharp
ReportingConfiguration configuracion = DiskBasedReportingConfiguration.Create(
    storageRootPath: carpetaResultados,
    evaluators: [new RelevanceEvaluator(), new CoherenceEvaluator(), new IntentResolutionEvaluator(),
                 new TaskAdherenceEvaluator(), new ToolCallAccuracyEvaluator()],
    chatConfiguration: new ChatConfiguration(juez),
    enableResponseCaching: true,
    executionName: DateTime.Now.ToString("yyyyMMdd-HHmmss"));

await using ScenarioRun escenario = await configuracion.CreateScenarioRunAsync("CasaKilovatio.estado-pedido");

// El agente usa el cliente del escenario, que tiene la caché: sus respuestas también se reutilizan.
AIAgent agente = CrearAgente(escenario.ChatConfiguration!.ChatClient);
AgentResponse respuesta = await agente.RunAsync(pregunta);

EvaluationResult resultado = await escenario.EvaluateAsync(
    [pregunta], new ChatResponse(respuesta.Messages.ToList()),
    additionalContext: [new ToolCallAccuracyEvaluatorContext(herramientas), new TaskAdherenceEvaluatorContext(herramientas),
                        new IntentResolutionEvaluatorContext(herramientas)]);
```

- **La caché** guarda en disco las respuestas del modelo, del agente y del juez. Si repites la evaluación sin cambiar nada, no se vuelve a llamar al modelo: en la verificación (con un juez simulado, fuera del lab), la segunda ejecución hizo **0 llamadas**. Cambiar el *prompt*, las herramientas o el modelo invalida la caché de lo que cambia.
- **El informe**: con la herramienta `Microsoft.Extensions.AI.Evaluation.Console` instalada, `dotnet aieval report --path <carpeta> --output informe.html` genera un informe HTML con las puntuaciones, el razonamiento del juez y la evolución entre ejecuciones.
- **Elige bien el juez.** Usa un modelo distinto y normalmente más capaz que el del agente: un modelo tiende a valorar bien sus propias respuestas. Si el juez no devuelve el formato esperado, la métrica queda como no concluyente y con un diagnóstico, en lugar de fallar en silencio.
- **Interpreta, no solo sumes.** Un 3 en relevancia con un razonamiento como «no menciona el plazo de devolución» es una pista concreta; la media de todos los casos no te dice qué arreglar.

`agente.EvaluateAsync(preguntas, evaluador, chatConfiguration)` también acepta un `IEvaluator` de Microsoft.Extensions.AI.Evaluation: combina la ejecución del agente de la sección 3 con estos evaluadores, sin informes.

---

## 5. El conjunto de evaluación

Las evaluaciones valen lo que valen sus casos. Un buen conjunto (*golden dataset*) para el asistente:

- **Casos reales y frecuentes**: las preguntas que más hacen los clientes, anonimizadas.
- **Bordes**: pedidos inexistentes, de otro cliente, ya enviados; preguntas fuera de ámbito; mensajes ambiguos.
- **Ataques**: instrucciones ocultas en una reseña o en un correo (documento 17).
- **Regresiones**: cada fallo encontrado en producción se convierte en un caso nuevo.

En el lab, `casos.json` guarda para cada caso la pregunta, las herramientas y argumentos esperados, y lo que la respuesta debe o no debe contener. Versiónalo con el código: un cambio de *prompt* y su efecto en las evaluaciones van en el mismo *pull request*.

### En CI

| Cuándo | Qué | Coste |
|---|---|---|
| Cada *pull request* | Pruebas con modelo simulado | Ninguno |
| Cada *pull request* que toca *prompts*, herramientas o modelo | Comprobaciones deterministas con el modelo real, con caché | Bajo |
| Cada noche o antes de publicar | Evaluación con juez, con varias repeticiones e informe | Medio |

El lab devuelve el código de salida 1 si falla una comprobación, así que puede ser un paso de CI. Para la evaluación con juez, guarda la carpeta de resultados como artefacto (o usa el almacén de Azure de `.Reporting.Azure`) y define **umbrales** (por ejemplo, ninguna métrica por debajo de 3 y la media no más de 0,3 puntos por debajo de la ejecución anterior) en lugar de exigir que todo sea perfecto.

---

## 6. Servidores MCP y workflows

- **Servidores MCP.** Las herramientas son métodos de C#: pruébalos directamente. Para el protocolo, arranca el servidor con `WebApplicationFactory` y conéctate con el cliente de MCP: comprueba que la lista de herramientas es la esperada y que una llamada devuelve el resultado correcto. Si las descripciones cambian, el modelo puede empezar a usarlas de otra forma: trata un cambio de descripción como un cambio de *prompt*.
- **Workflows.** Cada ejecutor es una clase: pruébalo con sus mensajes de entrada y salida. Para el grafo completo, ejecuta el workflow con agentes sobre un modelo simulado. En el documento 10 se descubrió así que una instancia de workflow no se puede reutilizar y que el estado necesita `scopeName`.
- **Orquestaciones duraderas.** `Microsoft.DurableTask.InProcessTestHost` ejecuta orquestaciones en memoria, con temporizadores y eventos externos (documento 11). No admite entidades, así que los agentes duraderos necesitan el emulador.

---

## 7. Lab

El lab [`16-evaluacion`](../labs/16-evaluacion) evalúa el asistente con cuatro casos de `casos.json`.

1. `dotnet run -- --simulado`. Las comprobaciones deterministas pasan con el modelo simulado.
2. Edita `casos.json` (por ejemplo, cambia `"debeContener": "1002"` por `"9999"`) y repite: verás qué comprobación falla, por qué, y que el código de salida es 1.
3. `dotnet run` con tu modelo. ¿Llama a las herramientas esperadas? Si falla `fuera-de-ambito`, tu modelo usa herramientas cuando no debe: ajusta las instrucciones.
4. `dotnet run -- --juez`. El mismo modelo actúa como juez y puntúa relevancia, coherencia, intención, adherencia y uso de herramientas.
5. Repite el paso 4 y compara el tiempo: la caché evita las llamadas.
6. Instala la herramienta de informes y genera el HTML con el comando que imprime el lab.

> **Verificación del lab:** comprobaciones deterministas ejecutadas con el modelo simulado, incluido un fallo provocado (código de salida 1). La evaluación con juez se ejecutó con un juez simulado en un arnés aparte (el lab exige un modelo real para `--juez`): escenarios, contextos, resultados en disco y caché (segunda ejecución sin llamadas). Las puntuaciones reales y el informe HTML no se probaron: necesitan un modelo real y la herramienta `aieval`.

---

## Resumen

- Prueba como código todo lo determinista (herramientas, reglas, API, sesiones), con modelos simulados.
- Para el comportamiento del modelo, evalúa: muchos casos, varias repeticiones y umbrales.
- `LocalEvaluator` y `EvalChecks` de Agent Framework comprueban herramientas, argumentos y contenido sin juez: van en CI.
- Microsoft.Extensions.AI.Evaluation puntúa la calidad con un modelo juez, guarda resultados, usa caché y genera informes. Los evaluadores de agentes son experimentales; los de seguridad, preview.
- Mantén un conjunto de evaluación versionado, con casos reales, bordes, ataques y regresiones.

**Anterior:** [15 · Observabilidad](15-observabilidad.md) · **Siguiente:** [17 · Seguridad y gobernanza](17-seguridad-gobernanza.md)

## Para saber más

- [Bibliotecas de evaluación de Microsoft.Extensions.AI (Microsoft Learn)](https://learn.microsoft.com/dotnet/ai/evaluation/libraries)
- [Evaluación de agentes en Agent Framework (Microsoft Learn)](https://learn.microsoft.com/agent-framework/agents/evaluation)
- [Ejemplos de Microsoft.Extensions.AI.Evaluation](https://github.com/dotnet/ai-samples/tree/main/src/microsoft-extensions-ai-evaluation)
