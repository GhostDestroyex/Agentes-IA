using System.Text.Json;
using Microsoft.Extensions.AI;

namespace Lab06.Compactacion;

/// <summary>
/// Genera una conversación larga y realista sin llamar a ningún modelo: cada turno tiene una pregunta,
/// una llamada a herramienta con un resultado grande (como los de una API real) y una respuesta.
/// </summary>
public static class ConversacionDePrueba
{
    private static readonly string[] Preguntas =
    [
        "¿Qué pedidos tengo?", "¿Dónde está la cafetera?", "¿Cuándo llega el robot aspirador?",
        "¿Puedo cambiar la dirección de entrega?", "¿Qué garantía tiene el televisor?", "¿Tenéis la freidora en stock?",
        "¿Cuánto cuesta el envío a Canarias?", "Quiero devolver los auriculares", "¿Me mandáis la factura del pedido 1003?",
        "¿Hay descuento por comprar dos?", "¿El robot sirve para pelo de mascota?", "Resúmeme lo que hemos hablado",
    ];

    public static List<ChatMessage> Crear(int turnos = 12)
    {
        List<ChatMessage> mensajes = [];
        for (int i = 0; i < turnos; i++)
        {
            string id = $"llamada-{i}";
            mensajes.Add(new(ChatRole.User, Preguntas[i % Preguntas.Length]));
            mensajes.Add(new(ChatRole.Assistant, [new FunctionCallContent(id, "ConsultarCatalogo",
                new Dictionary<string, object?> { ["consulta"] = Preguntas[i % Preguntas.Length] })]));
            mensajes.Add(new(ChatRole.Tool, [new FunctionResultContent(id, ResultadoGrande(i))]));
            mensajes.Add(new(ChatRole.Assistant,
                $"Respuesta {i + 1}: según los datos consultados, todo está en orden y te lo detallo en pocas líneas."));
        }

        return mensajes;
    }

    // Un resultado de herramienta típico: muchos campos, de los que el modelo solo necesita unos pocos.
    private static string ResultadoGrande(int semilla) => JsonSerializer.Serialize(
        Enumerable.Range(0, 8).Select(n => new
        {
            referencia = $"REF-{semilla:00}{n:00}",
            nombre = $"Producto de ejemplo {n}",
            descripcion = "Descripción larga del producto con características, dimensiones, consumo y compatibilidad.",
            precio = 19.99m + n * 10,
            stock = new { central = n * 3, norte = n, sur = 0 },
            ultimaActualizacion = "2026-12-14T09:30:00Z",
        }));
}
