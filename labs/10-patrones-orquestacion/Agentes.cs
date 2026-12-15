using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace Lab10.PatronesOrquestacion;

/// <summary>Los agentes de Casa Kilovatio que usan los patrones. Todos comparten el mismo modelo.</summary>
public sealed class Agentes(IChatClient modelo)
{
    private const string Comun = "Trabajas en Casa Kilovatio, una tienda online de hogar y electrónica. Responde en español y de forma breve.";

    public AIAgent Redactor { get; } = modelo.AsAIAgent(
        name: "redactor",
        description: "Redacta respuestas para los clientes.",
        instructions: $"{Comun} Redactas la respuesta al cliente. Si recibes comentarios de un revisor, reescribe la respuesta aplicándolos.");

    public AIAgent Revisor { get; } = modelo.AsAIAgent(
        name: "revisor",
        description: "Revisa el tono y que no se prometa nada fuera de la política.",
        instructions: $"""
            {Comun} Revisas la última respuesta del redactor: tono amable, sin prometer nada que no diga la política.
            Si está bien, responde solo APROBADO. Si no, da como máximo tres comentarios concretos.
            """);

    public AIAgent Envios { get; } = modelo.AsAIAgent(
        name: "envios",
        description: "Especialista en envíos, plazos de entrega y seguimiento.",
        instructions: $"{Comun} Eres especialista en envíos: península 24-48 h, Baleares 3-5 días, Canarias 5-8 días. Contesta solo la parte de envíos.");

    public AIAgent Devoluciones { get; } = modelo.AsAIAgent(
        name: "devoluciones",
        description: "Especialista en devoluciones y reembolsos.",
        instructions: $"{Comun} Eres especialista en devoluciones: 30 días desde la entrega, reembolso en 3-5 días laborables. Contesta solo la parte de devoluciones.");

    public AIAgent Garantia { get; } = modelo.AsAIAgent(
        name: "garantia",
        description: "Especialista en garantía y averías.",
        instructions: $"{Comun} Eres especialista en garantía: 3 años en todos los productos; reparación o sustitución en 15 días. Contesta solo la parte de garantía.");

    public AIAgent Recepcion { get; } = modelo.AsAIAgent(
        name: "recepcion",
        description: "Recibe al cliente y lo deriva al especialista adecuado.",
        instructions: $"{Comun} Saludas al cliente y, en cuanto sepas qué necesita, lo derivas al especialista. No respondas tú las preguntas de envíos, devoluciones o garantía.");

    public AIAgent Coordinador { get; } = modelo.AsAIAgent(
        name: "coordinador",
        instructions: $"{Comun} Coordinas a un equipo de especialistas para resolver casos complejos.");
}
