using System.ClientModel;
using System.ClientModel.Primitives;
using Anthropic;
using Azure.Identity;
using Microsoft.Extensions.AI;
using OllamaSharp;
using OpenAI;

namespace Labs.Shared;

/// <summary>
/// Crea un <see cref="IChatClient"/> para el proveedor configurado.
/// Es el único sitio de los labs que conoce los SDK de cada proveedor:
/// el resto del código trabaja solo con <see cref="IChatClient"/>.
/// </summary>
public static class FabricaChatClient
{
    public static IChatClient Crear(OpcionesModelo o)
    {
        if (string.IsNullOrWhiteSpace(o.Modelo))
        {
            throw new InvalidOperationException(
                "Falta el nombre del modelo (Modelo:Modelo). Consulta labs/README.md para configurarlo.");
        }

        return o.Proveedor switch
        {
            Proveedor.OpenAI => CrearOpenAI(o),
            Proveedor.AzureOpenAI => CrearAzureOpenAI(o),
            Proveedor.Anthropic => CrearAnthropic(o),
            Proveedor.Gemini => CrearGemini(o),
            Proveedor.VertexAI => CrearVertexAI(o),
            Proveedor.Ollama => CrearOllama(o),
            _ => throw new NotSupportedException($"Proveedor no admitido: {o.Proveedor}"),
        };
    }

    private static IChatClient CrearOpenAI(OpcionesModelo o)
    {
        var opciones = new OpenAIClientOptions();
        if (!string.IsNullOrWhiteSpace(o.Endpoint))
        {
            opciones.Endpoint = new Uri(o.Endpoint);
        }

        // Los servicios locales compatibles con OpenAI no suelen pedir clave, pero el SDK exige una.
        var cliente = new OpenAIClient(new ApiKeyCredential(o.ApiKey ?? "sin-clave"), opciones);
        return ComoChatClient(cliente, o);
    }

    private static IChatClient CrearAzureOpenAI(OpcionesModelo o)
    {
        if (string.IsNullOrWhiteSpace(o.Endpoint))
        {
            throw new InvalidOperationException(
                "Azure OpenAI necesita Modelo:Endpoint, por ejemplo https://mi-recurso.openai.azure.com/openai/v1/");
        }

        var opciones = new OpenAIClientOptions { Endpoint = new Uri(o.Endpoint) };

        // Con clave de API, o con Microsoft Entra ID (recomendado) si no hay clave.
        // El constructor con AuthenticationPolicy está marcado como experimental (OPENAI001) en el SDK de OpenAI.
#pragma warning disable OPENAI001
        OpenAIClient cliente = string.IsNullOrWhiteSpace(o.ApiKey)
            ? new OpenAIClient(
                new BearerTokenPolicy(new DefaultAzureCredential(), "https://ai.azure.com/.default"),
                opciones)
            : new OpenAIClient(new ApiKeyCredential(o.ApiKey), opciones);
#pragma warning restore OPENAI001

        return ComoChatClient(cliente, o);
    }

    // La API Responses está marcada como experimental (OPENAI001) en el SDK de OpenAI para .NET.
#pragma warning disable OPENAI001
    private static IChatClient ComoChatClient(OpenAIClient cliente, OpcionesModelo o) =>
        o.UsarApiResponses
            ? cliente.GetResponsesClient().AsIChatClient(o.Modelo)
            : cliente.GetChatClient(o.Modelo).AsIChatClient();
#pragma warning restore OPENAI001

    private static IChatClient CrearAnthropic(OpcionesModelo o)
    {
        var cliente = new AnthropicClient(new Anthropic.Core.ClientOptions { ApiKey = Requerida(o.ApiKey, "Modelo:ApiKey") });
        return cliente.AsIChatClient(o.Modelo, o.MaxTokensSalida);
    }

    private static IChatClient CrearGemini(OpcionesModelo o)
    {
        var cliente = new Google.GenAI.Client(apiKey: Requerida(o.ApiKey, "Modelo:ApiKey"));
        return cliente.AsIChatClient(o.Modelo);
    }

    private static IChatClient CrearVertexAI(OpcionesModelo o)
    {
        // Usa las credenciales de Google Cloud del equipo (gcloud auth application-default login).
        var cliente = new Google.GenAI.Client(
            vertexAI: true,
            project: Requerida(o.Proyecto, "Modelo:Proyecto"),
            location: o.Region ?? "global");
        return cliente.AsIChatClient(o.Modelo);
    }

    private static IChatClient CrearOllama(OpcionesModelo o) =>
        new OllamaApiClient(new Uri(o.Endpoint ?? "http://localhost:11434"), o.Modelo);

    private static string Requerida(string? valor, string nombre) =>
        string.IsNullOrWhiteSpace(valor)
            ? throw new InvalidOperationException($"Falta el valor de configuración {nombre}.")
            : valor;
}
