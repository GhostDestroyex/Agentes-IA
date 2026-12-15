namespace Lab10.WorkflowGrafo;

// Los mensajes que viajan por el workflow. Cada ejecutor declara qué tipo recibe y qué tipo envía,
// y las aristas solo conectan tipos compatibles.

/// <summary>Lo que pide el cliente: entrada del workflow.</summary>
public sealed record SolicitudDevolucion(string Pedido, string Producto, decimal Importe, int DiasDesdeEntrega, string Motivo);

/// <summary>Resultado de comprobar el plazo.</summary>
public sealed record Evaluacion(SolicitudDevolucion Solicitud, bool DentroDePlazo);

/// <summary>Lo que se pregunta al supervisor (sale del workflow por el puerto de petición).</summary>
public sealed record PeticionAprobacion(string Pedido, string Producto, decimal Importe, string Motivo);

/// <summary>Lo que responde el supervisor (entra al workflow por el puerto de petición).</summary>
public sealed record DecisionSupervisor(bool Aprobada, string Comentario);

/// <summary>La decisión final sobre la devolución.</summary>
public sealed record Resolucion(SolicitudDevolucion Solicitud, bool Aprobada, string Motivo);
