using System.ComponentModel;
using Labs.Shared.Tienda;
using Microsoft.Extensions.AI;

namespace Lab13.AguiBlazor;

/// <summary>Herramientas del agente. Se ejecutan en el servidor; la interfaz solo ve que se llaman y, si hace falta, las aprueba.</summary>
public sealed class HerramientasTienda(RepositorioPedidos repositorio)
{
    // En una aplicación real, el cliente sale de la identidad del usuario autenticado (documentos 04 y 17).
    private const string Cliente = "cliente-42";

    [Description("Devuelve el producto, el importe y el estado de un pedido del cliente.")]
    public string ConsultarPedido([Description("Número del pedido, por ejemplo 1001")] string numeroPedido) =>
        repositorio.Buscar(numeroPedido) is { Cliente: Cliente } p
            ? $"Pedido {p.Numero}: {p.Producto}, {p.Importe:0.00} €, estado {p.Estado}."
            : $"No existe ningún pedido {numeroPedido} de este cliente.";

    [Description("Cancela un pedido del cliente. Solo se pueden cancelar pedidos en preparación. Es irreversible.")]
    public string CancelarPedido([Description("Número del pedido que se va a cancelar")] string numeroPedido)
    {
        if (repositorio.Buscar(numeroPedido) is not { Cliente: Cliente } p)
        {
            return $"No existe ningún pedido {numeroPedido} de este cliente.";
        }

        if (p.Estado != EstadoPedido.Preparando)
        {
            return $"El pedido {numeroPedido} no se puede cancelar porque está en estado {p.Estado}.";
        }

        repositorio.Actualizar(p with { Estado = EstadoPedido.Cancelado });
        return $"Pedido {numeroPedido} cancelado. Se reembolsarán {p.Importe:0.00} € en 3-5 días.";
    }

    /// <summary>
    /// Herramientas del servidor. La confirmación de la cancelación la pide la interfaz con una herramienta propia
    /// (ConfirmarAccion, ver Chat.razor). Es una ayuda para el usuario, no un control de seguridad: ver docs/13.
    /// </summary>
    public IList<AITool> Crear() =>
    [
        AIFunctionFactory.Create(ConsultarPedido),
        AIFunctionFactory.Create(CancelarPedido),
    ];
}
