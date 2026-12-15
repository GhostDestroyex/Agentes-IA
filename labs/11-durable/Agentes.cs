using Microsoft.Agents.AI;
using Microsoft.Agents.AI.DurableTask;
using Microsoft.DurableTask;
using Microsoft.Extensions.AI;

namespace Lab11.Durable;

/// <summary>Registro de los agentes y las tareas duraderas. Separado del programa para poder reutilizarlo, por ejemplo en pruebas.</summary>
public static class Agentes
{
    public const string Inspector = "inspector";
    public const string Atencion = "atencion";

    /// <summary>Agentes duraderos: cada sesión se guarda en el backend (como una entidad) y sobrevive a reinicios.</summary>
    public static void Registrar(DurableAgentsOptions opciones, IChatClient modelo)
    {
        opciones.AddAIAgent(modelo.AsAIAgent(
            name: Inspector,
            instructions: """
                Eres el inspector de devoluciones de Casa Kilovatio. A partir de la nota del almacén decides si el
                producto puede devolverse: debe estar completo y sin daños causados por el cliente. Los defectos de
                fábrica sí se aceptan. Responde en español.
                """));

        // Un agente de atención con sesiones duraderas: la conversación vive en el backend, no en memoria.
        // TTL: si la sesión no se usa en 30 días, se borra (derecho al olvido y menos almacenamiento).
        opciones.AddAIAgent(
            modelo.AsAIAgent(name: Atencion, instructions: "Eres el asistente de Casa Kilovatio. Responde en español y de forma breve."),
            timeToLive: TimeSpan.FromDays(30));
    }

    /// <summary>Orquestaciones y actividades.</summary>
    public static void RegistrarTareas(DurableTaskRegistry registro)
    {
        registro.AddOrchestrator<ProcesoDevolucion>();
        registro.AddActivity<Reembolsar>();
    }
}
