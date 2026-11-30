namespace ConsultasPlan.Services;

// Las fechas de los turnos llegan sin zona y significan hora del negocio. Fijar la zona
// acá hace que GetLocalNow() las compare bien aunque el servidor corra en otra zona
// (por ejemplo, UTC en la nube); GetUtcNow() sigue en UTC para las fechas de auditoría.
public sealed class TimeProviderNegocio : TimeProvider
{
    private readonly TimeZoneInfo _zonaNegocio;

    public TimeProviderNegocio(TimeZoneInfo zonaNegocio)
    {
        _zonaNegocio = zonaNegocio;
    }

    public override TimeZoneInfo LocalTimeZone => _zonaNegocio;
}
