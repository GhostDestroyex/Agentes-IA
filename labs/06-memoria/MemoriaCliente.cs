using System.ComponentModel;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace Lab06.Memoria;

/// <summary>
/// Proveedor de contexto con memoria a largo plazo.
/// <list type="bullet">
/// <item>Antes de cada llamada al modelo, añade a las instrucciones lo que se recuerda del cliente.</item>
/// <item>Después de cada respuesta, pide a un modelo que extraiga hechos duraderos y los guarda.</item>
/// </list>
/// Una misma instancia atiende a todas las sesiones del agente; lo propio de cada sesión
/// (a qué cliente pertenece) se guarda en la propia sesión con <see cref="ProviderSessionState{TState}"/>.
/// </summary>
public sealed class MemoriaCliente(AlmacenRecuerdos almacen, IChatClient extractor) : AIContextProvider
{
    private readonly ProviderSessionState<EstadoSesion> _estado =
        new(_ => new EstadoSesion(), stateKey: nameof(MemoriaCliente));

    /// <summary>Claves que este proveedor usa en el estado de la sesión.</summary>
    public override IReadOnlyList<string> StateKeys => [_estado.StateKey];

    /// <summary>Liga la sesión a un cliente. Lo llama la aplicación, con la identidad autenticada.</summary>
    public void AsignarCliente(AgentSession sesion, string cliente) =>
        _estado.SaveState(sesion, new EstadoSesion { Cliente = cliente });

    protected override async ValueTask<AIContext> ProvideAIContextAsync(InvokingContext contexto, CancellationToken ct = default)
    {
        string? cliente = _estado.GetOrInitializeState(contexto.Session).Cliente;
        if (cliente is null)
        {
            return new AIContext();
        }

        List<Recuerdo> recuerdos = await almacen.LeerAsync(cliente, ct);
        if (recuerdos.Count == 0)
        {
            return new AIContext();
        }

        // Se añade como instrucciones, no como mensajes: no se guarda en el historial de la conversación.
        return new AIContext
        {
            Instructions = "Esto es lo que sabes del cliente por conversaciones anteriores " +
                           "(úsalo solo si es relevante y no lo repitas sin motivo):\n- " +
                           string.Join("\n- ", recuerdos.Select(r => r.Texto)),
        };
    }

    protected override async ValueTask StoreAIContextAsync(InvokedContext contexto, CancellationToken ct = default)
    {
        string? cliente = _estado.GetOrInitializeState(contexto.Session).Cliente;
        if (cliente is null || contexto.InvokeException is not null)
        {
            return;
        }

        // Solo se analizan los mensajes de la persona en este turno.
        string dicho = string.Join("\n", contexto.RequestMessages.Where(m => m.Role == ChatRole.User).Select(m => m.Text));
        if (string.IsNullOrWhiteSpace(dicho))
        {
            return;
        }

        ChatResponse<HechosExtraidos> extraccion = await extractor.GetResponseAsync<HechosExtraidos>(
            [
                new(ChatRole.System, """
                    Extraes hechos duraderos sobre un cliente de una tienda online a partir de lo que escribe:
                    preferencias (horarios de entrega, forma de contacto, marcas), datos de su hogar relevantes
                    para recomendar productos, o problemas recurrentes. Ignora lo que solo importa en esta
                    conversación. NUNCA extraigas datos de pago, contraseñas, documentos de identidad, datos de
                    salud ni otros datos sensibles. Si no hay nada que recordar, devuelve una lista vacía.
                    """),
                new(ChatRole.User, dicho),
            ],
            cancellationToken: ct);

        if (extraccion.TryGetResult(out HechosExtraidos? hechos) && hechos.Hechos.Count > 0)
        {
            await almacen.AnadirAsync(cliente, hechos.Hechos, ct);
        }
    }

    public sealed class EstadoSesion
    {
        public string? Cliente { get; set; }
    }

    public sealed record HechosExtraidos(
        [property: Description("Hechos duraderos, cada uno en una frase corta en tercera persona")] List<string> Hechos);
}
