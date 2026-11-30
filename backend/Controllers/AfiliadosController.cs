using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ConsultasPlan.Data;
using ConsultasPlan.Dtos;
using ConsultasPlan.Models;

namespace ConsultasPlan.Controllers;

[ApiController]
[Route("[controller]")]
public class AfiliadosController : ControllerBase
{
    private readonly AppDbContext _context;

    public AfiliadosController(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Lista los afiliados activos. Con incluirInactivos=true también devuelve
    /// los dados de baja (por ejemplo, para poder reactivarlos).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] bool incluirInactivos = false)
    {
        var afiliados = await _context.Afiliados
            .Where(a => incluirInactivos || a.isActive)
            .ToListAsync();
        return Ok(afiliados);
    }

    /// <summary>
    /// Devuelve el afiliado aunque esté dado de baja, para poder consultar su historial.
    /// </summary>
    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var afiliado = await _context.Afiliados.FindAsync(id);
        if (afiliado == null) return NotFound();
        return Ok(afiliado);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] AfiliadoRequest request)
    {
        var errores = ValidarAfiliado(request);
        if (errores.Count > 0)
            return BadRequest(new { mensaje = string.Join(" ", errores.Values), errores });

        var dni = request.Dni?.Trim() ?? string.Empty;

        var conflicto = await ValidarDniDisponibleAsync(dni, idExcluido: null);
        if (conflicto != null) return conflicto;

        var afiliado = new Afiliado
        {
            NombreCompleto = request.NombreCompleto?.Trim() ?? string.Empty,
            DNI = dni,
            Email = request.Email?.Trim() ?? string.Empty,
            Telefono = request.Telefono?.Trim() ?? string.Empty,
            createdAt = DateTime.UtcNow,
            isActive = true
        };
        _context.Afiliados.Add(afiliado);
        await _context.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id = afiliado.Id }, afiliado);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, [FromBody] AfiliadoRequest request)
    {
        var existing = await _context.Afiliados.FindAsync(id);
        if (existing == null) return NotFound();

        var errores = ValidarAfiliado(request);
        if (errores.Count > 0)
            return BadRequest(new { mensaje = string.Join(" ", errores.Values), errores });

        var dni = request.Dni?.Trim() ?? string.Empty;
        var conflicto = await ValidarDniDisponibleAsync(dni, idExcluido: id);
        if (conflicto != null) return conflicto;

        existing.NombreCompleto = request.NombreCompleto?.Trim() ?? string.Empty;
        existing.DNI = dni;
        existing.Email = request.Email?.Trim() ?? string.Empty;
        existing.Telefono = request.Telefono?.Trim() ?? string.Empty;

        await _context.SaveChangesAsync();
        return Ok(existing);
    }

    /// <summary>
    /// Baja lógica: marca al afiliado como inactivo sin borrarlo, para conservar
    /// su historial de consultas (y el uso de su cupo). No se permite si tiene
    /// consultas sin cerrar (pendientes o confirmadas), para que no queden
    /// consultas abiertas de un afiliado dado de baja:
    /// - futuras: deben cancelarse;
    /// - pasadas: debe registrarse la atención o la inasistencia.
    /// </summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var afiliado = await _context.Afiliados.FindAsync(id);
        if (afiliado == null) return NotFound();

        if (!afiliado.isActive)
            return BadRequest(new { mensaje = "El afiliado ya está dado de baja." });

        var fechasAbiertas = await _context.Consultas
            .Where(c => c.AfiliadoId == id &&
                        (c.Estado == EstadoConsulta.Pendiente || c.Estado == EstadoConsulta.Confirmado))
            .Select(c => c.FechaHora)
            .ToListAsync();

        var ahora = DateTime.Now;
        var futuras = fechasAbiertas.Count(f => f > ahora);
        var pasadas = fechasAbiertas.Count - futuras;

        if (futuras > 0 || pasadas > 0)
            return BadRequest(new { mensaje = MensajeConsultasSinCerrar(futuras, pasadas) });

        afiliado.isActive = false;
        await _context.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Revierte la baja lógica de un afiliado, conservando su historial.</summary>
    [HttpPost("{id}/reactivar")]
    public async Task<IActionResult> Reactivar(int id)
    {
        var afiliado = await _context.Afiliados.FindAsync(id);
        if (afiliado == null) return NotFound();

        if (afiliado.isActive)
            return BadRequest(new { mensaje = "El afiliado ya está activo." });

        afiliado.isActive = true;
        await _context.SaveChangesAsync();
        return Ok(afiliado);
    }

    private static Dictionary<string, string> ValidarAfiliado(AfiliadoRequest request)
    {
        var errores = new Dictionary<string, string>();

        if (string.IsNullOrWhiteSpace(request.NombreCompleto))
            errores["nombreCompleto"] = "El nombre completo es obligatorio.";

        if (string.IsNullOrWhiteSpace(request.Dni))
            errores["dni"] = "El DNI es obligatorio.";

        if (string.IsNullOrWhiteSpace(request.Email))
            errores["email"] = "El email es obligatorio.";

        if (string.IsNullOrWhiteSpace(request.Telefono))
            errores["telefono"] = "El teléfono es obligatorio.";

        return errores;
    }

    private static string MensajeConsultasSinCerrar(int futuras, int pasadas)
    {
        var detalleFuturas = futuras == 1
            ? "1 consulta futura pendiente o confirmada"
            : $"{futuras} consultas futuras pendientes o confirmadas";
        var detallePasadas = pasadas == 1
            ? "1 consulta pasada sin cerrar"
            : $"{pasadas} consultas pasadas sin cerrar";

        if (pasadas == 0)
            return $"El afiliado tiene {detalleFuturas}. {(futuras == 1 ? "Cancelala" : "Cancelalas")} antes de darlo de baja.";

        if (futuras == 0)
            return $"El afiliado tiene {detallePasadas}. Registrá la atención o la inasistencia antes de darlo de baja.";

        var accionFuturas = futuras == 1 ? "debe cancelarse" : "deben cancelarse";
        var accionPasadas = pasadas == 1
            ? "debe registrarse la atención o la inasistencia"
            : "debe registrarse la atención o la inasistencia de cada una";
        return $"El afiliado tiene {detalleFuturas} ({accionFuturas}) y {detallePasadas} " +
               $"({accionPasadas}). Resolvelas antes de darlo de baja.";
    }

    /// <summary>
    /// El DNI identifica al afiliado: no puede repetirse, ni siquiera con un
    /// afiliado dado de baja. Si se permitiera, dar de baja y volver a crear a un
    /// afiliado le daría un registro nuevo, sin historial ni uso de cupo.
    /// </summary>
    private async Task<IActionResult?> ValidarDniDisponibleAsync(string dni, int? idExcluido)
    {
        var existente = await _context.Afiliados
            .FirstOrDefaultAsync(a => a.DNI == dni && a.Id != idExcluido);

        if (existente == null) return null;

        var mensaje = existente.isActive
            ? $"Ya existe un afiliado con el DNI {dni}."
            : $"Ya existe un afiliado dado de baja con el DNI {dni}. Reactivalo en lugar de crear uno nuevo.";
        return Conflict(new { mensaje });
    }
}
