using System.ComponentModel;
using Labs.Shared.Tienda;
using Microsoft.SemanticKernel;

namespace Lab19.MigracionSk;

/// <summary>
/// ANTES: el plugin de Semantic Kernel tal como estaría en una aplicación existente. No se toca: en la fase de
/// coexistencia, el agente de Agent Framework lo usa tal cual.
/// </summary>
public sealed class PluginPedidos(RepositorioPedidos repositorio, string cliente)
{
    [KernelFunction("consultar_pedido"), Description("Consulta el estado de un pedido del cliente.")]
    public string ConsultarPedido([Description("Número del pedido, por ejemplo 1001")] string numeroPedido) =>
        repositorio.Buscar(numeroPedido) is { } p && p.Cliente == cliente
            ? $"Pedido {p.Numero}: {p.Producto}, {p.Estado}."
            : $"No hay ningún pedido {numeroPedido} a tu nombre.";

    [KernelFunction("listar_mis_pedidos"), Description("Lista los pedidos del cliente.")]
    public string ListarMisPedidos() =>
        string.Join("; ", repositorio.DelCliente(cliente).Select(p => $"{p.Numero} ({p.Estado})"));
}

/// <summary>ANTES: un filtro de Semantic Kernel que registra cada función invocada (auditoría).</summary>
public sealed class FiltroAuditoria : IFunctionInvocationFilter
{
    public List<string> Registro { get; } = [];

    public async Task OnFunctionInvocationAsync(FunctionInvocationContext context, Func<FunctionInvocationContext, Task> next)
    {
        Registro.Add($"{context.Function.PluginName}.{context.Function.Name}");
        await next(context);
    }
}
