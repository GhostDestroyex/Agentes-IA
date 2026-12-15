// Lab 19 · Migración desde Semantic Kernel
// Tres fases con el mismo plugin de pedidos: el código de Semantic Kernel que ya tienes, la coexistencia (un agente de
// Agent Framework que usa el plugin sin cambios) y la migración completa (herramientas y middleware de Agent Framework).
// Ejecuta:  dotnet run                  con el modelo configurado (como en el resto de labs)
//           dotnet run -- --simulado    sin modelo: respuestas fijas, para ver el flujo sin coste

using Lab19.MigracionSk;
using Labs.Shared;
using Labs.Shared.Tienda;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;

bool simulado = args.Contains("--simulado");
const string Cliente = "cliente-42";
const string Instrucciones = "Eres el asistente de Casa Kilovatio. Consulta los pedidos con las herramientas; no supongas su estado.";
const string Pregunta = "¿Cómo va mi pedido 1001?";

var repositorio = new RepositorioPedidos();
IChatClient modelo = simulado ? new ModeloSimuladoTienda() : ConfiguracionLabs.CrearChatClient(args);

// ── 1. Antes: Semantic Kernel ───────────────────────────────────────────────
// En una aplicación existente, el kernel tiene el servicio del modelo, los plugins y los filtros.
Titulo("1. Antes: el kernel de Semantic Kernel, con su plugin y su filtro de auditoría");
var auditoria = new FiltroAuditoria();
IKernelBuilder constructorKernel = Kernel.CreateBuilder();
constructorKernel.Services.AddSingleton<IChatCompletionService>(modelo.AsChatCompletionService()); // adaptador IChatClient → SK
constructorKernel.Services.AddSingleton<IFunctionInvocationFilter>(auditoria);
constructorKernel.Plugins.AddFromObject(new PluginPedidos(repositorio, Cliente), "Pedidos");
Kernel kernel = constructorKernel.Build();

// Una invocación directa de la función, como haría el código existente: pasa por el filtro.
FunctionResult directo = await kernel.InvokeAsync("Pedidos", "consultar_pedido", new KernelArguments { ["numeroPedido"] = "1001" });
Console.WriteLine($"Invocación directa: {directo}");
Console.WriteLine($"Auditoría SK: {Lista(auditoria.Registro)}");

// ── 2. Coexistencia: agente de Agent Framework con el plugin sin cambios ───
// KernelFunction deriva de AIFunction: se pasa como herramienta. WithKernel la ata al kernel (sus servicios y argumentos).
Titulo("2. Coexistencia: un agente de Agent Framework usa las funciones del plugin");
auditoria.Registro.Clear();
List<AITool> funcionesDelKernel = kernel.Plugins.SelectMany(p => p).Select(f => (AITool)f.WithKernel(kernel)).ToList();
Console.WriteLine($"Herramientas: {Lista(funcionesDelKernel.Select(h => h.Name))}");

// El agente usa el mismo modelo. Si solo tuvieras el servicio de SK, AsChatClient() lo convierte en IChatClient.
AIAgent agenteCoexistencia = modelo.AsAIAgent(instructions: Instrucciones, tools: funcionesDelKernel);
Console.WriteLine($"Respuesta: {(await agenteCoexistencia.RunAsync(Pregunta)).Text}");
Console.WriteLine($"Auditoría SK: {Lista(auditoria.Registro)}");
Console.WriteLine("Ojo: el filtro de SK no se ha ejecutado. Agent Framework invoca la función sin pasar por los filtros del kernel.");

// ── 3. Migrado: herramientas y middleware de Agent Framework ────────────────
Titulo("3. Migrado: herramientas nativas y la auditoría como middleware del agente");
var registro = new List<string>();
AIAgent agenteMigrado = modelo
    .AsAIAgent(instructions: Instrucciones, tools: new HerramientasPedidos(repositorio, Cliente).Crear())
    .AsBuilder()
    // El equivalente del IFunctionInvocationFilter: middleware de invocación de funciones del agente.
    .Use(async (agente, contexto, siguiente, ct) =>
    {
        registro.Add(contexto.Function.Name);
        return await siguiente(contexto, ct);
    })
    .Build();

Console.WriteLine($"Respuesta: {(await agenteMigrado.RunAsync(Pregunta)).Text}");
Console.WriteLine($"Auditoría (middleware): {Lista(registro)}");

static void Titulo(string texto) => Console.WriteLine($"\n{texto}");

static string Lista(IEnumerable<string> elementos) => elementos.Any() ? string.Join(", ", elementos) : "(vacía)";
