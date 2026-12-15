using System.ComponentModel;
using Labs.Shared.Tienda;

namespace Lab05.Sesiones;

/// <summary>Herramientas de solo consulta. El cliente se fija al crear la clase, nunca lo decide el modelo.</summary>
public sealed class HerramientasConsulta(RepositorioPedidos repositorio, string cliente)
{
    [Description("Lista los pedidos del cliente con su número, producto, importe, estado y fecha.")]
    public IReadOnlyList<Pedido> ListarMisPedidos() => repositorio.DelCliente(cliente);
}
