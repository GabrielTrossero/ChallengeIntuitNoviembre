using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ConsultasPlan.Data;
using ConsultasPlan.Models;
using ConsultasPlan.Helpers;
using ConsultasPlan.Options;
using Microsoft.Extensions.Options;

namespace ConsultasPlan.Controllers;

[ApiController]
[Route("[controller]")]
public class ConsultasController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly ReglasConsultasOptions _reglas;

    public ConsultasController(AppDbContext context, IOptions<ReglasConsultasOptions> reglas)
    {
        _context = context;
        _reglas = reglas.Value;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var consultas = await _context.Consultas
            .Include(c => c.Afiliado)
            .Include(c => c.Profesional)
            .ToListAsync();
        return Ok(consultas);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var consulta = await BuscarConsultaCompletaAsync(id);
        if (consulta == null) return NotFound();
        return Ok(consulta);
    }

    [HttpPost]
    public async Task<IActionResult> CrearConsulta([FromBody] Consulta consulta)
    {
        var errores = ValidarAltaConsulta(consulta);
        if (errores.Count > 0)
            return BadRequest(new { mensaje = string.Join(" ", errores.Values), errores });

        var afiliado = await _context.Afiliados.FindAsync(consulta.AfiliadoId);
        if (afiliado == null)
            return NotFound(new { mensaje = "Afiliado no encontrado." });

        if (!afiliado.isActive)
            return BadRequest(new { mensaje = "El afiliado está dado de baja y no puede agendar consultas." });

        if (afiliado.Bloqueado)
            return BadRequest(new { mensaje = "El afiliado se encuentra bloqueado para agendar consultas." });

        var profesional = await _context.Profesionales.FindAsync(consulta.ProfesionalId);
        if (profesional == null)
            return NotFound(new { mensaje = "Profesional no encontrado." });

        var consultaConflicto = await _context.Consultas.AnyAsync(c =>
            c.ProfesionalId == consulta.ProfesionalId &&
            c.FechaHora == consulta.FechaHora &&
            c.Estado != EstadoConsulta.Cancelado);
        if (consultaConflicto)
            return BadRequest(new { mensaje = "El profesional ya tiene una consulta en ese horario." });

        consulta.Motivo = consulta.Motivo?.Trim() ?? string.Empty;
        consulta.FechaCreacion = DateTime.UtcNow;
        consulta.Estado = EstadoConsulta.Pendiente;
        _context.Consultas.Add(consulta);
        await _context.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id = consulta.Id }, consulta);
    }

    [HttpPost("{id}/confirmar")]
    public async Task<IActionResult> ConfirmarConsulta(int id)
    {
        var consulta = await BuscarConsultaCompletaAsync(id);
        if (consulta == null) return NotFound();

        if (!TransicionesEstadoConsulta.EsPermitida(consulta.Estado, EstadoConsulta.Confirmado))
            return TransicionInvalida(consulta, EstadoConsulta.Confirmado);

        if (consulta.FechaHora <= DateTime.Now)
            return BadRequest(new { mensaje = "No se puede confirmar una consulta cuya fecha ya pasó." });

        consulta.Estado = EstadoConsulta.Confirmado;
        await _context.SaveChangesAsync();
        return Ok(consulta);
    }

    [HttpPost("{id}/cancelar")]
    public async Task<IActionResult> CancelarConsulta(int id)
    {
        var consulta = await BuscarConsultaCompletaAsync(id);
        if (consulta == null) return NotFound();

        if (!TransicionesEstadoConsulta.EsPermitida(consulta.Estado, EstadoConsulta.Cancelado))
            return TransicionInvalida(consulta, EstadoConsulta.Cancelado);

        if (consulta.FechaHora - DateTime.Now < TimeSpan.FromHours(_reglas.HorasMinimasCancelacion))
            return BadRequest(new { mensaje = $"No se puede cancelar con menos de {_reglas.HorasMinimasCancelacion} horas de anticipación." });

        consulta.Estado = EstadoConsulta.Cancelado;
        await _context.SaveChangesAsync();
        return Ok(consulta);
    }

    [HttpPost("{id}/inasistencia")]
    public async Task<IActionResult> MarcarInasistencia(int id)
    {
        var consulta = await BuscarConsultaCompletaAsync(id);
        if (consulta == null) return NotFound();

        if (!TransicionesEstadoConsulta.EsPermitida(consulta.Estado, EstadoConsulta.Inasistencia))
            return TransicionInvalida(consulta, EstadoConsulta.Inasistencia);

        if (consulta.FechaHora > DateTime.Now)
            return BadRequest(new { mensaje = "No se puede registrar una inasistencia sobre una consulta futura." });

        consulta.Estado = EstadoConsulta.Inasistencia;
        await _context.SaveChangesAsync();
        return Ok(consulta);
    }

    [HttpPost("{id}/atencion")]
    public async Task<IActionResult> RegistrarAtencion(int id)
    {
        var consulta = await BuscarConsultaCompletaAsync(id);
        if (consulta == null) return NotFound();

        if (!TransicionesEstadoConsulta.EsPermitida(consulta.Estado, EstadoConsulta.Atendido))
            return TransicionInvalida(consulta, EstadoConsulta.Atendido);

        if (consulta.FechaHora > DateTime.Now)
            return BadRequest(new { mensaje = "No se puede registrar la atención de una consulta futura." });

        if (!consulta.FechaHora.IsInCurrentYear())
            return BadRequest(new { mensaje = "Solo se pueden registrar atenciones de consultas del año en curso." });

        consulta.Estado = EstadoConsulta.Atendido;
        await _context.SaveChangesAsync();
        return Ok(consulta);
    }

    /// <summary>
    /// Valida los datos obligatorios del alta de una consulta.
    /// Devuelve los errores por campo (claves en camelCase, como las usa el frontend).
    /// </summary>
    private static Dictionary<string, string> ValidarAltaConsulta(Consulta consulta)
    {
        var errores = new Dictionary<string, string>();

        if (consulta.AfiliadoId is null or <= 0)
            errores["afiliadoId"] = "El afiliado es obligatorio.";

        if (consulta.ProfesionalId <= 0)
            errores["profesionalId"] = "El profesional es obligatorio.";

        if (!Enum.IsDefined(consulta.Modalidad))
            errores["modalidad"] = "La modalidad no es válida.";

        if (consulta.FechaHora == default)
            errores["fechaHora"] = "La fecha y hora es obligatoria.";
        else if (consulta.FechaHora <= DateTime.Now)
            errores["fechaHora"] = "La fecha y hora debe ser posterior al momento actual.";

        // El motivo es opcional (como en el código base): no se valida.
        return errores;
    }

    /// <summary>
    /// Obtiene la consulta con su afiliado y profesional, para que las respuestas
    /// de todas las acciones tengan los mismos datos que el detalle.
    /// </summary>
    private Task<Consulta?> BuscarConsultaCompletaAsync(int id) =>
        _context.Consultas
            .Include(c => c.Afiliado)
            .Include(c => c.Profesional)
            .FirstOrDefaultAsync(c => c.Id == id);

    private BadRequestObjectResult TransicionInvalida(Consulta consulta, EstadoConsulta destino) =>
        BadRequest(new { mensaje = $"No se puede pasar una consulta en estado {consulta.Estado} a {destino}." });
}
