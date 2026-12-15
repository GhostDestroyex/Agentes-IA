namespace Labs.Shared;

internal static class Texto
{
    /// <summary>
    /// Convierte una cadena vacía o en blanco en <c>null</c>. Así, un valor vacío de la plantilla de configuración
    /// (por ejemplo <c>"Endpoint": ""</c>) se trata igual que si no estuviera.
    /// </summary>
    public static string? SinVacios(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor;
}
