using System.Collections.Concurrent;
using System.Diagnostics;
using OpenTelemetry;

namespace Lab15.Observabilidad;

/// <summary>
/// Procesador de OpenTelemetry que, al terminar cada traza, la imprime como un árbol con la duración,
/// los tokens y el coste de cada paso. Solo sirve para ver la telemetría en la consola del lab.
/// </summary>
public sealed class ResumenTrazas : BaseProcessor<Activity>
{
    private readonly ConcurrentDictionary<ActivityTraceId, ConcurrentBag<Activity>> _trazas = new();

    public override void OnEnd(Activity actividad)
    {
        _trazas.GetOrAdd(actividad.TraceId, _ => []).Add(actividad);
        if (actividad.Parent is not null || !_trazas.TryRemove(actividad.TraceId, out ConcurrentBag<Activity>? tramos))
        {
            return;
        }

        Console.ForegroundColor = ConsoleColor.DarkCyan;
        Console.WriteLine($"── traza {actividad.TraceId.ToHexString()[..8]}… ──");
        Imprimir(actividad, tramos.ToList(), 0);
        Console.ResetColor();
    }

    private static void Imprimir(Activity tramo, List<Activity> todos, int nivel)
    {
        string nombre = tramo.DisplayName.Split('(')[0].Trim();
        string tokens = tramo.GetTagItem("gen_ai.usage.input_tokens") is { } entrada
            ? $"  tokens {entrada}→{tramo.GetTagItem("gen_ai.usage.output_tokens")}" : "";
        string coste = tramo.GetTagItem("casakilovatio.coste_eur") is double c && c > 0 ? $"  {c:0.000000} €" : "";
        string error = tramo.Status == ActivityStatusCode.Error ? "  [ERROR]" : "";
        Console.WriteLine($"{new string(' ', nivel * 2)}{nombre,-40}{tramo.Duration.TotalMilliseconds,8:0} ms{tokens}{coste}{error}");

        foreach (Activity hijo in todos.Where(a => a.ParentSpanId == tramo.SpanId).OrderBy(a => a.StartTimeUtc))
        {
            Imprimir(hijo, todos, nivel + 1);
        }
    }
}
