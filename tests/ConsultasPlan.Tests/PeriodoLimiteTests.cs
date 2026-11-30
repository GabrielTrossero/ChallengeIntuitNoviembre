using ConsultasPlan.Models;

namespace ConsultasPlan.Tests;

public class PeriodoLimiteTests
{
    [Theory]
    [InlineData(2026, 1, 1, 0, 0)]
    [InlineData(2026, 6, 15, 12, 0)]
    [InlineData(2026, 12, 31, 23, 59)]
    public void Ventana_Anual_EsElAnioCalendarioDeLaFecha(int anio, int mes, int dia, int hora, int minuto)
    {
        var ventana = PeriodoLimite.Anual.Ventana(new DateTime(anio, mes, dia, hora, minuto, 0));

        Assert.Equal((new DateTime(2026, 1, 1), new DateTime(2027, 1, 1)), ventana);
    }

    [Theory]
    [InlineData(2026, 1, 1, 2026, 1, 2026, 2)]
    [InlineData(2026, 1, 31, 2026, 1, 2026, 2)]
    [InlineData(2026, 12, 31, 2026, 12, 2027, 1)]
    [InlineData(2028, 2, 29, 2028, 2, 2028, 3)]
    [InlineData(2026, 4, 30, 2026, 4, 2026, 5)]
    public void Ventana_Mensual_EsElMesCalendarioDeLaFecha(
        int anio, int mes, int dia, int anioDesde, int mesDesde, int anioHasta, int mesHasta)
    {
        var ventana = PeriodoLimite.Mensual.Ventana(new DateTime(anio, mes, dia, 23, 59, 59));

        Assert.Equal((new DateTime(anioDesde, mesDesde, 1), new DateTime(anioHasta, mesHasta, 1)), ventana);
    }
}
