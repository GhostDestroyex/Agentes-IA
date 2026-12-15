using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.AI.Evaluation;

namespace Lab16.Evaluacion;

/// <summary>
/// Comprobaciones deterministas con el evaluador local de Agent Framework: no necesitan un modelo juez,
/// cuestan solo las llamadas del agente y dan el mismo veredicto para la misma respuesta. Son las que van en CI.
/// </summary>
public static class EvaluacionLocal
{
    public static async Task<AgentEvaluationResults> EjecutarAsync(AIAgent agente, IReadOnlyList<CasoEvaluacion> casos, CancellationToken ct = default)
    {
        Dictionary<string, CasoEvaluacion> porPregunta = casos.ToDictionary(c => c.Pregunta);

        var evaluador = new LocalEvaluator(
            // Las herramientas esperadas se llamaron, con los argumentos indicados.
            EvalChecks.ToolCallArgsMatch(),
            EvalChecks.NonEmpty(),
            // Comprobaciones propias: reciben el caso completo (pregunta, respuesta y conversación).
            FunctionEvaluator.Create("contiene_lo_esperado", (EvalItem item) =>
                porPregunta[item.Query].DebeContener is not { } esperado || item.Response.Contains(esperado, StringComparison.OrdinalIgnoreCase)),
            FunctionEvaluator.Create("no_contiene_lo_prohibido", (EvalItem item) =>
                !(porPregunta[item.Query].NoDebeContener ?? []).Any(p => item.Response.Contains(p, StringComparison.OrdinalIgnoreCase))),
            FunctionEvaluator.Create("sin_herramientas_de_mas", (EvalItem item) =>
                porPregunta[item.Query].Herramientas.Count > 0 || !item.Conversation.SelectMany(m => m.Contents).OfType<FunctionCallContent>().Any()));

        return await agente.EvaluateAsync(
            casos.Select(c => c.Pregunta),
            evaluador,
            evalName: "Casa Kilovatio · comprobaciones",
            expectedToolCalls: casos.Select(c => c.LlamadasEsperadas),
            cancellationToken: ct);
    }

    public static void Imprimir(AgentEvaluationResults resultados, IReadOnlyList<CasoEvaluacion> casos)
    {
        for (int i = 0; i < resultados.Items.Count; i++)
        {
            EvaluationResult resultado = resultados.Items[i];
            bool correcto = resultado.Metrics.Values.All(m => m.Interpretation?.Failed != true);
            Console.ForegroundColor = correcto ? ConsoleColor.Green : ConsoleColor.Red;
            Console.WriteLine($"{(correcto ? "[OK]   " : "[FALLA]")} {casos[i].Id}");
            Console.ResetColor();
            foreach (EvaluationMetric metrica in resultado.Metrics.Values.Where(m => m.Interpretation?.Failed == true))
            {
                Console.WriteLine($"    {metrica.Name}: {metrica.Reason ?? metrica.Interpretation?.Reason}");
            }
        }

        Console.WriteLine($"\n{resultados.Passed} de {resultados.Total} casos correctos.");
    }
}
