using System.ComponentModel;
using Labs.Shared.Tienda;
using Microsoft.Extensions.AI;

namespace Lab19.MigracionSk;

/// <summary>
/// DESPUÉS: las mismas herramientas sin Semantic Kernel. Los métodos no necesitan atributos: el nombre se da al crear
/// la función y la descripción sale de <see cref="DescriptionAttribute"/>.
/// </summary>
public sealed class HerramientasPedidos(RepositorioPedidos repositorio, string cliente)
{
    [Description("Consulta el estado de un pedido del cliente.")]
    public string ConsultarPedido([Description("Número del pedido, por ejemplo 1001")] string numeroPedido) =>
        repositorio.Buscar(numeroPedido) is { } p && p.Cliente == cliente
            ? $"Pedido {p.Numero}: {p.Producto}, {p.Estado}."
            : $"No hay ningún pedido {numeroPedido} a tu nombre.";

    [Description("Lista los pedidos del cliente.")]
    public string ListarMisPedidos() =>
        string.Join("; ", repositorio.DelCliente(cliente).Select(p => $"{p.Numero} ({p.Estado})"));

    public IList<AITool> Crear() =>
    [
        AIFunctionFactory.Create(ConsultarPedido, "consultar_pedido"),
        AIFunctionFactory.Create(ListarMisPedidos, "listar_mis_pedidos"),
    ];
}
