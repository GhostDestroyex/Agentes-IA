namespace Labs.Shared;

/// <summary>Proveedores de modelos que admiten los labs.</summary>
public enum Proveedor
{
    /// <summary>OpenAI o cualquier servicio compatible con su API (GitHub Models, Foundry Local…), indicando <see cref="OpcionesModelo.Endpoint"/>.</summary>
    OpenAI,

    /// <summary>Azure OpenAI / Microsoft Foundry mediante su endpoint compatible con OpenAI (/openai/v1/).</summary>
    AzureOpenAI,

    /// <summary>Anthropic (modelos Claude) con el SDK oficial de C#.</summary>
    Anthropic,

    /// <summary>Google Gemini con clave de API (Gemini Developer API).</summary>
    Gemini,

    /// <summary>Google Vertex AI con las credenciales de Google Cloud del equipo (Application Default Credentials).</summary>
    VertexAI,

    /// <summary>Modelo local servido por Ollama.</summary>
    Ollama,
}

/// <summary>
/// Configuración del modelo que usan los labs. Se lee de la sección <c>Modelo</c>
/// (user-secrets o variables de entorno <c>Modelo__Proveedor</c>, <c>Modelo__Modelo</c>…).
/// </summary>
public sealed class OpcionesModelo
{
    public const string Seccion = "Modelo";

    /// <summary>Proveedor que se va a usar.</summary>
    public Proveedor Proveedor { get; set; } = Proveedor.OpenAI;

    /// <summary>Nombre o identificador del modelo (o del despliegue, en Azure).</summary>
    public string Modelo { get; set; } = "";

    /// <summary>Clave de API. En Azure, si se deja vacía se usa Microsoft Entra ID.</summary>
    public string? ApiKey { get; set => field = Texto.SinVacios(value); }

    /// <summary>
    /// Dirección del servicio. Obligatoria en Azure OpenAI; opcional en OpenAI (para servicios compatibles)
    /// y en Ollama (por defecto, http://localhost:11434).
    /// </summary>
    public string? Endpoint { get; set => field = Texto.SinVacios(value); }

    /// <summary>Proyecto de Google Cloud (solo Vertex AI).</summary>
    public string? Proyecto { get; set => field = Texto.SinVacios(value); }

    /// <summary>Región de Google Cloud (solo Vertex AI). Por defecto, "global".</summary>
    public string? Region { get; set => field = Texto.SinVacios(value); }

    /// <summary>
    /// En OpenAI y Azure OpenAI, usar la API Responses en lugar de Chat Completions.
    /// Es necesaria para las herramientas alojadas (búsqueda web, intérprete de código…).
    /// Los servicios "compatibles con OpenAI" normalmente solo implementan Chat Completions.
    /// </summary>
    public bool UsarApiResponses { get; set; }

    /// <summary>Máximo de tokens de salida por respuesta (Anthropic lo exige).</summary>
    public int MaxTokensSalida { get; set; } = 2048;
}
