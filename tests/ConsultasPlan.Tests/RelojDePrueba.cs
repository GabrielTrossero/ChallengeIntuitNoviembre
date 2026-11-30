using Microsoft.Extensions.Time.Testing;

namespace ConsultasPlan.Tests;

// Reloj fijo con la zona del negocio: los tests no dependen de la fecha ni de la zona
// horaria de la máquina donde corren.
public static class RelojDePrueba
{
    public static readonly TimeZoneInfo ZonaNegocio =
        TimeZoneInfo.FindSystemTimeZoneById("America/Argentina/Buenos_Aires");

    // Instante UTC: sirve para simular un servidor cuya hora no coincide con la del negocio.
    public static FakeTimeProvider EnUtc(DateTime utc)
    {
        var reloj = new FakeTimeProvider(new DateTimeOffset(utc, TimeSpan.Zero));
        reloj.SetLocalTimeZone(ZonaNegocio);
        return reloj;
    }

    public static FakeTimeProvider EnHoraNegocio(DateTime horaNegocio) =>
        EnUtc(TimeZoneInfo.ConvertTimeToUtc(horaNegocio, ZonaNegocio));
}
