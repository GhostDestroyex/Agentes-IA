// Lab 04 · Herramientas con aprobación humana
// El modelo puede consultar pedidos libremente, pero cancelar uno exige que la persona lo apruebe.
// Ejecuta:  dotnet run   y prueba, por ejemplo: «¿Qué pedidos tengo?» y «Cancela el del robot aspirador».

using Lab04.HerramientasAprobacion;
using Labs.Shared;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

var servicios = new ServiceCollection();
servicios.AddLogging(l => l.AddConsole().SetMinimumLevel(LogLevel.Warning));
servicios.AddSingleton<RepositorioPedidos>();
servicios.AddSingleton(new ClienteActual("cliente-42"));   // en una web vendría del usuario autenticado
servicios.AddSingleton<HerramientasPedidos>();

servicios.AddChatClient(_ => ConfiguracionLabs.CrearChatClient(args))
    .UseFunctionInvocation(configure: fic =>
    {
        fic.MaximumIterationsPerRequest = 5;      // corta bucles: como mucho 5 rondas de herramientas por petición
        fic.IncludeDetailedErrors = false;        // no enviar al modelo detalles internos de las excepciones
        fic.AllowConcurrentInvocation = false;    // las herramientas comparten el repositorio de pedidos: una a una
    });

await using ServiceProvider proveedor = servicios.BuildServiceProvider();
IChatClient chat = proveedor.GetRequiredService<IChatClient>();
HerramientasPedidos herramientas = proveedor.GetRequiredService<HerramientasPedidos>();

var opciones = new ChatOptions
{
    Instructions = "Eres el asistente de una tienda online. Ayudas al cliente con sus pedidos. " +
                   "Antes de cancelar, confirma de qué pedido se trata.",
    Tools =
    [
        AIFunctionFactory.Create(herramientas.ListarMisPedidos),
        AIFunctionFactory.Create(herramientas.ConsultarPedido),
        // Envolver la función hace que el FunctionInvokingChatClient pida aprobación antes de ejecutarla.
        new ApprovalRequiredAIFunction(AIFunctionFactory.Create(herramientas.CancelarPedido)),
    ],
    ToolMode = ChatToolMode.Auto,   // el modelo decide si usa herramientas (valor por defecto)
};

List<ChatMessage> historial = [];
Console.WriteLine("Escribe tu mensaje (línea vacía para salir).");

while (Console.ReadLine() is { Length: > 0 } entrada)
{
    historial.Add(new(ChatRole.User, entrada));
    ChatResponse respuesta = await chat.GetResponseAsync(historial, opciones);
    historial.AddMessages(respuesta);

    // Mientras el modelo quiera ejecutar herramientas que necesitan aprobación, preguntamos a la persona.
    List<ToolApprovalRequestContent> pendientes = ObtenerAprobacionesPendientes(respuesta);
    while (pendientes.Count > 0)
    {
        List<AIContent> decisiones = [];
        foreach (ToolApprovalRequestContent solicitud in pendientes)
        {
            string descripcion = solicitud.ToolCall is FunctionCallContent llamada
                ? $"{llamada.Name}({string.Join(", ", llamada.Arguments?.Select(a => $"{a.Key}={a.Value}") ?? [])})"
                : solicitud.ToolCall.ToString() ?? "herramienta";

            Console.Write($"⚠ El asistente quiere ejecutar {descripcion}. ¿Lo apruebas? (s/n): ");
            bool aprobado = Console.ReadLine()?.Trim().Equals("s", StringComparison.OrdinalIgnoreCase) == true;
            decisiones.Add(solicitud.CreateResponse(aprobado, aprobado ? null : "El cliente no lo ha aprobado."));
        }

        // Las decisiones vuelven al modelo como un mensaje más; el FunctionInvokingChatClient
        // ejecuta las aprobadas y comunica al modelo las rechazadas.
        historial.Add(new(ChatRole.User, decisiones));
        respuesta = await chat.GetResponseAsync(historial, opciones);
        historial.AddMessages(respuesta);
        pendientes = ObtenerAprobacionesPendientes(respuesta);
    }

    Console.WriteLine($"Asistente: {respuesta.Text}\n");
}

static List<ToolApprovalRequestContent> ObtenerAprobacionesPendientes(ChatResponse respuesta) =>
    respuesta.Messages.SelectMany(m => m.Contents).OfType<ToolApprovalRequestContent>().ToList();
