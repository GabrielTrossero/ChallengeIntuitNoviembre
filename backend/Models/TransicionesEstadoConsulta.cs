namespace ConsultasPlan.Models;

/// <summary>
/// Máquina de estados de una consulta: define qué cambios de estado son válidos.
/// Cancelado, Atendido e Inasistencia son estados finales.
/// Confirmado es un paso opcional: desde Pendiente se puede atender o registrar
/// la inasistencia sin haber confirmado.
/// </summary>
public static class TransicionesEstadoConsulta
{
    private static readonly Dictionary<EstadoConsulta, EstadoConsulta[]> Permitidas = new()
    {
        [EstadoConsulta.Pendiente] = new[]
        {
            EstadoConsulta.Confirmado,
            EstadoConsulta.Cancelado,
            EstadoConsulta.Atendido,
            EstadoConsulta.Inasistencia
        },
        [EstadoConsulta.Confirmado] = new[]
        {
            EstadoConsulta.Cancelado,
            EstadoConsulta.Atendido,
            EstadoConsulta.Inasistencia
        },
        [EstadoConsulta.Cancelado] = Array.Empty<EstadoConsulta>(),
        [EstadoConsulta.Atendido] = Array.Empty<EstadoConsulta>(),
        [EstadoConsulta.Inasistencia] = Array.Empty<EstadoConsulta>()
    };

    public static IReadOnlyList<EstadoConsulta> Siguientes(EstadoConsulta actual) =>
        Permitidas.TryGetValue(actual, out var siguientes) ? siguientes : Array.Empty<EstadoConsulta>();

    public static bool EsPermitida(EstadoConsulta desde, EstadoConsulta hacia) =>
        Siguientes(desde).Contains(hacia);
}
