using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ConsultasPlan.Data;
using ConsultasPlan.Dtos;
using ConsultasPlan.Models;
using ConsultasPlan.Services.Interfaces;
using ConsultasPlan.Options;

namespace ConsultasPlan.Services;

public class ConsultasService : IConsultasService
{
    private readonly AppDbContext _context;
    private readonly ReglasConsultasOptions _reglas;
    private readonly TimeProvider _reloj;
    private readonly ICupoService _cupo;

    public ConsultasService(
        AppDbContext context, IOptions<ReglasConsultasOptions> reglas, TimeProvider reloj, ICupoService cupo)
    {
        _context = context;
        _reglas = reglas.Value;
        _reloj = reloj;
        _cupo = cupo;
    }

    public Task<List<Consulta>> ListarAsync() =>
        _context.Consultas
            .Include(c => c.Afiliado).ThenInclude(a => a!.Plan)
            .Include(c => c.Profesional).ThenInclude(p => p!.Especialidad)
            .ToListAsync();

    public async Task<Resultado<Consulta>> ObtenerAsync(int id)
    {
        var consulta = await BuscarConsultaCompletaAsync(id);
        if (consulta == null) return Falla.NoEncontrado();
        return consulta;
    }

    public async Task<Resultado<Consulta>> CrearAsync(CrearConsultaRequest request)
    {
        var errores = ValidarAltaConsulta(request);
        if (errores.Count > 0) return Falla.Validacion(errores);

        // Los campos obligatorios ya se validaron: los .Value no pueden fallar.
        var consulta = new Consulta
        {
            AfiliadoId = request.AfiliadoId!.Value,
            ProfesionalId = request.ProfesionalId!.Value,
            Modalidad = request.Modalidad!.Value,
            FechaHora = request.FechaHora!.Value,
            Motivo = request.Motivo?.Trim() ?? string.Empty
        };

        // Con plan y especialidad: la respuesta devuelve la consulta con su afiliado y profesional.
        var afiliado = await _context.Afiliados
            .Include(a => a.Plan)
            .FirstOrDefaultAsync(a => a.Id == consulta.AfiliadoId);
        if (afiliado == null)
            return Falla.NoEncontrado("Afiliado no encontrado.");

        if (!afiliado.isActive)
            return Falla.ReglaNegocio("El afiliado está dado de baja y no puede agendar consultas.");

        if (afiliado.Bloqueado)
            return Falla.ReglaNegocio("El afiliado se encuentra bloqueado para agendar consultas.");

        var profesional = await _context.Profesionales
            .Include(p => p.Especialidad)
            .FirstOrDefaultAsync(p => p.Id == consulta.ProfesionalId);
        if (profesional == null)
            return Falla.NoEncontrado("Profesional no encontrado.");

        var consultaConflicto = await _context.Consultas.AnyAsync(c =>
            c.ProfesionalId == consulta.ProfesionalId &&
            c.FechaHora == consulta.FechaHora &&
            c.Estado != EstadoConsulta.Cancelado);
        if (consultaConflicto)
            return Falla.ReglaNegocio("El profesional ya tiene una consulta en ese horario.");

        // Al final: un afiliado bloqueado o un horario ocupado se informan aunque además no tenga cupo.
        var cupo = await _cupo.VerificarAsync(afiliado, profesional, consulta.Modalidad, consulta.FechaHora);
        if (cupo.Falla != null) return cupo.Falla;

        consulta.FechaCreacion = _reloj.GetUtcNow().UtcDateTime;
        consulta.Estado = EstadoConsulta.Pendiente;
        _context.Consultas.Add(consulta);
        await _context.SaveChangesAsync();
        return consulta;
    }

    public Task<Resultado<Consulta>> ConfirmarAsync(int id) =>
        CambiarEstadoAsync(id, EstadoConsulta.Confirmado, consulta =>
            consulta.FechaHora <= AhoraNegocio()
                ? "No se puede confirmar una consulta cuya fecha ya pasó."
                : null);

    public Task<Resultado<Consulta>> CancelarAsync(int id) =>
        CambiarEstadoAsync(id, EstadoConsulta.Cancelado, consulta =>
            consulta.FechaHora - AhoraNegocio() < TimeSpan.FromHours(_reglas.HorasMinimasCancelacion)
                ? $"No se puede cancelar con menos de {_reglas.HorasMinimasCancelacion} horas de anticipación."
                : null);

    public Task<Resultado<Consulta>> MarcarInasistenciaAsync(int id) =>
        CambiarEstadoAsync(id, EstadoConsulta.Inasistencia, consulta =>
            consulta.FechaHora > AhoraNegocio()
                ? "No se puede registrar una inasistencia sobre una consulta futura."
                : null);

    public Task<Resultado<Consulta>> RegistrarAtencionAsync(int id) =>
        CambiarEstadoAsync(id, EstadoConsulta.Atendido, consulta =>
        {
            var ahora = AhoraNegocio();
            if (consulta.FechaHora > ahora)
                return "No se puede registrar la atención de una consulta futura.";
            if (consulta.FechaHora.Year != ahora.Year)
                return "Solo se pueden registrar atenciones de consultas del año en curso.";
            return null;
        });

    // La regla de la máquina de estados va primero: si la transición no está permitida,
    // ese es el error que corresponde informar aunque la fecha tampoco sea válida.
    private async Task<Resultado<Consulta>> CambiarEstadoAsync(
        int id, EstadoConsulta destino, Func<Consulta, string?> validarFecha)
    {
        var consulta = await BuscarConsultaCompletaAsync(id);
        if (consulta == null) return Falla.NoEncontrado();

        if (!TransicionesEstadoConsulta.EsPermitida(consulta.Estado, destino))
            return Falla.ReglaNegocio($"No se puede pasar una consulta en estado {consulta.Estado} a {destino}.");

        var error = validarFecha(consulta);
        if (error != null) return Falla.ReglaNegocio(error);

        consulta.Estado = destino;
        await _context.SaveChangesAsync();
        return consulta;
    }

    // Claves en camelCase: el frontend las usa para marcar cada campo del formulario.
    private Dictionary<string, string> ValidarAltaConsulta(CrearConsultaRequest request)
    {
        var errores = new Dictionary<string, string>();

        if (request.AfiliadoId is null or <= 0)
            errores["afiliadoId"] = "El afiliado es obligatorio.";

        if (request.ProfesionalId is null or <= 0)
            errores["profesionalId"] = "El profesional es obligatorio.";

        if (request.Modalidad is null)
            errores["modalidad"] = "La modalidad es obligatoria.";
        else if (!Enum.IsDefined(request.Modalidad.Value))
            errores["modalidad"] = "La modalidad no es válida.";

        if (request.FechaHora is null || request.FechaHora == default(DateTime))
            errores["fechaHora"] = "La fecha y hora es obligatoria.";
        else if (request.FechaHora <= AhoraNegocio())
            errores["fechaHora"] = "La fecha y hora debe ser posterior al momento actual.";

        // El motivo es opcional, como en el código base.
        return errores;
    }

    // FechaHora se guarda sin zona y en hora del negocio: se compara contra la misma referencia.
    private DateTime AhoraNegocio() => _reloj.GetLocalNow().DateTime;

    private Task<Consulta?> BuscarConsultaCompletaAsync(int id) =>
        _context.Consultas
            .Include(c => c.Afiliado).ThenInclude(a => a!.Plan)
            .Include(c => c.Profesional).ThenInclude(p => p!.Especialidad)
            .FirstOrDefaultAsync(c => c.Id == id);
}
