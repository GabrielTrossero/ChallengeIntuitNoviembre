namespace ConsultasPlan.Models;

public enum PeriodoLimite
{
    Anual,
    Mensual
}

public static class PeriodoLimiteExtensions
{
    public static string Descripcion(this PeriodoLimite periodo) => periodo switch
    {
        PeriodoLimite.Anual => "por año",
        PeriodoLimite.Mensual => "por mes",
        _ => throw new ArgumentOutOfRangeException(nameof(periodo), periodo, null)
    };

    // Año o mes calendario que contiene la fecha, como [Desde, Hasta): Hasta es el primer
    // instante del período siguiente, así una consulta a las 23:59 del último día queda adentro.
    public static (DateTime Desde, DateTime Hasta) Ventana(this PeriodoLimite periodo, DateTime fecha)
    {
        var desde = periodo switch
        {
            PeriodoLimite.Anual => new DateTime(fecha.Year, 1, 1),
            PeriodoLimite.Mensual => new DateTime(fecha.Year, fecha.Month, 1),
            _ => throw new ArgumentOutOfRangeException(nameof(periodo), periodo, null)
        };
        var hasta = periodo == PeriodoLimite.Anual ? desde.AddYears(1) : desde.AddMonths(1);
        return (desde, hasta);
    }
}
