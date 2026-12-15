using System.Text.Json;

namespace Lab06.Memoria;

/// <summary>Un hecho que el asistente recuerda de un cliente, con la fecha en que lo aprendió.</summary>
public sealed record Recuerdo(string Texto, DateTimeOffset Fecha);

/// <summary>
/// Memoria a largo plazo: un fichero JSON por cliente. En producción sería una base de datos,
/// con cifrado, caducidad y un proceso para atender las solicitudes de borrado.
/// </summary>
public sealed class AlmacenRecuerdos(string carpeta)
{
    private string Ruta(string cliente)
    {
        // Se valida el identificador antes de usarlo como nombre de fichero (evita rutas como «../otro»).
        if (cliente.Any(c => !char.IsLetterOrDigit(c) && c != '-'))
        {
            throw new ArgumentException("Identificador de cliente no válido.", nameof(cliente));
        }

        return Path.Combine(carpeta, $"{cliente}.json");
    }

    public async Task<List<Recuerdo>> LeerAsync(string cliente, CancellationToken ct = default) =>
        File.Exists(Ruta(cliente))
            ? JsonSerializer.Deserialize<List<Recuerdo>>(await File.ReadAllTextAsync(Ruta(cliente), ct)) ?? []
            : [];

    public async Task AnadirAsync(string cliente, IEnumerable<string> nuevos, CancellationToken ct = default)
    {
        List<Recuerdo> recuerdos = await LeerAsync(cliente, ct);
        recuerdos.AddRange(nuevos
            .Where(n => !recuerdos.Any(r => r.Texto.Equals(n, StringComparison.OrdinalIgnoreCase)))
            .Select(n => new Recuerdo(n, DateTimeOffset.Now)));

        // Límite sencillo: se conservan los 20 más recientes para que la memoria no crezca sin fin.
        recuerdos = recuerdos.OrderByDescending(r => r.Fecha).Take(20).ToList();

        Directory.CreateDirectory(carpeta);
        await File.WriteAllTextAsync(Ruta(cliente), JsonSerializer.Serialize(recuerdos), ct);
    }

    /// <summary>Derecho al olvido: borra todo lo que se recuerda del cliente.</summary>
    public void Olvidar(string cliente) => File.Delete(Ruta(cliente));
}
