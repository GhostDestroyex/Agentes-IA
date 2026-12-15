using A2A;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace Lab12.A2AServidor;

/// <summary>
/// El agente que publicamos: el servicio técnico de Casa Kilovatio. Imagina que lo mantiene otro equipo,
/// con otra tecnología y otro despliegue: los demás agentes solo lo conocen por su tarjeta.
/// </summary>
public static class AgenteGarantia
{
    public const string Nombre = "ServicioTecnicoCasaKilovatio";

    public static AIAgent Crear(IChatClient modelo) => modelo.AsAIAgent(
        name: Nombre,
        description: "Resuelve dudas de garantía y averías de productos de Casa Kilovatio.",
        instructions: """
            Eres el servicio técnico de Casa Kilovatio. Respondes en español y de forma breve.
            Garantía: 3 años en todos los productos desde la entrega. Cubre defectos de fábrica, no golpes ni mal uso.
            Para abrir una reparación hace falta el número de pedido y una descripción de la avería.
            Plazo de reparación o sustitución: 15 días desde que el producto llega al servicio técnico.
            """);

    /// <summary>
    /// La tarjeta del agente (agent card): su nombre, qué sabe hacer y cómo llamarlo.
    /// Se publica en /.well-known/agent-card.json para que otros agentes lo descubran.
    /// </summary>
    public static AgentCard Tarjeta(string url) => new()
    {
        Name = Nombre,
        Description = "Servicio técnico de Casa Kilovatio: garantía, averías y reparaciones.",
        Version = "1.0.0",
        DefaultInputModes = ["text/plain"],
        DefaultOutputModes = ["text/plain"],
        Capabilities = new() { Streaming = true, PushNotifications = false },
        Skills =
        [
            new()
            {
                Id = "garantia",
                Name = "Consultar la garantía",
                Description = "Explica qué cubre la garantía y cuánto dura.",
                Tags = ["garantía", "posventa"],
                Examples = ["¿Mi cafetera de hace dos años sigue en garantía?"],
            },
            new()
            {
                Id = "averias",
                Name = "Diagnosticar una avería",
                Description = "Orienta sobre una avería y explica cómo abrir una reparación.",
                Tags = ["avería", "reparación"],
                Examples = ["El robot aspirador no carga la batería."],
            },
        ],
        // Dos formas de hablar con el agente: JSON-RPC y HTTP+JSON. El cliente elige la que soporte.
        SupportedInterfaces =
        [
            new() { Url = url, ProtocolBinding = ProtocolBindingNames.JsonRpc, ProtocolVersion = "1.0" },
            new() { Url = url, ProtocolBinding = ProtocolBindingNames.HttpJson, ProtocolVersion = "1.0" },
        ],
    };
}
