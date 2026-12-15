namespace Labs.Shared;

/// <summary>
/// Configuración del modelo de <em>embeddings</em> (lab de RAG). Se lee de la sección <c>Embeddings</c>.
/// Los valores que falten (proveedor, clave, endpoint, proyecto, región) se toman de la sección <c>Modelo</c>,
/// así que normalmente basta con indicar <c>Embeddings:Modelo</c>.
/// </summary>
public sealed class OpcionesEmbeddings
{
    public const string Seccion = "Embeddings";

    /// <summary>Proveedor. Si se omite, el mismo que <c>Modelo:Proveedor</c>. Anthropic no genera embeddings.</summary>
    public Proveedor? Proveedor { get; set; }

    /// <summary>Nombre del modelo de embeddings (o del despliegue, en Azure).</summary>
    public string Modelo { get; set; } = "";

    public string? ApiKey { get; set => field = Texto.SinVacios(value); }

    public string? Endpoint { get; set => field = Texto.SinVacios(value); }

    public string? Proyecto { get; set => field = Texto.SinVacios(value); }

    public string? Region { get; set => field = Texto.SinVacios(value); }
}
