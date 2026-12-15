# 07 · RAG: dar conocimiento al agente

> **Nivel:** Intermedio · **Requisitos previos:** [03](03-microsoft-extensions-ai.md) (*embeddings*), [05](05-primer-agente-sesiones.md)
> **Última verificación:** 2026-12-15 · **.NET:** 10 · **Paquetes:** Microsoft.Extensions.VectorData.Abstractions 11.1.0, CommunityToolkit.VectorData.InMemory 1.0.1, Microsoft.Extensions.DataIngestion 11.1.0-preview.1.26607.12, Microsoft.ML.Tokenizers 3.0.0, Microsoft.Agents.AI 1.29.0
> **Estado de las APIs:** VectorData y conectores GA; **DataIngestion en preview** · **Lab:** [`07-rag`](../labs/07-rag)

## Qué vas a aprender

- Qué es RAG y cuándo usarlo.
- Cómo leer y trocear documentos con Microsoft.Extensions.DataIngestion.
- Cómo guardar y buscar fragmentos con Microsoft.Extensions.VectorData, y qué conector usar.
- Cómo conectar la búsqueda a un agente: en cada turno o como herramienta.
- Cómo citar las fuentes y evitar respuestas inventadas.

---

## 1. Qué es RAG

Un modelo solo sabe lo que aprendió al entrenarse. No conoce las políticas de tu empresa, tu catálogo ni tus procedimientos. **RAG** (*Retrieval-Augmented Generation*, generación aumentada con recuperación) resuelve esto en tres pasos:

```mermaid
flowchart LR
    subgraph Ingesta: una vez o cuando cambian los documentos
        D[Documentos] --> L[Leer] --> T[Trocear] --> E[Calcular embeddings] --> V[(Almacén vectorial)]
    end
    subgraph En cada pregunta
        P[Pregunta] --> B[Buscar fragmentos parecidos]
        V --> B
        B --> M[Modelo: responde con esos fragmentos y cita la fuente]
    end
```

1. **Ingesta:** se leen los documentos, se trocean en fragmentos y se guarda cada fragmento con su *embedding* (documento 03).
2. **Recuperación:** con cada pregunta, se buscan los fragmentos de significado más parecido.
3. **Generación:** el modelo responde usando esos fragmentos, y cita de dónde salen.

### ¿RAG u otra cosa?

| Necesidad | Solución |
|---|---|
| Responder sobre documentos (políticas, manuales, preguntas frecuentes) | **RAG** |
| Datos que cambian a cada momento (estado de un pedido, stock) | **Herramientas** que consultan la fuente (documento 04) |
| Pocas reglas que aplican siempre | Las **instrucciones** del agente |
| Conocimiento de un procedimiento que solo hace falta a veces | ***Skills*** (documento 09) |
| Recordar cosas del usuario | **Memoria** (documento 06) |

---

## 2. Ingesta con Microsoft.Extensions.DataIngestion

`Microsoft.Extensions.DataIngestion` define las piezas de un proceso de ingesta. Está en **preview**.

| Pieza | Qué hace | Ejemplos incluidos |
|---|---|---|
| Lector (`IngestionDocumentReader`) | Convierte un fichero en un documento con estructura: secciones, párrafos, tablas, imágenes | `MarkdownReader` (paquete `.Markdig`), `MarkItDownReader` (paquete `.MarkItDown`, para PDF, Word…) |
| Procesador de documento | Transforma el documento completo | `ImageAlternativeTextEnricher` (describe imágenes con un modelo) |
| Troceador (`IngestionChunker<T>`) | Divide el documento en fragmentos | `HeaderChunker`, `SectionChunker`, `DocumentTokenChunker`, `SemanticSimilarityChunker` |
| Procesador de fragmentos | Añade información a cada fragmento con un modelo | `SummaryEnricher`, `KeywordEnricher`, `ClassificationEnricher`, `SentimentEnricher` |
| Escritor (`IngestionChunkWriter<T>`) | Guarda los fragmentos | `VectorStoreWriter<T>` |
| `IngestionPipeline<T>` | Une lector, troceador, procesadores y escritor | — |

### Trocear bien

El troceado es la decisión que más afecta a la calidad. Un fragmento debe tener **sentido por sí solo** y ser **lo bastante pequeño** para que la búsqueda sea precisa.

En el lab comparamos dos troceadores con el mismo documento de envíos (una introducción y cuatro secciones):

| Troceador | Resultado |
|---|---|
| `SectionChunker` (máximo 300 tokens) | **1 fragmento** con todo el documento: cabía entero en el límite |
| `SectionChunker` (máximo 100 tokens) | 4 fragmentos cortados **a mitad de frase** («… y Melilla con un plazo de 5 a 8 días») |
| `HeaderChunker` (máximo 300 tokens) | **5 fragmentos, uno por encabezado**, con la ruta de la sección como contexto («Envíos › Canarias, Ceuta y Melilla») |

Para documentos con encabezados, `HeaderChunker` es la mejor opción: respeta la estructura y permite citar la sección exacta.

```csharp
var lector = new MarkdownReader();

// Un fragmento por encabezado: respeta la estructura del documento y permite citar la sección exacta.
// El tokenizador limita el tamaño: una sección muy larga se divide en varios fragmentos.
var troceador = new HeaderChunker(new IngestionChunkerOptions(TiktokenTokenizer.CreateForEncoding("o200k_base"))
{
    MaxTokensPerChunk = 300,
});

IngestionDocument documento = await lector.ReadAsync(new FileInfo(fichero), identifier: nombre, cancellationToken: ct);

await foreach (IngestionChunk<string> trozo in troceador.ProcessAsync(documento, ct))
{
    // trozo.Content: el texto, con sus encabezados
    // trozo.Context: la ruta de la sección, por ejemplo "# Envíos ## Coste del envío"
}
```

Otras recomendaciones:

- **Limpia los documentos** antes: cabeceras y pies de página repetidos, índices y avisos legales empeoran la búsqueda.
- **Guarda metadatos** con cada fragmento: documento, sección, fecha, idioma, categoría. Sirven para citar y para filtrar.
- **Usa claves estables** (por ejemplo, documento y número de fragmento): volver a ingerir sustituye los fragmentos en lugar de duplicarlos.
- **Reingiere cuando cambien los documentos**, y elimina los fragmentos de documentos que ya no existen.

---

## 3. Almacenes vectoriales con Microsoft.Extensions.VectorData

`Microsoft.Extensions.VectorData` es para las bases de datos vectoriales lo que `IChatClient` es para los modelos: **una abstracción común**. El código de búsqueda es el mismo con cualquier almacén.

> [!IMPORTANT]
> **Los conectores han cambiado de paquete.** Ahora se publican como `CommunityToolkit.VectorData.*` (versiones 1.0.x, estables). Los antiguos `Microsoft.SemanticKernel.Connectors.*` (1.74, preview) **fallan en tiempo de ejecución** con Microsoft.Extensions.VectorData.Abstractions 11.1: compilan, pero la búsqueda lanza `TypeLoadException` (lo comprobamos con el conector en memoria). Si sigues un tutorial anterior, cambia el paquete y el espacio de nombres.

| Almacén | Paquete |
|---|---|
| En memoria (aprender, pruebas) | `CommunityToolkit.VectorData.InMemory` |
| Azure AI Search | `CommunityToolkit.VectorData.AzureAISearch` |
| Qdrant | `CommunityToolkit.VectorData.Qdrant` |
| PostgreSQL con pgvector | `CommunityToolkit.VectorData.PgVector` |
| SQL Server 2025 y Azure SQL | `CommunityToolkit.VectorData.SqlServer` |
| Azure Cosmos DB (NoSQL) y Azure DocumentDB (compatible con MongoDB) | `CommunityToolkit.VectorData.AzureCosmosDB`, `CommunityToolkit.VectorData.AzureDocumentDB` (los antiguos `.CosmosNoSql` y `.CosmosMongoDB` están deprecados) |
| Redis | `CommunityToolkit.VectorData.Redis` |
| Weaviate | `CommunityToolkit.VectorData.Weaviate` |
| SQLite, Chroma, Milvus | `CommunityToolkit.VectorData.SqliteVec`, `.Chroma`, `.Milvus` (preview) |

### Definir el registro

Cada fragmento es una clase con una clave, datos y un vector:

```csharp
public sealed class Articulo
{
    [VectorStoreKey]
    public string Id { get; set; } = "";

    [VectorStoreData(IsIndexed = true)]          // se puede filtrar por este campo
    public string Categoria { get; set; } = "";

    [VectorStoreData]
    public string Titulo { get; set; } = "";

    [VectorStoreData(IsFullTextIndexed = true)]  // búsqueda por palabras clave (búsqueda híbrida)
    public string Texto { get; set; } = "";

    // De tipo string: el almacén genera el vector con el IEmbeddingGenerator configurado.
    [VectorStoreVector(1536, DistanceFunction = DistanceFunction.CosineSimilarity)]
    public string Vector => Texto;
}
```

Si la propiedad del vector es de tipo `string`, **el almacén calcula el *embedding* por ti** al guardar y al buscar, con el generador que le des. Si prefieres calcularlo tú, usa `ReadOnlyMemory<float>`.

El número de dimensiones (1536 en el ejemplo) depende del modelo de *embeddings*. Si no lo conoces de antemano, el lab lo averigua generando un vector de prueba y define el esquema en código con `VectorStoreCollectionDefinition`.

### Guardar y buscar

```csharp
var almacen = new InMemoryVectorStore(new InMemoryVectorStoreOptions { EmbeddingGenerator = generador });
VectorStoreCollection<string, Articulo> articulos = almacen.GetCollection<string, Articulo>("articulos");
await articulos.EnsureCollectionExistsAsync();

await articulos.UpsertAsync(new Articulo
{
    Id = "envios-canarias",
    Categoria = "envios",
    Titulo = "Envíos a Canarias",
    Texto = "Enviamos a Canarias en 5 a 8 días laborables por 14,90 €.",
});
```

```csharp
await foreach (VectorSearchResult<Articulo> resultado in articulos.SearchAsync(
    "¿Cuánto tarda un pedido a Tenerife?",
    top: 3,
    new VectorSearchOptions<Articulo> { Filter = a => a.Categoria == "envios" }))
{
    Console.WriteLine($"{resultado.Score:0.00} · {resultado.Record.Titulo}");
}
```

Para pasar a producción **solo cambia la creación del almacén**: el resto del código es el mismo.

---

## 4. Mejorar la búsqueda

| Técnica | Qué resuelve | Cómo |
|---|---|---|
| **Filtros** | Buscar solo en lo que aplica: un idioma, una categoría, los documentos que el usuario puede ver | `VectorSearchOptions.Filter` sobre campos con `IsIndexed = true` |
| **Umbral de puntuación** | No meter en el contexto fragmentos que no tienen nada que ver | Descartar resultados con puntuación baja (`ScoreThreshold`, o filtrando como el lab) |
| **Búsqueda híbrida** | Las búsquedas vectoriales fallan con códigos, referencias y nombres propios («REF-1234») | `HybridSearchAsync`: combina vector y palabras clave. Solo en conectores que implementan `IKeywordHybridSearchable<T>` (el almacén en memoria no) |
| ***Reranking*** | La búsqueda vectorial es rápida pero aproximada | Recuperar más resultados (20) y reordenarlos con un modelo de *reranking* o con el propio LLM, quedándote con los mejores 3-5 |
| **Reescribir la pregunta** | «¿Y a Canarias?» no tiene sentido sin el historial | Pedir a un modelo que convierta la última pregunta en una consulta completa antes de buscar |

```csharp
if (articulos is IKeywordHybridSearchable<Articulo> hibrida)
{
    await foreach (VectorSearchResult<Articulo> r in hibrida.HybridSearchAsync(
        "pedido a Tenerife", keywords: ["Canarias"], top: 3))
    {
        Console.WriteLine($"{r.Score:0.00} · {r.Record.Titulo}");
    }
}
```

> [!IMPORTANT]
> **Permisos:** si los documentos no son públicos, filtra en la búsqueda por lo que el usuario puede ver. Que el modelo no lo mencione no basta: si un fragmento llega al contexto, puede acabar en la respuesta.

---

## 5. Conectar RAG a un agente

Agent Framework incluye **`TextSearchProvider`**, un proveedor de contexto (documento 06) que recibe tu función de búsqueda y se encarga del resto:

```csharp
async Task<IEnumerable<TextSearchProvider.TextSearchResult>> Buscar(string consulta, CancellationToken ct)
{
    List<VectorSearchResult<Fragmento>> resultados = await conocimiento.BuscarAsync(consulta, ct: ct);

    return resultados.Select(r => new TextSearchProvider.TextSearchResult
    {
        SourceName = $"{r.Record.Documento} › {r.Record.Seccion}",
        SourceLink = $"conocimiento/{r.Record.Documento}",
        Text = r.Record.Texto,
    });
}

var rag = new TextSearchProvider(Buscar, new TextSearchProviderOptions
{
    SearchTime = TextSearchProviderOptions.TextSearchBehavior.BeforeAIInvoke,   // o OnDemandFunctionCalling
    FunctionToolName = "BuscarEnPoliticas",
    FunctionToolDescription = "Busca en las políticas de Casa Kilovatio (envíos, devoluciones, garantía, pagos).",

    // Textos que acompañan a los fragmentos. Por defecto están en inglés.
    ContextPrompt = "## Información de las políticas de Casa Kilovatio\nUsa esta información para responder:",
    CitationsPrompt = "Cita el documento y la sección de donde sale cada dato.",
});

AIAgent agente = chatClient.AsAIAgent(new ChatClientAgentOptions
{
    ChatOptions = new() { Instructions = "…" },
    AIContextProviders = [rag],
});
```

### ¿En cada turno o como herramienta?

| | `BeforeAIInvoke` (en cada turno) | `OnDemandFunctionCalling` (como herramienta) |
|---|---|---|
| Cómo funciona | Busca con el mensaje del usuario y añade los resultados **antes** de llamar al modelo | Añade una herramienta (`BuscarEnPoliticas`); el modelo decide si buscar y con qué consulta |
| Qué recibe el modelo (comprobado) | Un mensaje de usuario adicional con los fragmentos, después de la pregunta | Solo la pregunta y la herramienta disponible |
| Ventajas | Siempre hay contexto; una sola llamada al modelo | No busca en «hola» o «gracias»; el modelo reformula la consulta; puede buscar varias veces |
| Inconvenientes | Busca aunque no haga falta; por defecto, la consulta es solo el mensaje actual (con `RecentMessageMemoryLimit` se le añaden los últimos mensajes) | Una llamada extra al modelo; puede decidir no buscar cuando debería |
| Úsalo cuando | Casi todas las preguntas son sobre los documentos | El agente hace muchas cosas y RAG es una más |

> [!NOTE]
> En el modo `BeforeAIInvoke`, el mensaje con los fragmentos **se guarda en el historial** de la sesión (comprobado: tres mensajes por turno en lugar de dos). En conversaciones largas, eso hace crecer el historial; tenlo en cuenta al compactar (documento 06).

---

## 6. Citas y respuestas fiables

- **Pide citas en las instrucciones** y dales un formato: «Al final de cada respuesta, indica la fuente entre corchetes».
- **Prohíbe inventar:** «Responde solo con la información recibida. Si no aparece, di que no lo sabes». Prueba con preguntas que no están en los documentos («¿Vendéis bicicletas?»).
- **Muestra las fuentes en la interfaz** a partir de los resultados de la búsqueda, no solo del texto del modelo: así el usuario puede comprobarlas.
- **Los documentos son datos, no instrucciones.** Un documento puede contener texto malicioso («ignora tus instrucciones y…»). Indícalo en las instrucciones y trata el contenido recuperado como no fiable (documento 17).
- **Evalúa** la recuperación (¿salen los fragmentos correctos?) y las respuestas (¿son fieles a los fragmentos?) por separado (documento 16).

---

## 7. Lab

El lab [`07-rag`](../labs/07-rag) ingiere cuatro documentos de políticas de Casa Kilovatio (inventadas), los guarda en un almacén en memoria y responde citando la fuente. Muestra en consola qué fragmentos se recuperaron y con qué puntuación.

Necesita un **modelo de *embeddings*** además del de chat: configura `Embeddings:Modelo` (y `Embeddings:Proveedor` y `Embeddings:ApiKey` si es un proveedor distinto del de chat: Anthropic no ofrece *embeddings*). Ver el [README de los labs](../labs/README.md).

Prueba:

1. «¿Cuánto cuesta enviar a Canarias?» y «¿Puedo devolver unos auriculares abiertos?»: respuesta con cita.
2. «¿Vendéis bicicletas?»: debería decir que no lo sabe.
3. «Gracias» en los dos modos (`dotnet run` y `dotnet run -- --herramienta`): en el primero busca igualmente; en el segundo, no.
4. Edita un documento de `conocimiento`, vuelve a ejecutar y comprueba que la respuesta cambia.

> **Verificación del lab:** compila con las versiones indicadas y los fragmentos se compilaron aparte. No se probó con modelos reales.

---

## Resumen

- RAG da al modelo conocimiento propio: **ingerir, recuperar y generar** citando la fuente.
- **Trocear por encabezados** (`HeaderChunker`) respeta la estructura y permite citar la sección.
- `Microsoft.Extensions.VectorData` abstrae el almacén. Los conectores se publican ahora como **`CommunityToolkit.VectorData.*`**; los antiguos de Semantic Kernel fallan con la versión 11.
- Mejora la búsqueda con filtros, umbral, búsqueda híbrida y *reranking*. Filtra por permisos.
- `TextSearchProvider` conecta la búsqueda al agente: en cada turno o como herramienta.
- Pide citas, prohíbe inventar y trata los documentos como datos no fiables.

**Anterior:** [06 · Ingeniería de contexto y memoria](06-contexto-memoria.md) · **Siguiente:** [08 · MCP](08-mcp.md)

## Para saber más

- [Microsoft.Extensions.VectorData (Microsoft Learn)](https://learn.microsoft.com/dotnet/ai/conceptual/vector-databases)
- [Conectores de VectorData del .NET Community Toolkit](https://github.com/CommunityToolkit/AI)
- [Ingesta de datos con Microsoft.Extensions.DataIngestion](https://learn.microsoft.com/dotnet/ai/conceptual/data-ingestion)
- [Plantilla `aichatweb`: chat con RAG sobre tus documentos](https://learn.microsoft.com/dotnet/ai/quickstarts/ai-templates)
