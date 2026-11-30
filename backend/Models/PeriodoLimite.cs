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
}
