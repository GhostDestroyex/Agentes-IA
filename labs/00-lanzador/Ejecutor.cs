using System.Diagnostics;
using System.Net.Sockets;

namespace Lab00.Lanzador;

/// <summary>
/// Ejecuta los labs como procesos aparte, igual que <c>cd labs/XX</c> seguido de <c>dotnet run</c>.
/// Así cada lab conserva su comportamiento real: lee la consola, guarda ficheros junto a su carpeta
/// y, si demuestra algo entre procesos (reanudar, reiniciar, cliente y servidor), lo hace de verdad.
/// </summary>
public static class Ejecutor
{
    private static readonly TimeSpan EsperaMaximaServidor = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Ejecuta un lab en primer plano y devuelve su código de salida. Si la variante necesita un servidor,
    /// lo arranca antes en segundo plano y lo detiene al terminar.
    /// </summary>
    public static async Task<int> EjecutarAsync(string carpetaLabs, Lab lab, IReadOnlyList<string> argumentos, ServidorPrevio? servidor)
    {
        Process? procesoServidor = null;
        try
        {
            if (servidor is not null)
            {
                (bool listo, procesoServidor) = await PrepararServidorAsync(carpetaLabs, servidor);
                if (!listo)
                {
                    return 1;
                }
            }

            if (lab.Url is not null)
            {
                Console.WriteLine($"Escuchará en {lab.Url}. Pulsa Ctrl+C para pararlo y volver.");
            }

            return await EnPrimerPlanoAsync(Path.Combine(carpetaLabs, lab.Carpeta), argumentos);
        }
        finally
        {
            Detener(procesoServidor);
        }
    }

    /// <summary>Comprueba si algo acepta conexiones en un puerto local.</summary>
    public static async Task<bool> PuertoAbiertoAsync(int puerto)
    {
        using var cliente = new TcpClient();
        try
        {
            using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(1));
            await cliente.ConnectAsync("localhost", puerto, limite.Token);
            return true;
        }
        catch (Exception ex) when (ex is SocketException or OperationCanceledException)
        {
            return false;
        }
    }

    private static async Task<int> EnPrimerPlanoAsync(string carpetaLab, IReadOnlyList<string> argumentos)
    {
        // La consola se hereda (sin redirección): las preguntas y los chats del lab funcionan igual.
        using Process proceso = Process.Start(Inicio(carpetaLab, argumentos))
            ?? throw new InvalidOperationException("No se pudo iniciar dotnet.");

        // Ctrl+C llega a todos los procesos de la consola: el lab se detiene y el lanzador sigue.
        ConsoleCancelEventHandler ignorar = (_, e) => e.Cancel = true;
        Console.CancelKeyPress += ignorar;
        try
        {
            await proceso.WaitForExitAsync();
            return proceso.ExitCode;
        }
        finally
        {
            Console.CancelKeyPress -= ignorar;
        }
    }

    private static async Task<(bool Listo, Process? Proceso)> PrepararServidorAsync(string carpetaLabs, ServidorPrevio servidor)
    {
        if (await PuertoAbiertoAsync(servidor.Puerto))
        {
            Console.WriteLine($"Ya hay algo escuchando en el puerto {servidor.Puerto}: se usa ese servidor ({servidor.Carpeta}).");
            return (true, null);
        }

        string registro = Path.Combine(Path.GetTempPath(), $"lab-{servidor.Carpeta}.log");
        Console.WriteLine($"Arrancando {servidor.Carpeta} en segundo plano (registro: {registro})…");

        ProcessStartInfo inicio = Inicio(Path.Combine(carpetaLabs, servidor.Carpeta), []);
        inicio.RedirectStandardOutput = true;
        inicio.RedirectStandardError = true;
        inicio.RedirectStandardInput = true;   // el servidor no debe leer la consola del cliente

        var escritor = new StreamWriter(registro) { AutoFlush = true };
        Process proceso = Process.Start(inicio) ?? throw new InvalidOperationException("No se pudo iniciar dotnet.");
        proceso.OutputDataReceived += (_, e) => Escribir(escritor, e.Data);
        proceso.ErrorDataReceived += (_, e) => Escribir(escritor, e.Data);
        proceso.Exited += (_, _) =>
        {
            lock (escritor)
            {
                escritor.Dispose();
            }
        };
        proceso.EnableRaisingEvents = true;
        proceso.BeginOutputReadLine();
        proceso.BeginErrorReadLine();

        var reloj = Stopwatch.StartNew();
        while (reloj.Elapsed < EsperaMaximaServidor)
        {
            if (proceso.HasExited)
            {
                Console.WriteLine($"El servidor se ha detenido (código {proceso.ExitCode}). Últimas líneas del registro:");
                MostrarFinal(registro);
                proceso.Dispose();
                return (false, null);
            }

            if (await PuertoAbiertoAsync(servidor.Puerto))
            {
                Console.WriteLine($"Servidor listo en el puerto {servidor.Puerto}. Se detendrá al salir del cliente.");
                Console.WriteLine();
                return (true, proceso);
            }

            await Task.Delay(500);
        }

        Console.WriteLine($"El servidor no respondió en {EsperaMaximaServidor.TotalSeconds:0} s. Últimas líneas del registro:");
        MostrarFinal(registro);
        Detener(proceso);
        return (false, null);
    }

    private static ProcessStartInfo Inicio(string carpetaLab, IReadOnlyList<string> argumentos)
    {
        // El directorio de trabajo es la carpeta del lab: algunos labs usan rutas relativas
        // (por ejemplo, el cliente MCP por stdio arranca ../08-mcp-servidor).
        var inicio = new ProcessStartInfo("dotnet") { WorkingDirectory = carpetaLab, UseShellExecute = false };
        inicio.ArgumentList.Add("run");
        if (argumentos.Count > 0)
        {
            inicio.ArgumentList.Add("--");
            foreach (string argumento in argumentos)
            {
                inicio.ArgumentList.Add(argumento);
            }
        }

        return inicio;
    }

    private static void Detener(Process? proceso)
    {
        if (proceso is null)
        {
            return;
        }

        try
        {
            if (!proceso.HasExited)
            {
                // dotnet run arranca el lab como proceso hijo: hay que detener el árbol completo.
                proceso.Kill(entireProcessTree: true);
                proceso.WaitForExit(TimeSpan.FromSeconds(10));
            }
        }
        catch (InvalidOperationException)
        {
            // Ya había terminado.
        }
        finally
        {
            proceso.Dispose();
        }
    }

    private static void Escribir(StreamWriter escritor, string? linea)
    {
        if (linea is null)
        {
            return;
        }

        try
        {
            lock (escritor)
            {
                escritor.WriteLine(linea);
            }
        }
        catch (ObjectDisposedException)
        {
            // El proceso ya terminó y el registro está cerrado.
        }
    }

    private static void MostrarFinal(string registro)
    {
        try
        {
            using var lector = new StreamReader(new FileStream(registro, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
            foreach (string linea in lector.ReadToEnd().Split('\n').TakeLast(15))
            {
                Console.WriteLine("  " + linea.TrimEnd());
            }
        }
        catch (IOException)
        {
            Console.WriteLine("  (no se pudo leer el registro)");
        }
    }
}
