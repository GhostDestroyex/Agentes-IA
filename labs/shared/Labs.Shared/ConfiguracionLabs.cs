using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;

namespace Labs.Shared;

/// <summary>Carga la configuración común de los labs.</summary>
public static class ConfiguracionLabs
{
    /// <summary>
    /// Identificador de user-secrets compartido por todos los labs:
    /// configuras el modelo una vez y sirve para todos.
    /// </summary>
    public const string UserSecretsId = "agentes-ia-dotnet-labs";

    /// <summary>
    /// Lee la configuración de user-secrets, variables de entorno y línea de comandos
    /// (cada origen tiene prioridad sobre el anterior). Nunca de ficheros del repositorio.
    /// En la línea de comandos solo se leen valores con la forma <c>--Clave=valor</c>: las opciones sin valor de los
    /// labs (por ejemplo <c>--simulado</c>) se ignoran, porque el proveedor de línea de comandos tomaría el argumento
    /// siguiente como su valor.
    /// </summary>
    public static IConfiguration Cargar(string[]? args = null) =>
        new ConfigurationBuilder()
            .AddUserSecrets(UserSecretsId)
            .AddEnvironmentVariables()
            .AddCommandLine((args ?? []).Where(a => a.Contains('=')).ToArray())
            .Build();

    /// <summary>Lee la sección <c>Modelo</c>.</summary>
    public static OpcionesModelo LeerOpcionesModelo(IConfiguration configuracion) =>
        configuracion.GetSection(OpcionesModelo.Seccion).Get<OpcionesModelo>() ?? new OpcionesModelo();

    /// <summary>Atajo: carga la configuración y crea el <see cref="IChatClient"/> del proveedor configurado.</summary>
    public static IChatClient CrearChatClient(string[]? args = null, Action<OpcionesModelo>? ajustar = null)
    {
        OpcionesModelo opciones = LeerOpcionesModelo(Cargar(args));
        ajustar?.Invoke(opciones);
        return FabricaChatClient.Crear(opciones);
    }

    /// <summary>Atajo: crea el generador de embeddings configurado en la sección <c>Embeddings</c>.</summary>
    public static IEmbeddingGenerator<string, Embedding<float>> CrearGeneradorEmbeddings(string[]? args = null)
    {
        IConfiguration configuracion = Cargar(args);
        OpcionesEmbeddings embeddings =
            configuracion.GetSection(OpcionesEmbeddings.Seccion).Get<OpcionesEmbeddings>() ?? new OpcionesEmbeddings();
        return FabricaEmbeddings.Crear(embeddings, LeerOpcionesModelo(configuracion));
    }
}
