using System.Collections.Concurrent;

namespace Labs.Shared.Tienda;

// Dominio simulado de Casa Kilovatio, la tienda ficticia de la guía.
// Lo comparten varios labs para no repetirlo; los datos son inventados.

public enum EstadoPedido { Preparando, EnReparto, Entregado, Cancelado }

public sealed record Pedido(string Numero, string Cliente, string Producto, decimal Importe, EstadoPedido Estado, DateOnly Fecha);

/// <summary>Pedidos en memoria. En una aplicación real sería una base de datos o una API.</summary>
public sealed class RepositorioPedidos
{
    private readonly ConcurrentDictionary<string, Pedido> _pedidos = new(new Dictionary<string, Pedido>
    {
        ["1001"] = new("1001", "cliente-42", "Robot aspirador", 249.90m, EstadoPedido.Preparando, new(2026, 12, 10)),
        ["1002"] = new("1002", "cliente-42", "Cafetera superautomática", 389.00m, EstadoPedido.EnReparto, new(2026, 12, 8)),
        ["1003"] = new("1003", "cliente-42", "Televisor 55\"", 599.00m, EstadoPedido.Entregado, new(2026, 11, 20)),
        ["2001"] = new("2001", "cliente-77", "Freidora de aire", 99.90m, EstadoPedido.Entregado, new(2026, 11, 2)),
    });

    public Pedido? Buscar(string numero) => _pedidos.GetValueOrDefault(numero);

    public IReadOnlyList<Pedido> DelCliente(string cliente) =>
        _pedidos.Values.Where(p => p.Cliente == cliente).OrderBy(p => p.Numero).ToList();

    public void Actualizar(Pedido pedido) => _pedidos[pedido.Numero] = pedido;
}
