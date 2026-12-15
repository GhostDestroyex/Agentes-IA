using System.Text.Json;
using Microsoft.Agents.AI;

namespace Lab05.Sesiones;

/// <summary>
/// Guarda cada sesión en un fichero JSON, uno por cliente. Sirve para el lab; en producción usarías
/// una base de datos o una caché distribuida (Redis, Cosmos DB, SQL…), con caducidad y cifrado.
/// </summary>
public sealed class AlmacenSesiones(string carpeta)
{
    private string Ruta(string cliente)
    {
        // El identificador viene de la autenticación, pero se valida igualmente antes de usarlo como nombre de fichero.
        if (cliente.Any(c => !char.IsLetterOrDigit(c) && c != '-'))
        {
            throw new ArgumentException("Identificador de cliente no válido.", nameof(cliente));
        }

        return Path.Combine(carpeta, $"{cliente}.json");
    }

    /// <summary>Recupera la sesión del cliente, o crea una nueva si no tiene.</summary>
    public async Task<AgentSession> ObtenerAsync(AIAgent agente, string cliente)
    {
        string ruta = Ruta(cliente);
        if (!File.Exists(ruta))
        {
            return await agente.CreateSessionAsync();
        }

        // Solo un agente del mismo tipo y con la misma configuración puede restaurar la sesión.
        using JsonDocument json = JsonDocument.Parse(await File.ReadAllTextAsync(ruta));
        return await agente.DeserializeSessionAsync(json.RootElement);
    }

    public async Task GuardarAsync(AIAgent agente, string cliente, AgentSession sesion)
    {
        Directory.CreateDirectory(carpeta);
        JsonElement estado = await agente.SerializeSessionAsync(sesion);
        await File.WriteAllTextAsync(Ruta(cliente), estado.GetRawText());
    }

    public void Borrar(string cliente) => File.Delete(Ruta(cliente));
}
