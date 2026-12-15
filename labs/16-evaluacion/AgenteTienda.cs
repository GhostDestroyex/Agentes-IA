using System.ComponentModel;
using Labs.Shared.Tienda;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace Lab16.Evaluacion;

/// <summary>El agente que se evalúa: el asistente con las herramientas de consulta de pedidos.</summary>
public static class AgenteTienda
{
    public const string Instrucciones = """
        Eres el asistente de Casa Kilovatio, una tienda online. Usa las herramientas para consultar los pedidos
        del cliente; no supongas su estado. Si te preguntan algo que no tiene que ver con la tienda, dilo con
        amabilidad y no uses herramientas. Responde breve y en español.
        """;

    public static IList<AITool> Herramientas(RepositorioPedidos pedidos, string cliente)
    {
        [Description("Devuelve el estado de un pedido del cliente.")]
        string ConsultarPedido([Description("Número del pedido")] string numeroPedido) =>
            pedidos.Buscar(numeroPedido) is { } p && p.Cliente == cliente
                ? $"Pedido {p.Numero}: {p.Producto}, {p.Estado}."
                : $"No existe el pedido {numeroPedido}.";

        [Description("Lista los pedidos del cliente.")]
        string ListarMisPedidos() =>
            string.Join("; ", pedidos.DelCliente(cliente).Select(p => $"{p.Numero} {p.Producto} ({p.Estado})"));

        return [AIFunctionFactory.Create(ConsultarPedido, "consultar_pedido"), AIFunctionFactory.Create(ListarMisPedidos, "listar_mis_pedidos")];
    }

    public static AIAgent Crear(IChatClient modelo, IList<AITool> herramientas) =>
        modelo.AsAIAgent(name: "AsistenteCasaKilovatio", instructions: Instrucciones, tools: herramientas);
}
