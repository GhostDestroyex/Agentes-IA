namespace Lab11.Durable;

/// <summary>Entrada de la orquestación. PlazoPaquete es cuánto se espera a que el paquete llegue al almacén.</summary>
public sealed record SolicitudDevolucion(string Pedido, string Producto, decimal Importe, string Motivo, TimeSpan PlazoPaquete);

/// <summary>Evento externo: el almacén ha recibido el paquete y describe cómo llega.</summary>
public sealed record PaqueteRecibido(string NotaAlmacen);

/// <summary>Evento externo: la decisión del supervisor.</summary>
public sealed record DecisionSupervisor(bool Aprobada, string Comentario);

/// <summary>Respuesta estructurada del agente inspector.</summary>
public sealed record Inspeccion(bool Apto, string Motivo);

/// <summary>Resultado final de la orquestación.</summary>
public sealed record ResultadoDevolucion(string Pedido, string Estado, string Detalle);

/// <summary>Nombres compartidos entre la orquestación y quien le envía eventos.</summary>
public static class Eventos
{
    public const string PaqueteRecibido = "PaqueteRecibido";
    public const string DecisionSupervisor = "DecisionSupervisor";
}
