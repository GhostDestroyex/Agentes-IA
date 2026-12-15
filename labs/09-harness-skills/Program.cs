// Lab 09 · Agent Harness y skills
// Un agente con el "arnés" de Agent Framework: lista de tareas, modos, memoria en ficheros, compactación,
// aprobación de herramientas y skills que se cargan solo cuando hacen falta.
// Prueba: «Quiero devolver el televisor del pedido 1003: lo he abierto pero no lo he usado» y «Mi televisor del pedido 1003 no enciende».
// Con  dotnet run -- --shell  el agente puede ejecutar comandos en una carpeta de trabajo (siempre con aprobación).

using Lab09.HarnessSkills;
using Labs.Shared;
using Labs.Shared.Tienda;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Tools.Shell;
using Microsoft.Extensions.AI;

// En una aplicación web, el cliente saldría del usuario autenticado.
const string cliente = "cliente-42";

IChatClient chatClient = ConfiguracionLabs.CrearChatClient(args);
var pedidos = new HerramientasPedidos(new RepositorioPedidos(), cliente);

// 1. Skills: una en ficheros (skills/devoluciones/SKILL.md) y otra en código (SkillGarantia).
//    El agente solo ve el nombre y la descripción de cada una; carga el resto cuando la necesita.
var skills = new AggregatingAgentSkillsSource(
[
    new AgentFileSkillsSource(Path.Combine(AppContext.BaseDirectory, "skills")),
    new AgentInMemorySkillsSource([new SkillGarantia()]),
]);

List<AITool> herramientas = [AIFunctionFactory.Create(pedidos.ConsultarPedido)];

// 2. Opcional: un shell local. ShellPolicy solo filtra comandos con expresiones regulares: NO es un sandbox.
//    Para algo más que una demostración, usa DockerShellExecutor o un entorno aislado.
LocalShellExecutor? shell = null;
if (args.Contains("--shell"))
{
    string carpeta = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "trabajo")).FullName;
    shell = new LocalShellExecutor(new LocalShellExecutorOptions { WorkingDirectory = carpeta, Timeout = LocalShellExecutor.DefaultTimeout });
    herramientas.Add(shell.AsAIFunction(requireApproval: true));
    Console.WriteLine($"Shell activado en {carpeta} (cada comando pide aprobación).");
}

// 3. El agente con el harness.
HarnessAgent agente = chatClient.AsHarnessAgent(new HarnessAgentOptions
{
    Name = "AsistenteCasaKilovatio",

    // Sustituye las pautas generales del harness (en inglés y pensadas para tareas largas) por unas propias.
    HarnessInstructions = """
        Eres un asistente que usa herramientas para resolver las peticiones de los clientes.
        Antes de responder, consulta los datos con las herramientas y sigue las skills que apliquen.
        """,
    ChatOptions = new ChatOptions
    {
        Instructions = """
            Eres el asistente de atención al cliente de Casa Kilovatio, una tienda online de hogar y electrónica.
            Responde en español, de forma breve y amable. Usa las herramientas y las skills; no inventes datos.
            """,
        Tools = herramientas,
    },

    // Tamaño de la ventana del modelo: el harness lo usa para decidir cuándo compactar.
    MaxContextWindowTokens = 128_000,
    MaxOutputTokens = 8_000,

    // Nuestras skills, en lugar de buscarlas en la carpeta desde la que se lanza el programa (comportamiento por defecto).
    AgentSkillsSource = skills,

    // Cargar una skill o leer sus recursos no cambia nada: se aprueba solo. Ejecutar scripts, el shell y el resto, no.
    ToolApprovalAgentOptions = new ToolApprovalAgentOptions { AutoApprovalRules = [AgentSkillsProvider.ReadOnlyToolsAutoApprovalRule] },

    // La memoria en ficheros persiste entre conversaciones: una carpeta por cliente, para no mezclar datos de clientes.
    FileMemoryStore = new FileSystemAgentFileStore(Path.Combine(AppContext.BaseDirectory, "memoria-agente", cliente)),

    // El modo "plan" (activo por defecto) pide aclaraciones y aprobación antes de actuar, y la lista de tareas
    // sirve para trabajos largos. Un asistente de atención al cliente resuelve peticiones cortas: se desactivan.
    DisableAgentModeProvider = true,
    DisableTodoProvider = true,

    // Este asistente no necesita buscar en internet.
    DisableWebSearch = true,
});

AgentSession sesion = await agente.CreateSessionAsync();
Console.WriteLine("Escribe tu mensaje (línea vacía para salir).");

while (Console.ReadLine() is { Length: > 0 } entrada)
{
    AgentResponse respuesta = await agente.RunAsync(entrada, sesion);

    // Las herramientas que no se aprueban solas llegan como peticiones de aprobación.
    while (Consola.AprobacionesPendientes(respuesta.Messages) is { Count: > 0 } pendientes)
    {
        respuesta = await agente.RunAsync(Consola.PreguntarAprobaciones(pendientes), sesion);
    }

    MostrarHerramientasUsadas(respuesta);
    Console.WriteLine($"Asistente: {respuesta.Text}\n");
}

if (shell is not null)
{
    await shell.DisposeAsync();
}

// Muestra qué herramientas ha llamado el agente en el turno (load_skill, read_skill_resource, ConsultarPedido…).
static void MostrarHerramientasUsadas(AgentResponse respuesta)
{
    var llamadas = respuesta.Messages.SelectMany(m => m.Contents).OfType<FunctionCallContent>().Select(c => c.Name).ToList();
    if (llamadas.Count > 0)
    {
        Console.WriteLine($"  (herramientas: {string.Join(", ", llamadas)})");
    }
}
