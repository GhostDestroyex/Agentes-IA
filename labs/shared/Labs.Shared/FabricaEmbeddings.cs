using System.ClientModel;
using System.ClientModel.Primitives;
using Azure.Identity;
using Microsoft.Extensions.AI;
using OllamaSharp;
using OpenAI;

namespace Labs.Shared;

/// <summary>
/// Crea un <see cref="IEmbeddingGenerator{TInput, TEmbedding}"/> para el proveedor configurado.
/// Igual que <see cref="FabricaChatClient"/>, es el único punto que conoce los SDK de cada proveedor.
/// </summary>
public static class FabricaEmbeddings
{
    public static IEmbeddingGenerator<string, Embedding<float>> Crear(OpcionesEmbeddings e, OpcionesModelo modelo)
    {
        if (string.IsNullOrWhiteSpace(e.Modelo))
        {
            throw new InvalidOperationException(
                "Falta el modelo de embeddings (Embeddings:Modelo). Consulta labs/README.md para configurarlo.");
        }

        Proveedor proveedor = e.Proveedor ?? modelo.Proveedor;

        // Si no se indica otra cosa, se reutilizan la clave y la dirección del modelo de chat,
        // pero solo cuando el proveedor es el mismo.
        bool mismoProveedor = proveedor == modelo.Proveedor;
        string? apiKey = e.ApiKey ?? (mismoProveedor ? modelo.ApiKey : null);
        string? endpoint = e.Endpoint ?? (mismoProveedor ? modelo.Endpoint : null);

        return proveedor switch
        {
            Proveedor.OpenAI => new OpenAIClient(
                    new ApiKeyCredential(apiKey ?? "sin-clave"),
                    endpoint is null ? new OpenAIClientOptions() : new OpenAIClientOptions { Endpoint = new Uri(endpoint) })
                .GetEmbeddingClient(e.Modelo).AsIEmbeddingGenerator(),
            Proveedor.AzureOpenAI => CrearAzure(e.Modelo, apiKey, endpoint),
            Proveedor.Gemini => new Google.GenAI.Client(apiKey: apiKey).AsIEmbeddingGenerator(e.Modelo),
            Proveedor.VertexAI => new Google.GenAI.Client(
                    vertexAI: true,
                    project: e.Proyecto ?? modelo.Proyecto,
                    location: e.Region ?? modelo.Region ?? "global")
                .AsIEmbeddingGenerator(e.Modelo),
            Proveedor.Ollama => new OllamaApiClient(new Uri(endpoint ?? "http://localhost:11434"), e.Modelo),
            Proveedor.Anthropic => throw new NotSupportedException(
                "Anthropic no ofrece modelos de embeddings. Configura Embeddings:Proveedor con otro proveedor " +
                "(por ejemplo Ollama con nomic-embed-text, o OpenAI) y su clave en Embeddings:ApiKey."),
            _ => throw new NotSupportedException($"Proveedor no admitido: {proveedor}"),
        };
    }

    private static IEmbeddingGenerator<string, Embedding<float>> CrearAzure(string modelo, string? apiKey, string? endpoint)
    {
        var opciones = new OpenAIClientOptions
        {
            Endpoint = new Uri(endpoint ?? throw new InvalidOperationException("Azure OpenAI necesita un endpoint.")),
        };

#pragma warning disable OPENAI001 // constructor con AuthenticationPolicy, experimental en el SDK de OpenAI
        OpenAIClient cliente = string.IsNullOrWhiteSpace(apiKey)
            ? new OpenAIClient(new BearerTokenPolicy(new DefaultAzureCredential(), "https://ai.azure.com/.default"), opciones)
            : new OpenAIClient(new ApiKeyCredential(apiKey), opciones);
#pragma warning restore OPENAI001

        return cliente.GetEmbeddingClient(modelo).AsIEmbeddingGenerator();
    }
}
