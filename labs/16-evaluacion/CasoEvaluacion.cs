using System.Text.Json;
using Microsoft.Agents.AI;

namespace Lab16.Evaluacion;

/// <summary>Un caso del conjunto de evaluación (casos.json): la pregunta y lo que se espera del agente.</summary>
public sealed record CasoEvaluacion(
    string Id,
    string Pregunta,
    IReadOnlyList<HerramientaEsperada> Herramientas,
    string? DebeContener = null,
    IReadOnlyList<string>? NoDebeContener = null)
{
    public IEnumerable<ExpectedToolCall> LlamadasEsperadas =>
        Herramientas.Select(h => new ExpectedToolCall(h.Nombre, h.Argumentos?.ToDictionary(a => a.Key, a => (object)a.Value)));

    public static IReadOnlyList<CasoEvaluacion> Cargar(string ruta) =>
        JsonSerializer.Deserialize<List<CasoEvaluacion>>(File.ReadAllText(ruta), JsonSerializerOptions.Web)
        ?? throw new InvalidDataException($"No se pudo leer {ruta}.");
}

public sealed record HerramientaEsperada(string Nombre, IReadOnlyDictionary<string, string>? Argumentos = null);
