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

    // Se expone para que el frontend muestre solo las acciones válidas sin duplicar las reglas.
    [NotMapped]
    public IReadOnlyList<EstadoConsulta> TransicionesPermitidas =>
        TransicionesEstadoConsulta.Siguientes(Estado);

    // "ahora" llega como parámetro, en hora del negocio (la misma referencia que FechaHora):
    // la entidad no depende del reloj y se prueba sin infraestructura.
    public Resultado Confirmar(DateTime ahora) =>
        CambiarEstado(EstadoConsulta.Confirmado, () =>
            FechaHora <= ahora
                ? "No se puede confirmar una consulta cuya fecha ya pasó."
                : null);

    public Resultado Cancelar(DateTime ahora, int horasMinimasCancelacion) =>
        CambiarEstado(EstadoConsulta.Cancelado, () =>
            FechaHora - ahora < TimeSpan.FromHours(horasMinimasCancelacion)
                ? $"No se puede cancelar con menos de {horasMinimasCancelacion} horas de anticipación."
                : null);

    public Resultado MarcarInasistencia(DateTime ahora) =>
        CambiarEstado(EstadoConsulta.Inasistencia, () =>
            FechaHora > ahora
                ? "No se puede registrar una inasistencia sobre una consulta futura."
                : null);

    public Resultado RegistrarAtencion(DateTime ahora) =>
        CambiarEstado(EstadoConsulta.Atendido, () =>
        {
            if (FechaHora > ahora)
                return "No se puede registrar la atención de una consulta futura.";
            if (FechaHora.Year != ahora.Year)
                return "Solo se pueden registrar atenciones de consultas del año en curso.";
            return null;
        });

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
}
