using System.ComponentModel;
using Labs.Shared.Tienda;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Lab08.McpServidor;

/// <summary>
/// Herramientas de pedidos publicadas por MCP. Cualquier cliente MCP (un agente de .NET, un editor de código,
/// un asistente de escritorio…) puede descubrirlas y usarlas.
/// </summary>
[McpServerToolType]
public sealed class HerramientasPedidosMcp(RepositorioPedidos repositorio)
{
    [McpServerTool(ReadOnly = true, Idempotent = true), Description("Lista los pedidos del cliente con su número, producto, importe y estado.")]
    public IReadOnlyList<Pedido> ListarMisPedidos(RequestContext<CallToolRequestParams> contexto) =>
        repositorio.DelCliente(Cliente(contexto));

    [McpServerTool(ReadOnly = true, Idempotent = true), Description("Devuelve el estado de un pedido del cliente.")]
    public string ConsultarPedido([Description("Número del pedido, por ejemplo 1001")] string numeroPedido, RequestContext<CallToolRequestParams> contexto)
    {
        Pedido? pedido = repositorio.Buscar(numeroPedido);
        return pedido is null || pedido.Cliente != Cliente(contexto)
            ? $"No existe ningún pedido {numeroPedido} de este cliente."
            : $"Pedido {pedido.Numero}: {pedido.Producto}, {pedido.Importe:0.00} €, estado {pedido.Estado}.";
    }

    [McpServerTool(Destructive = true), Description("Cancela un pedido en preparación. Pide confirmación al usuario antes de hacerlo.")]
    public async Task<string> CancelarPedido(
        [Description("Número del pedido que se va a cancelar")] string numeroPedido,
        McpServer servidor,
        RequestContext<CallToolRequestParams> contexto,
        CancellationToken ct)
    {
        Pedido? pedido = repositorio.Buscar(numeroPedido);
        if (pedido is null || pedido.Cliente != Cliente(contexto))
        {
            return $"No existe ningún pedido {numeroPedido} de este cliente.";
        }

        if (pedido.Estado != EstadoPedido.Preparando)
        {
            return $"El pedido {numeroPedido} no se puede cancelar porque está en estado {pedido.Estado}.";
        }

        // El servidor pide confirmación directamente a la persona (elicitation), sin pasar por el modelo.
        ElicitResult? confirmacion = await PedirConfirmacionAsync(
            servidor, contexto, $"¿Confirmas la cancelación del pedido {pedido.Numero} ({pedido.Producto}, {pedido.Importe:0.00} €)?", ct);

        if (confirmacion is null)
        {
            return "Este cliente MCP no permite pedir confirmación al usuario, así que no se ha cancelado nada.";
        }

        bool confirmado = confirmacion.IsAccepted
            && confirmacion.Content?.TryGetValue("confirmar", out var valor) == true
            && valor.ValueKind == System.Text.Json.JsonValueKind.True;

        if (!confirmado)
        {
            return $"El usuario no ha confirmado la cancelación del pedido {numeroPedido}.";
        }

        repositorio.Actualizar(pedido with { Estado = EstadoPedido.Cancelado });
        return $"Pedido {numeroPedido} cancelado. Se reembolsarán {pedido.Importe:0.00} € en 3-5 días.";
    }

    private static async Task<ElicitResult?> PedirConfirmacionAsync(
        McpServer servidor, RequestContext<CallToolRequestParams> contexto, string mensaje, CancellationToken ct)
    {
        var peticion = new ElicitRequestParams
        {
            Message = mensaje,
            RequestedSchema = new()
            {
                Properties = { ["confirmar"] = new ElicitRequestParams.BooleanSchema { Title = "Confirmar", Default = false } },
                Required = ["confirmar"],
            },
        };

        // Especificación 2026-07-28 (sin estado): el servidor devuelve "necesito datos" y el cliente
        // repite la llamada con la respuesta (MRTR, peticiones de varias vueltas).
        if (servidor.IsMrtrSupported)
        {
            if (contexto.Params?.InputResponses?.TryGetValue("confirmacion", out InputResponse? respuesta) == true)
            {
                return respuesta.Deserialize(InputResponse.ElicitResultJsonTypeInfo);
            }

            throw new InputRequiredException(
                new Dictionary<string, InputRequest> { ["confirmacion"] = InputRequest.ForElicitation(peticion) });
        }

        // Clientes con versiones anteriores del protocolo en conexiones con estado (por ejemplo, stdio).
        if (servidor.ClientCapabilities?.Elicitation is not null)
        {
            return await servidor.ElicitAsync(peticion, ct);
        }

        return null;
    }

    // La identidad sale del usuario autenticado de la petición (contexto.User), nunca de un parámetro que rellena
    // el modelo. En el lab no hay autenticación, así que se usa un cliente de demostración; con OAuth, sería la
    // claim "sub" del token.
    private static string Cliente(RequestContext<CallToolRequestParams> contexto) =>
        contexto.User?.FindFirst("sub")?.Value ?? "cliente-42";
}
