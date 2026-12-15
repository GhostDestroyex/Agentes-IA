using Microsoft.Extensions.AI;
using Microsoft.Extensions.DataIngestion;
using Microsoft.Extensions.VectorData;
using Microsoft.ML.Tokenizers;
using CommunityToolkit.VectorData.InMemory;

namespace Lab07.Rag;

/// <summary>Ingesta de documentos Markdown y búsqueda semántica sobre ellos.</summary>
public sealed class BaseConocimiento
{
    private readonly VectorStoreCollection<string, Fragmento> _coleccion;

    private BaseConocimiento(VectorStoreCollection<string, Fragmento> coleccion) => _coleccion = coleccion;

    public static async Task<BaseConocimiento> CrearAsync(
        IEmbeddingGenerator<string, Embedding<float>> generador, CancellationToken ct = default)
    {
        // El número de dimensiones depende del modelo: se averigua generando un vector de prueba.
        int dimensiones = (await generador.GenerateVectorAsync("prueba", cancellationToken: ct)).Length;

        var definicion = new VectorStoreCollectionDefinition
        {
            Properties =
            [
                new VectorStoreKeyProperty(nameof(Fragmento.Id), typeof(string)),
                new VectorStoreDataProperty(nameof(Fragmento.Documento), typeof(string)) { IsIndexed = true },
                new VectorStoreDataProperty(nameof(Fragmento.Seccion), typeof(string)),
                new VectorStoreDataProperty(nameof(Fragmento.Texto), typeof(string)),
                new VectorStoreVectorProperty(nameof(Fragmento.TextoVectorizado), typeof(string), dimensiones)
                {
                    DistanceFunction = DistanceFunction.CosineSimilarity,
                },
            ],
        };

        // Almacén en memoria: perfecto para aprender. En producción, cambia solo esta línea por el conector
        // de Azure AI Search, Qdrant, PostgreSQL (pgvector), SQL Server, Cosmos DB…
        var almacen = new InMemoryVectorStore(new InMemoryVectorStoreOptions { EmbeddingGenerator = generador });
        VectorStoreCollection<string, Fragmento> coleccion = almacen.GetCollection<string, Fragmento>("conocimiento", definicion);
        await coleccion.EnsureCollectionExistsAsync(ct);
        return new BaseConocimiento(coleccion);
    }

    /// <summary>Lee los documentos, los trocea por secciones y guarda cada fragmento con su vector.</summary>
    public async Task<int> IngerirAsync(string carpeta, CancellationToken ct = default)
    {
        var lector = new MarkdownReader();

        // Un fragmento por encabezado: respeta la estructura del documento y permite citar la sección exacta.
        // El tokenizador limita el tamaño: una sección muy larga se divide en varios fragmentos.
        var troceador = new HeaderChunker(new IngestionChunkerOptions(TiktokenTokenizer.CreateForEncoding("o200k_base"))
        {
            MaxTokensPerChunk = 300,
        });

        int total = 0;
        foreach (string fichero in Directory.EnumerateFiles(carpeta, "*.md"))
        {
            string nombre = Path.GetFileName(fichero);
            IngestionDocument documento = await lector.ReadAsync(new FileInfo(fichero), identifier: nombre, cancellationToken: ct);

            List<Fragmento> fragmentos = [];
            await foreach (IngestionChunk<string> trozo in troceador.ProcessAsync(documento, ct))
            {
                fragmentos.Add(new Fragmento
                {
                    Id = $"{nombre}#{fragmentos.Count}",   // clave estable: volver a ingerir sustituye en lugar de duplicar
                    Documento = nombre,
                    Seccion = RutaLegible(trozo.Context),
                    Texto = trozo.Content,
                    TextoVectorizado = trozo.Content,   // el contenido ya incluye los encabezados, que también aportan significado
                });
            }

            await _coleccion.UpsertAsync(fragmentos, ct);
            total += fragmentos.Count;
        }

        return total;
    }

    /// <summary>Devuelve los fragmentos más parecidos a la consulta, con su puntuación.</summary>
    public async Task<List<VectorSearchResult<Fragmento>>> BuscarAsync(
        string consulta, int maximo = 3, double puntuacionMinima = 0.3, CancellationToken ct = default)
    {
        List<VectorSearchResult<Fragmento>> resultados = [];
        await foreach (VectorSearchResult<Fragmento> r in _coleccion.SearchAsync(consulta, top: maximo, cancellationToken: ct))
        {
            // Un umbral evita meter en el contexto fragmentos que no tienen nada que ver.
            if (r.Score >= puntuacionMinima)
            {
                resultados.Add(r);
            }
        }

        return resultados;
    }

    // "# Envíos ## Coste del envío" → "Envíos › Coste del envío"
    private static string RutaLegible(string? contexto) =>
        string.Join(" › ", (contexto ?? "").Split('#', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
}
