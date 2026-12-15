using Microsoft.Extensions.AI;

namespace Labs.Shared;

/// <summary>Utilidades de consola compartidas por los labs.</summary>
public static class Consola
{
    /// <summary>Devuelve las peticiones de aprobación pendientes que hay en una lista de mensajes.</summary>
    public static List<ToolApprovalRequestContent> AprobacionesPendientes(IEnumerable<ChatMessage> mensajes) =>
        mensajes.SelectMany(m => m.Contents).OfType<ToolApprovalRequestContent>().ToList();

    /// <summary>
    /// Pregunta a la persona, en la consola, si aprueba cada herramienta, y devuelve un mensaje
    /// con sus decisiones para enviarlo de vuelta al agente o al modelo.
    /// </summary>
    public static ChatMessage PreguntarAprobaciones(IEnumerable<ToolApprovalRequestContent> solicitudes)
    {
        List<AIContent> decisiones = [];
        foreach (ToolApprovalRequestContent solicitud in solicitudes)
        {
            // Se muestra la llamada real (nombre y argumentos), no un resumen escrito por el modelo.
            string descripcion = solicitud.ToolCall is FunctionCallContent llamada
                ? $"{llamada.Name}({string.Join(", ", llamada.Arguments?.Select(a => $"{a.Key}={a.Value}") ?? [])})"
                : solicitud.ToolCall.ToString() ?? "una herramienta";

            Console.Write($"⚠ El asistente quiere ejecutar {descripcion}. ¿Lo apruebas? (s/n): ");
            bool aprobado = Console.ReadLine()?.Trim().Equals("s", StringComparison.OrdinalIgnoreCase) == true;
            decisiones.Add(solicitud.CreateResponse(aprobado, aprobado ? null : "La persona no lo ha aprobado."));
        }

        return new ChatMessage(ChatRole.User, decisiones);
    }
}
