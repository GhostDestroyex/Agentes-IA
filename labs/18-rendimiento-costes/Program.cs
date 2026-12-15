// Lab 18 · Rendimiento y costes
// Cuatro experimentos medidos: caché de respuestas, modelo según la tarea, paralelismo con límite y respaldo por tiempo.
// Ejecuta:  dotnet run -- --simulado    sin modelo: dos modelos simulados ("grande" y "pequeño") con precios ficticios
//           dotnet run                  con el modelo configurado; el pequeño se indica con Modelos:Pequeno
// Precios (por millón de tokens, para estimar el coste con tu modelo):
//   Precios:Grande:Entrada, Precios:Grande:Salida, Precios:Pequeno:Entrada, Precios:Pequeno:Salida

using System.Diagnostics;
using Lab18.RendimientoCostes;
using Labs.Shared;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

bool simulado = args.Contains("--simulado");
IConfiguration configuracion = ConfiguracionLabs.Cargar(args);

// Precios ficticios del modo simulado: el pequeño cuesta unas 20 veces menos, una proporción habitual entre familias.
decimal Precio(string clave, decimal simuladoPorDefecto) => configuracion.GetValue($"Precios:{clave}", simulado ? simuladoPorDefecto : 0m);
string? pequeno = configuracion["Modelos:Pequeno"];

IChatClient CrearGrande() => simulado
    ? new ModeloMedido("grande-simulado", TimeSpan.FromMilliseconds(900))
    : ConfiguracionLabs.CrearChatClient(args);
IChatClient CrearPequeno() => simulado
    ? new ModeloMedido("pequeno-simulado", TimeSpan.FromMilliseconds(300))
    : ConfiguracionLabs.CrearChatClient(args, o => o.Modelo = pequeno ?? o.Modelo);

Contador Medir(IChatClient modelo, string familia) =>
    new(modelo, Precio($"{familia}:Entrada", familia == "Grande" ? 2.00m : 0.10m), Precio($"{familia}:Salida", familia == "Grande" ? 8.00m : 0.40m));

if (!simulado && pequeno is null)
{
    Console.WriteLine("Aviso: no hay Modelos:Pequeno configurado; el «pequeño» será el mismo modelo que el grande.\n");
}

string[] resenas =
[
    "Me encanta, la freidora funciona genial.", "Llegó tarde y la caja estaba rota.", "Cumple lo que promete.",
    "Perfecto para la cocina pequeña.", "La tostadora no funciona desde el primer día.", "Normal, ni bien ni mal.",
    "Genial relación calidad-precio.", "El envío llegó tarde otra vez.", "Hace su función.",
    "Me encanta el diseño.", "Vino con el cable roto.", "Correcto.",
];

const string InstruccionesClasificar = "Clasifica el tono de la reseña. Responde solo con una palabra: positivo, neutro o negativo.";
const string InstruccionesFaq = "Eres el asistente de Casa Kilovatio. Responde en una o dos frases, con la fuente entre corchetes.";

// ── 1. Caché de respuestas ──────────────────────────────────────────────────
Titulo("1. Caché de respuestas: la misma pregunta frecuente, cuatro veces");
string[] preguntas = ["¿Cuánto cuesta enviar a Canarias?", "¿Cuánto cuesta enviar a Canarias?", "¿Cuánto cuesta enviar a Canarias?", "¿Y a Baleares?"];
foreach (bool conCache in new[] { false, true })
{
    using Contador contador = Medir(CrearGrande(), "Grande");
    ChatClientBuilder constructor = contador.AsBuilder();
    if (conCache)
    {
        // Caché distribuida (aquí, en memoria). La clave es un hash de los mensajes y las opciones: solo acierta si la
        // petición es idéntica. No la pongas delante de respuestas que dependen del cliente o de datos que cambian.
        constructor.UseDistributedCache(new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())));
    }

    AIAgent agente = constructor.Build().AsAIAgent(instructions: InstruccionesFaq);
    var reloj = Stopwatch.StartNew();
    foreach (string pregunta in preguntas)
    {
        await agente.RunAsync(pregunta); // sin sesión: cada pregunta es independiente
    }

    Fila(conCache ? "Con caché" : "Sin caché", contador, reloj.Elapsed);
}

// ── 2. El modelo según la tarea ─────────────────────────────────────────────
Titulo($"2. Modelo según la tarea: clasificar {resenas.Length} reseñas");
foreach ((string familia, Func<IChatClient> crear) in new[] { ("Grande", (Func<IChatClient>)CrearGrande), ("Pequeno", CrearPequeno) })
{
    using Contador contador = Medir(crear(), familia);
    AIAgent clasificador = contador.AsAIAgent(instructions: InstruccionesClasificar);
    var reloj = Stopwatch.StartNew();
    var tonos = new List<string>();
    foreach (string resena in resenas)
    {
        tonos.Add((await clasificador.RunAsync($"Reseña: {resena}")).Text.Trim());
    }

    Fila($"Modelo {(familia == "Grande" ? "grande" : "pequeño")}", contador, reloj.Elapsed,
        $"{tonos.Count(t => t.Contains("negativo"))} negativas");
}

// ── 3. Paralelismo con límite ───────────────────────────────────────────────
Titulo($"3. Paralelismo: las mismas {resenas.Length} reseñas con el modelo pequeño");
foreach (int paralelas in new[] { 1, 4 })
{
    using Contador contador = Medir(CrearPequeno(), "Pequeno");
    // El límite va en el cliente, no en el bucle: así lo respetan todas las tareas del proceso que usen este modelo.
    using var limitado = new LimiteConcurrencia(contador, maximo: paralelas);
    AIAgent clasificador = limitado.AsAIAgent(instructions: InstruccionesClasificar);
    var reloj = Stopwatch.StartNew();
    await Parallel.ForEachAsync(resenas, new ParallelOptions { MaxDegreeOfParallelism = resenas.Length },
        async (resena, ct) => await clasificador.RunAsync($"Reseña: {resena}", cancellationToken: ct));
    Fila(paralelas == 1 ? "Una a una" : $"{paralelas} a la vez", contador, reloj.Elapsed);
}

// ── 4. Tiempo máximo y modelo de respaldo ──────────────────────────────────
TimeSpan tiempoMaximo = TimeSpan.FromSeconds(configuracion.GetValue("Respaldo:TiempoMaximoSegundos", simulado ? 2.0 : 15.0));
Titulo($"4. Tiempo máximo de {tiempoMaximo.TotalSeconds:0.#} s y modelo de respaldo: seis preguntas");
{
    // En el modo simulado, una de cada tres llamadas al grande tarda 10 s.
    using Contador principal = Medir(simulado ? new ModeloMedido("grande-simulado", TimeSpan.FromMilliseconds(900), lentaCadaN: 3) : CrearGrande(), "Grande");
    using Contador respaldo = Medir(CrearPequeno(), "Pequeno");
    using var conRespaldo = new ConRespaldo(principal, respaldo, tiempoMaximo);
    AIAgent agente = conRespaldo.AsAIAgent(instructions: InstruccionesFaq);

    var lenta = TimeSpan.Zero;
    var reloj = Stopwatch.StartNew();
    for (int i = 0; i < 6; i++)
    {
        var pregunta = Stopwatch.StartNew();
        await agente.RunAsync($"Pregunta {i + 1}: ¿cuánto cuesta enviar a Canarias?");
        lenta = pregunta.Elapsed > lenta ? pregunta.Elapsed : lenta;
    }

    Fila("Principal", principal, reloj.Elapsed, $"{conRespaldo.Respaldos} al respaldo");
    Fila("Respaldo", respaldo, TimeSpan.Zero, $"respuesta más lenta: {lenta.TotalSeconds:0.0} s");
}

Console.WriteLine();
Console.WriteLine(simulado
    ? "Precios y tiempos simulados: compara las proporciones, no los valores. Ejecuta sin --simulado para medir tu modelo."
    : "Coste estimado con los precios configurados (0 si no hay). Revisa también la factura del proveedor.");

static void Titulo(string texto) => Console.WriteLine($"\n{texto}\n{"Variante",-14} {"Llamadas",8} {"Entrada",9} {"Salida",8} {"Coste (€)",11} {"Tiempo",8}");

static void Fila(string variante, Contador c, TimeSpan tiempo, string nota = "") =>
    Console.WriteLine($"{variante,-14} {c.Llamadas,8} {c.TokensEntrada,9} {c.TokensSalida,8} {c.Coste,11:0.000000} {(tiempo == TimeSpan.Zero ? "" : $"{tiempo.TotalSeconds:0.0} s"),8} {nota}");
