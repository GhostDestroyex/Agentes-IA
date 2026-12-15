namespace Lab00.Lanzador;

/// <summary>Lo que necesita un lab, además del SDK de .NET, para ejecutarse.</summary>
public enum Requisito
{
    Ninguno,

    /// <summary>Un modelo de <em>embeddings</em> (sección <c>Embeddings</c>), además del de chat.</summary>
    Embeddings,

    /// <summary>Un proveedor con herramientas alojadas; el lab está pensado para OpenAI o Azure OpenAI con la API Responses.</summary>
    ProveedorResponses,

    /// <summary>El emulador de Durable Task Scheduler en Docker (puerto 8080).</summary>
    EmuladorDurable,
}

/// <summary>Un servidor que debe estar escuchando antes de ejecutar un cliente.</summary>
public sealed record ServidorPrevio(string Carpeta, int Puerto);

/// <summary>Una forma de ejecutar un lab: las opciones que se le pasan y si necesita un modelo configurado.</summary>
public sealed record Variante(string Nombre, string[] Argumentos, bool NecesitaModelo = true, ServidorPrevio? Servidor = null);

/// <summary>Un lab de la guía: su carpeta, el documento que acompaña y sus variantes.</summary>
public sealed record Lab(
    string Carpeta,
    string Documento,
    string Titulo,
    Variante[] Variantes,
    Requisito Requisito = Requisito.Ninguno,
    string? Url = null)
{
    /// <summary>El bloque de la guía al que pertenece el documento.</summary>
    public string Bloque => int.Parse(Documento) switch
    {
        <= 4 => "A · Fundamentos",
        <= 9 => "B · Construir agentes con Microsoft Agent Framework",
        <= 13 => "C · Sistemas multiagente e integración",
        _ => "D · Llevarlo a producción",
    };
}

/// <summary>
/// Los labs de la guía, con las mismas opciones que documenta cada uno en su Program.cs y en labs/README.md.
/// Al añadir un lab, añádelo aquí también.
/// </summary>
public static class Catalogo
{
    private static readonly Variante ConTuModelo = new("Con tu modelo", []);
    private static readonly Variante Simulado = new("Simulado, sin modelo ni coste (--simulado)", ["--simulado"], NecesitaModelo: false);

    public static IReadOnlyList<Lab> Labs { get; } =
    [
        new("03-proveedores", "03", "El mismo código con cualquier proveedor", [ConTuModelo]),
        new("03-middleware", "03", "Pipeline de IChatClient: caché, middleware, trazas y registro", [ConTuModelo]),
        new("04-herramientas-aprobacion", "04", "Herramientas propias y aprobación humana", [ConTuModelo]),
        new("04-herramientas-alojadas", "04", "Búsqueda web e intérprete de código del proveedor", [ConTuModelo], Requisito.ProveedorResponses),

        new("05-sesiones", "05", "Primer agente y sesiones que se retoman al reiniciar",
        [
            new("Como cliente-42", []),
            new("Como otro cliente (--cliente=cliente-77)", ["--cliente=cliente-77"]),
        ]),
        new("06-compactacion", "06", "Estrategias de compactación medidas en tokens",
        [
            new("Comparar las estrategias (sin modelo)", [], NecesitaModelo: false),
            new("Comparar, incluido el resumen con el modelo (--resumen)", ["--resumen"]),
            new("Un agente que compacta mientras conversas (--chat)", ["--chat"]),
        ]),
        new("06-memoria", "06", "Memoria a largo plazo y derecho al olvido", [ConTuModelo]),
        new("07-rag", "07", "Ingesta, búsqueda vectorial y respuestas con fuentes",
        [
            new("Busca antes de cada respuesta", []),
            new("El modelo decide cuándo buscar (--herramienta)", ["--herramienta"]),
        ], Requisito.Embeddings),
        new("08-mcp-servidor", "08", "Servidor MCP de pedidos por HTTP",
            [new("Servidor HTTP", [], NecesitaModelo: false)], Url: "http://localhost:5100/mcp"),
        new("08-mcp-cliente", "08", "Un agente que usa las herramientas del servidor MCP",
        [
            new("Por HTTP (el lanzador arranca también el servidor)", [], Servidor: new("08-mcp-servidor", 5100)),
            new("Por stdio (el cliente arranca el servidor como proceso hijo)", ["--stdio"]),
        ]),
        new("09-harness-skills", "09", "Agent Harness con skills y aprobaciones",
        [
            ConTuModelo,
            new("Con shell en una carpeta de trabajo (--shell)", ["--shell"]),
        ]),

        new("10-workflow-grafo", "10", "Workflow de devoluciones con aprobación y checkpoints",
        [
            new("Tres devoluciones; la tercera se aprueba en la consola", [], NecesitaModelo: false),
            new("Pausar en la aprobación y guardar el checkpoint (--pausar)", ["--pausar"], NecesitaModelo: false),
            new("Reanudar dev-1005 en otro proceso (--reanudar=dev-1005)", ["--reanudar=dev-1005"], NecesitaModelo: false),
            new("Ver el grafo en Mermaid (--diagrama)", ["--diagrama"], NecesitaModelo: false),
        ]),
        new("10-patrones-orquestacion", "10", "Los cinco patrones multiagente",
        [
            new("Secuencial", ["--patron=secuencial"]),
            new("Concurrente", ["--patron=concurrente"]),
            new("Handoff", ["--patron=handoff"]),
            new("Chat en grupo", ["--patron=grupo"]),
            new("Magentic (necesita un modelo capaz)", ["--patron=magentic"]),
        ]),
        new("11-durable", "11", "Devolución duradera que sobrevive a reinicios", [ConTuModelo], Requisito.EmuladorDurable),
        new("12-a2a-servidor", "12", "Publicar un agente por A2A", [ConTuModelo], Url: "http://localhost:5300"),
        new("12-a2a-cliente", "12", "Descubrir y usar el agente A2A desde otro proceso",
            [new("Contra el servidor del lab (el lanzador lo arranca también)", [], Servidor: new("12-a2a-servidor", 5300))]),
        new("13-agui-blazor", "13", "Chat en Blazor con AG-UI y confirmaciones", [ConTuModelo], Url: "http://localhost:5400"),

        new("15-observabilidad", "15", "Trazas, métricas y registros con OpenTelemetry",
        [
            Simulado,
            new("Simulado y enviado al panel de Aspire (--simulado --otlp)", ["--simulado", "--otlp"], NecesitaModelo: false),
            ConTuModelo,
        ]),
        new("16-evaluacion", "16", "Evaluación con un conjunto de casos",
        [
            Simulado,
            ConTuModelo,
            new("Con tu modelo y evaluadores con juez (--juez)", ["--juez"]),
        ]),
        new("17-prompt-injection", "17", "Inyección indirecta y cuatro defensas", [Simulado, ConTuModelo]),
        new("18-rendimiento-costes", "18", "Caché, modelo según la tarea, paralelismo y respaldo", [Simulado, ConTuModelo]),
        new("19-migracion-sk", "19", "De Semantic Kernel a Agent Framework por fases", [Simulado, ConTuModelo]),
    ];
}
