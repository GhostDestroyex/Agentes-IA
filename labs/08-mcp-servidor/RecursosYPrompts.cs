using System.ComponentModel;
using ModelContextProtocol.Server;

namespace Lab08.McpServidor;

/// <summary>Recursos: datos que el cliente puede leer (y decidir si los pasa al modelo).</summary>
[McpServerResourceType]
public sealed class RecursosPoliticas
{
    [McpServerResource(UriTemplate = "politicas://devoluciones", Name = "Política de devoluciones", MimeType = "text/markdown")]
    [Description("Resumen de la política de devoluciones de Casa Kilovatio.")]
    public static string Devoluciones() =>
        "# Devoluciones\n30 días naturales desde la entrega. Recogida gratuita en la península. " +
        "Reembolso en 3-5 días laborables desde que el producto llega al almacén.";
}

/// <summary>Prompts: plantillas que el usuario elige en su cliente (por ejemplo, como comando).</summary>
[McpServerPromptType]
public sealed class PromptsAtencion
{
    [McpServerPrompt(Name = "reclamacion"), Description("Prepara una reclamación sobre un pedido.")]
    public static string Reclamacion([Description("Número del pedido")] string numeroPedido) =>
        $"Quiero presentar una reclamación sobre el pedido {numeroPedido}. " +
        "Consulta su estado y explícame qué opciones tengo según la política de devoluciones.";
}
