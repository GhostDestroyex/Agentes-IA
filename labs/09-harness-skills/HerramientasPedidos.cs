using System.ComponentModel;
using Labs.Shared.Tienda;

namespace Lab09.HarnessSkills;

/// <summary>Herramientas de consulta de pedidos para un cliente concreto.</summary>
public sealed class HerramientasPedidos(RepositorioPedidos repositorio, string cliente)
{
    [Description("Devuelve un pedido del cliente: producto, importe, estado y fecha de compra.")]
    public string ConsultarPedido([Description("Número del pedido, por ejemplo 1003")] string numeroPedido)
    {
        Pedido? pedido = repositorio.Buscar(numeroPedido);
        return pedido is null || pedido.Cliente != cliente
            ? $"No existe ningún pedido {numeroPedido} de este cliente."
            : $"Pedido {pedido.Numero}: {pedido.Producto}, {pedido.Importe:0.00} €, estado {pedido.Estado}, comprado el {pedido.Fecha:yyyy-MM-dd}.";
    }
}
