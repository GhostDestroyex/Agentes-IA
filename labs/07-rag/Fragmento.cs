namespace Lab07.Rag;

/// <summary>
/// Un fragmento de la base de conocimiento tal como se guarda en el almacén vectorial.
/// El esquema (clave, datos y vector) se define en <see cref="BaseConocimiento"/>, porque el número
/// de dimensiones del vector depende del modelo de embeddings configurado.
/// </summary>
public sealed class Fragmento
{
    public string Id { get; set; } = "";

    /// <summary>Fichero de origen, para citar la fuente.</summary>
    public string Documento { get; set; } = "";

    /// <summary>Sección del documento (ruta de encabezados), para citar con precisión.</summary>
    public string Seccion { get; set; } = "";

    public string Texto { get; set; } = "";

    /// <summary>
    /// Texto del que se calcula el vector. Al ser de tipo <see cref="string"/>, el almacén genera el embedding
    /// automáticamente con el generador configurado, al guardar y al buscar.
    /// </summary>
    public string TextoVectorizado { get; set; } = "";
}
