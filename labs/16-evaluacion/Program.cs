// Lab 16 · Evaluación
// Evalúa el asistente con un conjunto de casos (casos.json) de dos formas:
//   1. Comprobaciones deterministas (Agent Framework): herramientas y argumentos esperados, contenido de la respuesta.
//   2. Con --juez: calidad puntuada por un modelo juez (Microsoft.Extensions.AI.Evaluation), con informe.
// Ejecuta:  dotnet run                 con el modelo configurado
//           dotnet run -- --simulado   comprobaciones con un modelo simulado (sin coste)
//           dotnet run -- --juez       además, evaluación con juez (usa el modelo configurado como juez)
// Devuelve el código de salida 1 si falla alguna comprobación: así puede usarse en CI.

using Lab16.Evaluacion;
using Labs.Shared;
using Labs.Shared.Tienda;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

bool simulado = args.Contains("--simulado"), conJuez = args.Contains("--juez");
IReadOnlyList<CasoEvaluacion> casos = CasoEvaluacion.Cargar(Path.Combine(AppContext.BaseDirectory, "casos.json"));
IList<AITool> herramientas = AgenteTienda.Herramientas(new RepositorioPedidos(), "cliente-42");
IChatClient modelo = simulado ? new ModeloSimuladoTienda() : ConfiguracionLabs.CrearChatClient(args);

Console.WriteLine("── 1. Comprobaciones deterministas ──");
AgentEvaluationResults resultados = await EvaluacionLocal.EjecutarAsync(AgenteTienda.Crear(modelo, herramientas), casos);
EvaluacionLocal.Imprimir(resultados, casos);

if (conJuez)
{
    if (simulado)
    {
        Console.WriteLine("\nLa evaluación con juez necesita un modelo real: quita --simulado.");
    }
    else
    {
        // En un proyecto real, usa como juez un modelo distinto (y normalmente más capaz) que el del agente.
        string carpeta = Path.Combine(AppContext.BaseDirectory, "evaluaciones");
        Console.WriteLine("\n── 2. Evaluación con juez ──");
        await EvaluacionConJuez.EjecutarAsync(modelo, m => AgenteTienda.Crear(m, herramientas), herramientas, casos, carpeta);
        Console.WriteLine($"""

            Resultados guardados en {carpeta}
            Informe HTML (herramienta de .NET, se instala una vez):
              dotnet tool install --global Microsoft.Extensions.AI.Evaluation.Console
              dotnet aieval report --path "{carpeta}" --output informe.html
            """);
    }
}

return resultados.AllPassed ? 0 : 1;
