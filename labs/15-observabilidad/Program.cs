// Lab 15 · Observabilidad
// Trazas, métricas y registros de OpenTelemetry de un agente con herramientas, con las convenciones GenAI.
// Ejecuta:  dotnet run                  con el modelo configurado (como en el resto de labs)
//           dotnet run -- --simulado    sin modelo: respuestas fijas, para ver la telemetría sin coste
// Opciones: --otlp       envía la telemetría por OTLP al panel de Aspire (http://localhost:4317)
//           --sensible   guarda mensajes, argumentos y resultados en las trazas (solo en desarrollo)
//           --detalle    imprime además cada tramo y las métricas con el exportador de consola

using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using Lab15.Observabilidad;
using Labs.Shared;
using Labs.Shared.Tienda;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

const string Servicio = "CasaKilovatio.Lab15";
bool simulado = args.Contains("--simulado"), otlp = args.Contains("--otlp"), sensible = args.Contains("--sensible"), detalle = args.Contains("--detalle");

// ── 1. OpenTelemetry: qué se recoge y adónde va ─────────────────────────────
// Todas las fuentes del lab empiezan por "CasaKilovatio.Lab15": las propias y las que crean UseOpenTelemetry.
ResourceBuilder recurso = ResourceBuilder.CreateDefault().AddService(Servicio, serviceVersion: "1.0.0");

TracerProviderBuilder trazasBuilder = Sdk.CreateTracerProviderBuilder()
    .SetResourceBuilder(recurso)
    .AddSource($"{Servicio}*")
    .AddProcessor(new ResumenTrazas());
MeterProviderBuilder metricasBuilder = Sdk.CreateMeterProviderBuilder()
    .SetResourceBuilder(recurso)
    .AddMeter($"{Servicio}*");
if (detalle)
{
    trazasBuilder.AddConsoleExporter();
    metricasBuilder.AddConsoleExporter();
}

if (otlp)
{
    // Sin más configuración usa http://localhost:4317 (gRPC) o la variable OTEL_EXPORTER_OTLP_ENDPOINT.
    trazasBuilder.AddOtlpExporter();
    metricasBuilder.AddOtlpExporter();
}

using TracerProvider trazas = trazasBuilder.Build();
using MeterProvider metricas = metricasBuilder.Build();
using ILoggerFactory registros = LoggerFactory.Create(l =>
{
    l.AddSimpleConsole(o => o.SingleLine = true).SetMinimumLevel(LogLevel.Information);
    l.AddOpenTelemetry(o =>
    {
        o.SetResourceBuilder(recurso);
        o.IncludeFormattedMessage = true;
        if (otlp)
        {
            o.AddOtlpExporter();
        }
    });
});

using var fuente = new ActivitySource(Servicio);
using var medidor = new Meter(Servicio);
ILogger logger = registros.CreateLogger("CasaKilovatio.Herramientas");

// ── 2. El modelo, con trazas y coste estimado ──────────────────────────────
IConfiguration configuracion = ConfiguracionLabs.Cargar(args);
decimal precioEntrada = configuracion.GetValue("Precios:EntradaPorMillon", 0m);
decimal precioSalida = configuracion.GetValue("Precios:SalidaPorMillon", 0m);
CosteEstimado? coste = null;

IChatClient modelo = (simulado ? new ModeloSimuladoTienda() : ConfiguracionLabs.CrearChatClient(args))
    .AsBuilder()
    // La capa externa crea la traza "chat"; la interna (coste) le añade el coste estimado.
    .UseOpenTelemetry(sourceName: $"{Servicio}.Modelo", configure: o => o.EnableSensitiveData = sensible)
    .Use(interno => coste = new CosteEstimado(interno, medidor, precioEntrada, precioSalida))
    .Build();

// ── 3. El agente, con herramientas y trazas propias ────────────────────────
var pedidos = new RepositorioPedidos();
const string Cliente = "cliente-42";

[Description("Devuelve el estado de un pedido del cliente.")]
string ConsultarPedido([Description("Número del pedido")] string numeroPedido)
{
    if (pedidos.Buscar(numeroPedido) is not { Cliente: Cliente } p)
    {
        // Los registros se correlacionan con la traza en curso: en el panel aparecen dentro de "execute_tool".
        logger.LogWarning("Consulta de un pedido que no existe o no es del cliente: {Pedido}", numeroPedido);
        return $"No existe el pedido {numeroPedido}.";
    }

    logger.LogInformation("Consulta del pedido {Pedido} en estado {Estado}", p.Numero, p.Estado);
    return $"Pedido {p.Numero}: {p.Producto}, {p.Estado}.";
}

[Description("Lista los pedidos del cliente.")]
string ListarMisPedidos() => string.Join("; ", pedidos.DelCliente(Cliente).Select(p => $"{p.Numero} {p.Producto} ({p.Estado})"));

AIAgent agente = modelo
    .AsAIAgent(
        name: "AsistenteCasaKilovatio",
        instructions: "Eres el asistente de Casa Kilovatio. Usa las herramientas para consultar pedidos. Responde breve.",
        tools: [AIFunctionFactory.Create(ConsultarPedido, "consultar_pedido"), AIFunctionFactory.Create(ListarMisPedidos, "listar_mis_pedidos")])
    .AsBuilder()
    // Crea la traza "invoke_agent" y una "execute_tool" por cada herramienta.
    .UseOpenTelemetry(sourceName: $"{Servicio}.Agente", configure: o => o.EnableSensitiveData = sensible)
    .Build();

// Métrica propia de negocio: cuántas conversaciones se atienden.
Counter<long> turnos = medidor.CreateCounter<long>("casakilovatio.turnos", unit: "{turno}", description: "Turnos atendidos");

// ── 4. Una conversación de ejemplo ─────────────────────────────────────────
AgentSession sesion = await agente.CreateSessionAsync();
string conversacion = Guid.NewGuid().ToString("N")[..12];

foreach (string pregunta in new[] { "¿Cómo va mi pedido 1001?", "¿Y el pedido 2001?", "¿Qué pedidos tengo?" })
{
    // Una traza propia por turno, que agrupa todo lo que hace el agente para responder.
    using Activity? turno = fuente.StartActivity("atender_cliente");
    turno?.SetTag("gen_ai.conversation.id", conversacion);
    turno?.SetTag("casakilovatio.canal", "consola");

    Console.WriteLine($"\n> {pregunta}");
    try
    {
        AgentResponse respuesta = await agente.RunAsync(pregunta, sesion);
        Console.WriteLine(respuesta.Text);
        turnos.Add(1, new KeyValuePair<string, object?>("resultado", "ok"));
    }
    catch (Exception ex)
    {
        turno?.SetStatus(ActivityStatusCode.Error, ex.Message);
        turno?.AddException(ex);
        turnos.Add(1, new KeyValuePair<string, object?>("resultado", "error"));
        logger.LogError(ex, "Error al atender el turno");
    }
}

// Cierra la traza del último turno y vacía los exportadores antes de salir.
trazas.ForceFlush();
metricas.ForceFlush();

Console.WriteLine();
Console.WriteLine(precioEntrada == 0 && precioSalida == 0
    ? "Coste: configura Precios:EntradaPorMillon y Precios:SalidaPorMillon (en euros) para estimarlo."
    : $"Coste estimado de la conversación: {coste?.Total:0.000000} €");
if (otlp)
{
    Console.WriteLine("Telemetría enviada por OTLP: ábrela en el panel de Aspire (http://localhost:18888).");
}
