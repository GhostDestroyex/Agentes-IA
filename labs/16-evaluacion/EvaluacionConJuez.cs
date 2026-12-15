#pragma warning disable AIEVAL001 // Los evaluadores de agentes (intención, adherencia, herramientas) son experimentales.

using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.AI.Evaluation;
using Microsoft.Extensions.AI.Evaluation.Quality;
using Microsoft.Extensions.AI.Evaluation.Reporting;
using Microsoft.Extensions.AI.Evaluation.Reporting.Storage;

namespace Lab16.Evaluacion;

/// <summary>
/// Evaluación de calidad con un modelo juez (Microsoft.Extensions.AI.Evaluation): puntuaciones de 1 a 5 con su
/// razonamiento, guardadas en disco para generar un informe. Las respuestas se guardan en caché: repetir la
/// evaluación sin cambios no vuelve a llamar al modelo.
/// </summary>
public static class EvaluacionConJuez
{
    public static IEvaluator[] Evaluadores() =>
    [
        new RelevanceEvaluator(),
        new CoherenceEvaluator(),
        new IntentResolutionEvaluator(),
        new TaskAdherenceEvaluator(),
        new ToolCallAccuracyEvaluator(),
    ];

    public static async Task EjecutarAsync(
        IChatClient juez,
        Func<IChatClient, AIAgent> crearAgente,
        IList<AITool> herramientas,
        IReadOnlyList<CasoEvaluacion> casos,
        string carpetaResultados,
        CancellationToken ct = default)
    {
        ReportingConfiguration configuracion = DiskBasedReportingConfiguration.Create(
            storageRootPath: carpetaResultados,
            evaluators: Evaluadores(),
            chatConfiguration: new ChatConfiguration(juez),
            enableResponseCaching: true,
            executionName: DateTime.Now.ToString("yyyyMMdd-HHmmss"));

        foreach (CasoEvaluacion caso in casos)
        {
            await using ScenarioRun escenario = await configuracion.CreateScenarioRunAsync($"CasaKilovatio.{caso.Id}", cancellationToken: ct);

            // El agente usa el cliente del escenario, que tiene la caché: así sus respuestas también se reutilizan.
            AIAgent agente = crearAgente(escenario.ChatConfiguration!.ChatClient);
            var pregunta = new ChatMessage(ChatRole.User, caso.Pregunta);
            AgentResponse respuesta = await agente.RunAsync(pregunta, cancellationToken: ct);

            EvaluationResult resultado = await escenario.EvaluateAsync(
                [pregunta],
                new ChatResponse(respuesta.Messages.ToList()),
                additionalContext:
                [
                    new IntentResolutionEvaluatorContext(herramientas),
                    new TaskAdherenceEvaluatorContext(herramientas),
                    new ToolCallAccuracyEvaluatorContext(herramientas),
                ],
                cancellationToken: ct);

            Console.WriteLine($"\n{caso.Id}: {respuesta.Text}");
            foreach (EvaluationMetric metrica in resultado.Metrics.Values)
            {
                string valor = metrica switch
                {
                    NumericMetric n => n.Value?.ToString("0.#") ?? "—",
                    BooleanMetric b => b.Value?.ToString() ?? "—",
                    _ => "—",
                };
                string aviso = metrica.Interpretation?.Failed == true ? "  [FALLA]" : "";
                string error = metrica.ContainsDiagnostics(d => d.Severity == EvaluationDiagnosticSeverity.Error) ? "  (error del juez)" : "";
                Console.WriteLine($"    {metrica.Name,-22} {valor,4}  {metrica.Interpretation?.Rating}{aviso}{error}");
            }
        }
    }
}
