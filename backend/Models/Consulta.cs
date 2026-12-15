using System.ComponentModel.DataAnnotations.Schema;
using ConsultasPlan.Services;

namespace ConsultasPlan.Models;

public class Consulta
{
    public int Id { get; set; }
    public int? AfiliadoId { get; set; }
    public Afiliado? Afiliado { get; set; }
    public int ProfesionalId { get; set; }
    public Profesional? Profesional { get; set; }
    public DateTime FechaHora { get; set; }

    // Sin setter público: el estado solo cambia con los métodos de abajo, que aplican las reglas.
    public EstadoConsulta Estado { get; private set; } = EstadoConsulta.Pendiente;

    public ModalidadConsulta Modalidad { get; set; }
    public DateTime FechaCreacion { get; set; }
    public string Motivo { get; set; } = string.Empty;

    // Solo según el estado (máquina de estados). Se mantiene por compatibilidad: el frontend usa
    // AccionesDisponibles, que además considera la fecha.
    [NotMapped]
    public IReadOnlyList<EstadoConsulta> TransicionesPermitidas =>
        TransicionesEstadoConsulta.Siguientes(Estado);

    // Lo que se puede ejecutar ahora: estado y fecha. La calcula el servicio con la hora del
    // negocio (la entidad no conoce el reloj); hasta entonces es null.
    [NotMapped]
    public IReadOnlyList<EstadoConsulta>? AccionesDisponibles { get; private set; }

    // "ahora" llega como parámetro, en hora del negocio (la misma referencia que FechaHora):
    // la entidad no depende del reloj y se prueba sin infraestructura.
    public Resultado Confirmar(DateTime ahora) =>
        CambiarEstado(EstadoConsulta.Confirmado, () => RechazoConfirmar(ahora));

    public Resultado Cancelar(DateTime ahora, int horasMinimasCancelacion) =>
        CambiarEstado(EstadoConsulta.Cancelado, () => RechazoCancelar(ahora, horasMinimasCancelacion));

    public Resultado MarcarInasistencia(DateTime ahora) =>
        CambiarEstado(EstadoConsulta.Inasistencia, () => RechazoInasistencia(ahora));

    public Resultado RegistrarAtencion(DateTime ahora) =>
        CambiarEstado(EstadoConsulta.Atendido, () => RechazoAtencion(ahora));

    // Usa las mismas reglas que las acciones: lo que se ofrece es exactamente lo que se puede ejecutar.
    public void CalcularAccionesDisponibles(DateTime ahora, int horasMinimasCancelacion)
    {
        AccionesDisponibles = TransicionesEstadoConsulta.Siguientes(Estado)
            .Where(destino => RechazoPorFecha(destino, ahora, horasMinimasCancelacion) == null)
            .ToList();
    }

    // La regla de la máquina de estados va primero: si la transición no está permitida,
    // ese es el error que corresponde informar aunque la fecha tampoco sea válida.
    private Resultado CambiarEstado(EstadoConsulta destino, Func<string?> validarFecha)
    {
        if (!TransicionesEstadoConsulta.EsPermitida(Estado, destino))
            return Falla.ReglaNegocio($"No se puede pasar una consulta en estado {Estado} a {destino}.");

        var error = validarFecha();
        if (error != null) return Falla.ReglaNegocio(error);

        Estado = destino;
        return Resultado.Exito();
    }

    private string? RechazoPorFecha(EstadoConsulta destino, DateTime ahora, int horasMinimasCancelacion) =>
        destino switch
        {
            EstadoConsulta.Confirmado => RechazoConfirmar(ahora),
            EstadoConsulta.Cancelado => RechazoCancelar(ahora, horasMinimasCancelacion),
            EstadoConsulta.Inasistencia => RechazoInasistencia(ahora),
            EstadoConsulta.Atendido => RechazoAtencion(ahora),
            _ => throw new ArgumentOutOfRangeException(nameof(destino), destino, "No es el destino de una acción.")
        };

    private string? RechazoConfirmar(DateTime ahora) =>
        FechaHora <= ahora
            ? "No se puede confirmar una consulta cuya fecha ya pasó."
            : null;

    private string? RechazoCancelar(DateTime ahora, int horasMinimasCancelacion) =>
        FechaHora - ahora < TimeSpan.FromHours(horasMinimasCancelacion)
            ? $"No se puede cancelar con menos de {horasMinimasCancelacion} horas de anticipación."
            : null;

    private string? RechazoInasistencia(DateTime ahora) =>
        FechaHora > ahora
            ? "No se puede registrar una inasistencia sobre una consulta futura."
            : null;

    private string? RechazoAtencion(DateTime ahora)
    {
        if (FechaHora > ahora)
            return "No se puede registrar la atención de una consulta futura.";
        if (FechaHora.Year != ahora.Year)
            return "Solo se pueden registrar atenciones de consultas del año en curso.";
        return null;
    }
}
