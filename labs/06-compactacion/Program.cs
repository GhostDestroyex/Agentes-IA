// Lab 06 · Compactación de contexto
// Parte 1 (sin modelo): aplica cada estrategia a una conversación larga y compara mensajes y tokens.
//    dotnet run
// Parte 1 con resumen (usa el modelo configurado para resumir):
//    dotnet run -- --resumen
// Parte 2 (con modelo): un agente con compactación; observa los tokens de entrada de cada turno.
//    dotnet run -- --chat

using Lab06.Compactacion;
using Labs.Shared;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Compaction;
using Microsoft.Extensions.AI;
using Microsoft.ML.Tokenizers;

// Contar tokens en local, sin llamar al modelo. o200k_base es la codificación de los modelos recientes de OpenAI;
// con otros proveedores la cuenta es aproximada, pero sirve para comparar estrategias.
Tokenizer tokenizador = TiktokenTokenizer.CreateForEncoding("o200k_base");
int Tokens(IEnumerable<ChatMessage> mensajes) => mensajes.Sum(m => tokenizador.CountTokens(TextoDe(m)));

if (args.Contains("--chat"))
{
    await ConversarConCompactacion(ConfiguracionLabs.CrearChatClient(args));
    return;
}

List<ChatMessage> conversacion = ConversacionDePrueba.Crear(turnos: 12);
Console.WriteLine($"Conversación original: {conversacion.Count} mensajes, {Tokens(conversacion)} tokens\n");

List<(string Nombre, CompactionStrategy Estrategia)> estrategias =
[
    ("Recorte de resultados de herramientas",
        new ToolResultCompactionStrategy(CompactionTriggers.TokensExceed(2_000), minimumPreservedGroups: 4)),

    // Por defecto, el formateador convierte la llamada y su resultado en un único mensaje de texto, pero conserva
    // el resultado completo: quedan menos mensajes y casi los mismos tokens. Con un formateador propio se recorta.
    ("Recorte de resultados con formateador propio",
        new ToolResultCompactionStrategy(CompactionTriggers.TokensExceed(2_000), minimumPreservedGroups: 4)
        {
            ToolCallFormatter = ResumirLlamada,
        }),
    ("Ventana deslizante (últimos 4 turnos)",
        new SlidingWindowCompactionStrategy(CompactionTriggers.TurnsExceed(4), minimumPreservedTurns: 4)),
    ("Truncado hasta bajar de 2.500 tokens",
        new TruncationCompactionStrategy(CompactionTriggers.TokensExceed(4_000), minimumPreservedGroups: 4,
            target: CompactionTriggers.TokensBelow(2_500))),
    ("Ventana de contexto (8.000 tokens, 1.000 de salida)",
        new ContextWindowCompactionStrategy(maxContextWindowTokens: 8_000, maxOutputTokens: 1_000)),
    ("Combinación: herramientas y después truncado",
        new PipelineCompactionStrategy(
        [
            new ToolResultCompactionStrategy(CompactionTriggers.TokensExceed(2_000), minimumPreservedGroups: 4)
            {
                ToolCallFormatter = ResumirLlamada,
            },
            new TruncationCompactionStrategy(CompactionTriggers.TokensExceed(2_000), minimumPreservedGroups: 4),
        ])),
];

if (args.Contains("--resumen"))
{
    // El resumen llama al modelo: cuesta tokens y tarda, pero conserva más información.
    estrategias.Add(("Resumen con el modelo",
        new SummarizationCompactionStrategy(ConfiguracionLabs.CrearChatClient(args),
            CompactionTriggers.TokensExceed(2_000), minimumPreservedGroups: 4)));
}

foreach ((string nombre, CompactionStrategy estrategia) in estrategias)
{
    List<ChatMessage> resultado = [.. await CompactionProvider.CompactAsync(estrategia, conversacion)];
    Console.WriteLine($"▶ {nombre}");
    Console.WriteLine($"  {resultado.Count} mensajes, {Tokens(resultado)} tokens");
    Console.WriteLine($"  Primer mensaje que queda: {Recortar(TextoDe(resultado[0]), 110)}\n");
}

static async Task ConversarConCompactacion(IChatClient chatClient)
{
    // Compacta lo que se envía al modelo antes de cada llamada. La sesión sigue guardando el historial
    // completo: compara los tokens de entrada (se estabilizan) con los mensajes guardados (siguen creciendo).
    var compactacion = new CompactionProvider(new PipelineCompactionStrategy(
    [
        new ToolResultCompactionStrategy(CompactionTriggers.TokensExceed(1_500), minimumPreservedGroups: 2),
        new SlidingWindowCompactionStrategy(CompactionTriggers.TurnsExceed(4), minimumPreservedTurns: 4),
    ]));

    AIAgent agente = chatClient.AsAIAgent(new ChatClientAgentOptions
    {
        Name = "AsistenteCasaKilovatio",
        ChatOptions = new() { Instructions = "Eres el asistente de Casa Kilovatio. Responde en dos frases como máximo." },
        AIContextProviders = [compactacion],
    });

    AgentSession sesion = await agente.CreateSessionAsync();
    Console.WriteLine("Conversa durante varios turnos (línea vacía para salir). Observa los tokens de entrada.");

    while (Console.ReadLine() is { Length: > 0 } entrada)
    {
        AgentResponse respuesta = await agente.RunAsync(entrada, sesion);
        int guardados = sesion.TryGetInMemoryChatHistory(out List<ChatMessage>? historial) ? historial.Count : 0;
        Console.WriteLine($"Asistente: {respuesta.Text}");
        Console.WriteLine($"[tokens de entrada: {respuesta.Usage?.InputTokenCount}, mensajes en la sesión: {guardados}]\n");
    }
}

static string TextoDe(ChatMessage m) => string.Join(" ", m.Contents.Select(c => c switch
{
    TextContent t => t.Text,
    FunctionCallContent f => $"{f.Name}({string.Join(", ", f.Arguments?.Values ?? [])})",
    FunctionResultContent r => r.Result?.ToString() ?? "",
    _ => c.ToString() ?? "",
}));

static string Recortar(string texto, int max) => texto.Length <= max ? texto : texto[..max] + "…";

// Formateador propio: deja constancia de qué herramienta se usó y un extracto del resultado.
static string ResumirLlamada(CompactionMessageGroup grupo)
{
    IEnumerable<AIContent> contenidos = grupo.Messages.SelectMany(m => m.Contents);
    string llamadas = string.Join(", ", contenidos.OfType<FunctionCallContent>().Select(f => f.Name));
    string resultado = string.Join(" ", contenidos.OfType<FunctionResultContent>().Select(r => r.Result?.ToString()));
    return $"[Se usó {llamadas}. Extracto del resultado: {Recortar(resultado, 150)}]";
}
