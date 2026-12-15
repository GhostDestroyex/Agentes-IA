using System.ComponentModel;

namespace Lab04.HerramientasAprobacion;

public enum EstadoPedido { Preparando, EnReparto, Entregado, Cancelado }

public sealed record Pedido(string Numero, string Cliente, string Producto, decimal Importe, EstadoPedido Estado);

/// <summary>Almacén de pedidos en memoria. En una aplicación real sería una base de datos o una API.</summary>
public sealed class RepositorioPedidos
{
    private readonly Dictionary<string, Pedido> _pedidos = new()
    {
        ["1001"] = new("1001", "cliente-42", "Robot aspirador", 249.90m, EstadoPedido.Preparando),
        ["1002"] = new("1002", "cliente-42", "Cafetera superautomática", 389.00m, EstadoPedido.EnReparto),
        ["1003"] = new("1003", "cliente-42", "Televisor 55\"", 599.00m, EstadoPedido.Entregado),
    };

    public Pedido? Buscar(string numero) => _pedidos.GetValueOrDefault(numero);

    public IEnumerable<Pedido> DelCliente(string cliente) => _pedidos.Values.Where(p => p.Cliente == cliente);

    public void Actualizar(Pedido pedido) => _pedidos[pedido.Numero] = pedido;
}

/// <summary>
/// Herramientas que el modelo puede usar. Son métodos normales de una clase registrada en DI:
/// reciben sus dependencias por constructor, como cualquier otro servicio.
/// </summary>
public sealed class HerramientasPedidos(RepositorioPedidos repositorio, ClienteActual cliente)
{
    [Description("Lista los pedidos del cliente que está conversando, con su número, producto, importe y estado.")]
    public IEnumerable<Pedido> ListarMisPedidos() => repositorio.DelCliente(cliente.Id);

    [Description("Devuelve el estado de un pedido del cliente. Usa antes ListarMisPedidos si no sabes el número.")]
    public string ConsultarPedido([Description("Número del pedido, por ejemplo 1001")] string numeroPedido)
    {
        Pedido? pedido = repositorio.Buscar(numeroPedido);

        // Mensajes de error claros: el modelo los lee y puede corregirse o explicárselo al cliente.
        if (pedido is null || pedido.Cliente != cliente.Id)
        {
            return $"No existe ningún pedido {numeroPedido} de este cliente.";
        }

        return $"Pedido {pedido.Numero}: {pedido.Producto}, {pedido.Importe:0.00} €, estado {pedido.Estado}.";
    }

    [Description("Cancela un pedido del cliente. Solo se pueden cancelar pedidos en preparación. Es irreversible.")]
    public string CancelarPedido([Description("Número del pedido que se va a cancelar")] string numeroPedido)
    {
        Pedido? pedido = repositorio.Buscar(numeroPedido);
        if (pedido is null || pedido.Cliente != cliente.Id)
        {
            return $"No existe ningún pedido {numeroPedido} de este cliente.";
        }

        // Las reglas de negocio se comprueban en el código, nunca se confían al modelo.
        if (pedido.Estado != EstadoPedido.Preparando)
        {
            return $"El pedido {numeroPedido} no se puede cancelar porque está en estado {pedido.Estado}.";
        }

        repositorio.Actualizar(pedido with { Estado = EstadoPedido.Cancelado });
        return $"Pedido {numeroPedido} cancelado. Se reembolsarán {pedido.Importe:0.00} € en 3-5 días.";
    }
}

/// <summary>Identidad del cliente autenticado. Nunca se toma de lo que diga el modelo.</summary>
public sealed record ClienteActual(string Id);
