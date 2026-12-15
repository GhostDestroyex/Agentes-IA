using System.ComponentModel;
using System.Globalization;
using Microsoft.Agents.AI;

namespace Lab09.HarnessSkills;

/// <summary>
/// Una skill definida en código. Las instrucciones, los recursos y los scripts viven en la clase:
/// se versionan y prueban con el resto de la aplicación, y los scripts se ejecutan en el mismo proceso.
/// </summary>
public sealed class SkillGarantia : AgentClassSkill<SkillGarantia>
{
    public override AgentSkillFrontmatter Frontmatter { get; } = new(
        "garantia",
        "Calcula si un producto de Casa Kilovatio sigue en garantía y explica cómo reclamarla. Úsala con productos averiados o defectuosos.");

    protected override string Instructions => """
        # Garantía

        1. Consulta el pedido para conocer la fecha de compra.
        2. Ejecuta el script `calcular-fin-garantia` con esa fecha: no calcules las fechas tú.
        3. Si está en garantía, explica los pasos del recurso `como-reclamar`.
        4. Si no lo está, dilo con claridad y ofrece el servicio técnico de pago.
        """;

    [AgentSkillResource("como-reclamar")]
    [Description("Pasos para reclamar la garantía.")]
    public static string ComoReclamar =>
        "Desde «Mis pedidos», elige el producto y pulsa «Reclamar garantía». Describe la avería y adjunta una foto. " +
        "Recogemos el producto sin coste y lo reparamos o sustituimos en un máximo de 15 días laborables.";

    [AgentSkillScript("calcular-fin-garantia")]
    [Description("Calcula la fecha de fin de la garantía (3 años) a partir de la fecha de compra (aaaa-mm-dd).")]
    public static string CalcularFinGarantia(string fechaCompra)
    {
        if (!DateOnly.TryParseExact(fechaCompra, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly compra))
        {
            return "Fecha no válida. Usa el formato aaaa-mm-dd.";
        }

        DateOnly fin = compra.AddYears(3);
        DateOnly hoy = DateOnly.FromDateTime(DateTime.Today);
        return fin >= hoy
            ? $"En garantía hasta el {fin:yyyy-MM-dd} (quedan {fin.DayNumber - hoy.DayNumber} días)."
            : $"La garantía terminó el {fin:yyyy-MM-dd}.";
    }
}
