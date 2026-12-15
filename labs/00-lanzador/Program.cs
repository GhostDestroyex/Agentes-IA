// Lab 00 · Lanzador: todos los labs desde un solo proyecto
//    dotnet run                         → menú: eliges un lab y una variante; al terminar vuelves al menú
//    dotnet run -- --lista              → lista los labs
//    dotnet run -- 15 --simulado        → ejecuta directamente el lab que empieza por «15» con esas opciones
// Cada lab se ejecuta como un proceso aparte (dotnet run en su carpeta), así que funciona igual que por separado.
// Ctrl+C detiene el lab en curso y vuelve al menú.

using Lab00.Lanzador;
using Labs.Shared;
using Microsoft.Extensions.Configuration;

string carpetaLabs = BuscarCarpetaLabs();

if (args.Length > 0 && args[0] == "--lista")
{
    MostrarLista();
    return 0;
}

if (args.Length > 0)
{
    return await EjecutarDirectoAsync(args[0], args[1..]);
}

await MenuAsync();
return 0;

// --- Modo directo: dotnet run -- <lab> [opciones] ---

async Task<int> EjecutarDirectoAsync(string nombre, string[] argumentos)
{
    List<Lab> encontrados = Catalogo.Labs
        .Where(l => l.Carpeta.Equals(nombre, StringComparison.OrdinalIgnoreCase)
                 || l.Carpeta.StartsWith(nombre, StringComparison.OrdinalIgnoreCase))
        .ToList();

    if (encontrados.Count != 1)
    {
        Console.WriteLine(encontrados.Count == 0
            ? $"No hay ningún lab que empiece por «{nombre}»."
            : $"«{nombre}» coincide con varios labs: {string.Join(", ", encontrados.Select(l => l.Carpeta))}.");
        Console.WriteLine("Usa  dotnet run -- --lista  para verlos todos.");
        return 1;
    }

    Lab lab = encontrados[0];

    Variante variante = VarianteParaArgumentos(lab, argumentos);

    await ComprobarRequisitosAsync(lab, variante);
    return await Ejecutor.EjecutarAsync(carpetaLabs, lab, variante.Argumentos, variante.Servidor);
}

// --- Menú ---

async Task MenuAsync()
{
    while (true)
    {
        Console.WriteLine();
        Console.WriteLine("Labs de la guía «Agentes de IA con .NET»");
        MostrarLista(numerados: true);
        Console.WriteLine();
        Console.Write("Elige un lab (0 para salir): ");

        string? entrada = Console.ReadLine();
        if (entrada is null || entrada.Trim() == "0")
        {
            return;
        }

        if (!int.TryParse(entrada, out int numero) || numero < 1 || numero > Catalogo.Labs.Count)
        {
            Console.WriteLine("Número no válido.");
            continue;
        }

        Lab lab = Catalogo.Labs[numero - 1];
        Variante? variante = ElegirVariante(lab);
        if (variante is null)
        {
            continue;
        }

        if (!await ComprobarRequisitosAsync(lab, variante) && !Confirmar("¿Ejecutarlo de todas formas? (s/n): "))
        {
            continue;
        }

        Console.WriteLine();
        Console.WriteLine($"▶ {lab.Carpeta} {string.Join(' ', variante.Argumentos)}".TrimEnd());
        Console.WriteLine(new string('─', 60));
        int codigo = await Ejecutor.EjecutarAsync(carpetaLabs, lab, variante.Argumentos, variante.Servidor);
        Console.WriteLine(new string('─', 60));
        Console.Write($"El lab ha terminado (código {codigo}). Pulsa Intro para volver al menú.");
        if (Console.ReadLine() is null)
        {
            return;
        }
    }
}

Variante? ElegirVariante(Lab lab)
{
    Console.WriteLine();
    Console.WriteLine($"{lab.Carpeta} · {lab.Titulo} (documento {lab.Documento})");
    for (int i = 0; i < lab.Variantes.Length; i++)
    {
        Console.WriteLine($"  {i + 1}. {lab.Variantes[i].Nombre}");
    }

    int otras = lab.Variantes.Length + 1;
    Console.WriteLine($"  {otras}. Otras opciones (escribes tú los argumentos)");
    Console.WriteLine("  0. Volver");
    Console.Write("Elige (Intro = 1): ");

    string? entrada = Console.ReadLine()?.Trim();
    if (entrada is null || entrada == "0")
    {
        return null;
    }

    int numero = entrada.Length == 0 ? 1 : int.TryParse(entrada, out int n) ? n : -1;
    if (numero >= 1 && numero <= lab.Variantes.Length)
    {
        return lab.Variantes[numero - 1];
    }

    if (numero == otras)
    {
        Console.Write("Argumentos (por ejemplo --simulado --Modelo:Modelo=otro): ");
        string[] argumentos = (Console.ReadLine() ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return VarianteParaArgumentos(lab, argumentos);
    }

    Console.WriteLine("Opción no válida.");
    return null;
}

// La variante con más opciones incluidas en las indicadas aporta sus datos (si necesita modelo, el servidor previo),
// y se ejecuta con todas las opciones indicadas, incluidas las de configuración (--Modelo:Modelo=…).
Variante VarianteParaArgumentos(Lab lab, string[] argumentos)
{
    Variante? parecida = lab.Variantes
        .Where(v => v.Argumentos.All(argumentos.Contains))
        .MaxBy(v => v.Argumentos.Length);

    return parecida is null
        ? new Variante("Opciones indicadas", argumentos, lab.Variantes.Any(v => v.NecesitaModelo))
        : parecida with { Argumentos = argumentos };
}

// --- Comprobaciones previas: solo avisan; el lab da el error definitivo si falta algo ---

async Task<bool> ComprobarRequisitosAsync(Lab lab, Variante variante)
{
    // Se lee la misma configuración que el lab: user-secrets, variables de entorno y --Clave=valor.
    IConfiguration configuracion = ConfiguracionLabs.Cargar(variante.Argumentos);
    OpcionesModelo modelo = ConfiguracionLabs.LeerOpcionesModelo(configuracion);
    bool todoBien = true;

    if (variante.NecesitaModelo && string.IsNullOrWhiteSpace(modelo.Modelo))
    {
        Console.WriteLine("⚠ No hay modelo configurado (Modelo:Modelo). Consulta «Configurar el modelo» en labs/README.md.");
        Variante? sinModelo = lab.Variantes.FirstOrDefault(v => !v.NecesitaModelo);
        if (sinModelo is not null)
        {
            Console.WriteLine($"  Este lab se puede probar sin modelo: «{sinModelo.Nombre}».");
        }

        todoBien = false;
    }

    if (lab.Requisito == Requisito.Embeddings && string.IsNullOrWhiteSpace(configuracion["Embeddings:Modelo"]))
    {
        Console.WriteLine("⚠ Este lab necesita también un modelo de embeddings (Embeddings:Modelo). Ver labs/README.md.");
        todoBien = false;
    }

    if (lab.Requisito == Requisito.ProveedorResponses && modelo.Proveedor is not (Proveedor.OpenAI or Proveedor.AzureOpenAI))
    {
        Console.WriteLine($"⚠ Este lab está pensado para OpenAI o Azure OpenAI (API Responses); con {modelo.Proveedor} puede que alguna herramienta alojada no esté disponible.");
        todoBien = false;
    }

    if (lab.Requisito == Requisito.EmuladorDurable && !await Ejecutor.PuertoAbiertoAsync(8080))
    {
        Console.WriteLine("⚠ No responde el emulador de Durable Task Scheduler en el puerto 8080. Arráncalo con Docker:");
        Console.WriteLine("    docker run -d --name dts-emulador -p 8080:8080 -p 8082:8082 mcr.microsoft.com/dts/dts-emulator:latest");
        todoBien = false;
    }

    return todoBien;
}

// --- Utilidades ---

void MostrarLista(bool numerados = false)
{
    string? bloque = null;
    for (int i = 0; i < Catalogo.Labs.Count; i++)
    {
        Lab lab = Catalogo.Labs[i];
        if (lab.Bloque != bloque)
        {
            bloque = lab.Bloque;
            Console.WriteLine();
            Console.WriteLine(bloque);
        }

        string modelo = lab.Variantes.All(v => v.NecesitaModelo) ? "" : "  (se puede sin modelo)";
        string numero = numerados ? $"{i + 1,3}. " : "  ";
        Console.WriteLine($"{numero}[{lab.Documento}] {lab.Carpeta,-28} {lab.Titulo}{modelo}");
    }

    Console.WriteLine();
    Console.WriteLine("  El documento 14 no tiene lab: su práctica (sección 8) parte de los labs 12 y 13.");
}

bool Confirmar(string pregunta)
{
    Console.Write(pregunta);
    return Console.ReadLine()?.Trim().Equals("s", StringComparison.OrdinalIgnoreCase) == true;
}

static string BuscarCarpetaLabs()
{
    // Sube desde la carpeta del ejecutable (labs/00-lanzador/bin/...) hasta encontrar Labs.slnx.
    for (DirectoryInfo? carpeta = new(AppContext.BaseDirectory); carpeta is not null; carpeta = carpeta.Parent)
    {
        if (File.Exists(Path.Combine(carpeta.FullName, "Labs.slnx")))
        {
            return carpeta.FullName;
        }
    }

    throw new InvalidOperationException("No se encuentra la carpeta labs (Labs.slnx). Ejecuta el lanzador desde el repositorio.");
}
