// Lab 13 · Interfaz de usuario con AG-UI y Blazor
//    dotnet run   → abre http://localhost:5400
// La misma aplicación hace dos papeles para simplificar el lab:
//    1. Servidor AG-UI en /agui: publica el agente con el protocolo AG-UI (lo podría usar cualquier interfaz: React, Angular, móvil…).
//    2. Interfaz Blazor en /: un chat que habla con /agui como cliente AG-UI, igual que lo haría una aplicación separada.

using Lab13.AguiBlazor;
using Lab13.AguiBlazor.Components;
using Labs.Shared;
using Labs.Shared.Tienda;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.Extensions.AI;

const string Url = "http://localhost:5400";
const string NombreAgente = "AsistenteCasaKilovatio";

var builder = WebApplication.CreateBuilder(args);
builder.Configuration["AllowedHosts"] = "localhost;127.0.0.1;[::1]";

builder.Services.AddSingleton<RepositorioPedidos>();
builder.Services.AddSingleton<HerramientasTienda>();
builder.Services.AddSingleton<IChatClient>(_ => ConfiguracionLabs.CrearChatClient(args));

// Servidor AG-UI. Es sin estado: el cliente envía la conversación completa en cada ejecución.
builder.Services.AddAGUIServer();

// Interfaz Blazor (render interactivo en el servidor) y el HttpClient con el que habla con /agui
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddHttpClient("agui", cliente =>
{
    // Agui:Url, o la dirección en la que escucha esta misma aplicación (urls / ASPNETCORE_URLS, p. ej. con Aspire o en un contenedor).
    cliente.BaseAddress = new Uri(builder.Configuration["Agui:Url"] ?? DireccionLocal(builder.Configuration["urls"]) ?? Url);
    cliente.Timeout = TimeSpan.FromMinutes(2);
});

WebApplication app = builder.Build();

AIAgent agente = app.Services.GetRequiredService<IChatClient>().AsAIAgent(
    name: NombreAgente,
    instructions: """
        Eres el asistente de atención al cliente de Casa Kilovatio. Responde en español y de forma breve.
        Usa las herramientas para consultar o cancelar pedidos.
        Antes de cancelar un pedido, llama SIEMPRE a ConfirmarAccion con una descripción clara (pedido, producto e importe)
        y cancela solo si el usuario la confirma.
        """,
    tools: app.Services.GetRequiredService<HerramientasTienda>().Crear());

// En una aplicación real, este endpoint exige autenticación: .RequireAuthorization()
app.MapAGUIServer("/agui", agente);

app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

await app.RunAsync(app.Configuration["urls"] is null ? Url : null);

// Primera dirección de escucha, con los comodines (+, *, 0.0.0.0, [::]) cambiados por localhost para poder llamarla.
static string? DireccionLocal(string? urls) =>
    urls?.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() is { } url
        ? System.Text.RegularExpressions.Regex.Replace(url, @"://(\+|\*|0\.0\.0\.0|\[::\])", "://localhost")
        : null;

/// <summary>Pública para poder usar <c>WebApplicationFactory</c> si añades pruebas de integración.</summary>
public partial class Program;
