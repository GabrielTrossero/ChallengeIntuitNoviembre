using Microsoft.EntityFrameworkCore;
using ConsultasPlan.Data;
using ConsultasPlan.Dtos;
using ConsultasPlan.Models;
using ConsultasPlan.Services.Interfaces;

namespace ConsultasPlan.Services;

public class AfiliadosService : IAfiliadosService
{
    private readonly AppDbContext _context;
    private readonly TimeProvider _reloj;
    private readonly ICupoService _cupo;

    public AfiliadosService(AppDbContext context, TimeProvider reloj, ICupoService cupo)
    {
        _context = context;
        _reloj = reloj;
        _cupo = cupo;
    }

    // El cupo de todos los afiliados sale de una consulta agrupada, no de una por afiliado.
    public async Task<List<AfiliadoListadoResponse>> ListarAsync(bool incluirInactivos)
    {
        var afiliados = await _context.Afiliados
            .Include(a => a.Plan)
            .Where(a => incluirInactivos || a.isActive)
            .ToListAsync();

        var cupos = await _cupo.CalcularAsync(afiliados, _reloj.GetLocalNow().DateTime);

        return afiliados
            .Select(a => new AfiliadoListadoResponse(a.Id, a.NombreCompleto, a.DNI, a.Email, a.Telefono,
                a.PlanId, a.Plan, a.Bloqueado, a.FechaBloqueo, a.createdAt, a.isActive, cupos[a.Id]))
            .ToList();
    }

    // A diferencia de ListarAsync, incluye dados de baja: se necesita para ver su historial.
    public async Task<Resultado<Afiliado>> ObtenerAsync(int id)
    {
        var afiliado = await BuscarConPlanAsync(id);
        if (afiliado == null) return Falla.NoEncontrado();
        return afiliado;
    }

    public async Task<Resultado<Afiliado>> CrearAsync(AfiliadoRequest request)
    {
        var errores = ValidarAfiliado(request);
        if (errores.Count > 0) return Falla.Validacion(errores);

        var dni = request.Dni?.Trim() ?? string.Empty;

        var conflicto = await ValidarDniDisponibleAsync(dni, idExcluido: null);
        if (conflicto != null) return conflicto;

        // La migración PlanesYCoberturas garantiza que exista: si falta, la base está inconsistente.
        var plan = await _context.Planes.FirstOrDefaultAsync(p => p.Nombre == Plan.NombrePorDefecto)
            ?? throw new InvalidOperationException($"No existe el plan \"{Plan.NombrePorDefecto}\" que se asigna a los afiliados nuevos.");

        var afiliado = new Afiliado
        {
            NombreCompleto = request.NombreCompleto?.Trim() ?? string.Empty,
            DNI = dni,
            Email = request.Email?.Trim() ?? string.Empty,
            Telefono = request.Telefono?.Trim() ?? string.Empty,
            Plan = plan,
            createdAt = _reloj.GetUtcNow().UtcDateTime,
            isActive = true
        };
        _context.Afiliados.Add(afiliado);
        await _context.SaveChangesAsync();
        return afiliado;
    }

    public async Task<Resultado<Afiliado>> ActualizarAsync(int id, AfiliadoRequest request)
    {
        var existing = await BuscarConPlanAsync(id);
        if (existing == null) return Falla.NoEncontrado();

        var errores = ValidarAfiliado(request);
        if (errores.Count > 0) return Falla.Validacion(errores);

        var dni = request.Dni?.Trim() ?? string.Empty;
        var conflicto = await ValidarDniDisponibleAsync(dni, idExcluido: id);
        if (conflicto != null) return conflicto;

        existing.NombreCompleto = request.NombreCompleto?.Trim() ?? string.Empty;
        existing.DNI = dni;
        existing.Email = request.Email?.Trim() ?? string.Empty;
        existing.Telefono = request.Telefono?.Trim() ?? string.Empty;

        await _context.SaveChangesAsync();
        return existing;
    }

    // Baja lógica para conservar el historial y el uso de cupo. Se exige que no haya
    // consultas sin cerrar para no dejar consultas abiertas de un afiliado inactivo.
    public async Task<Resultado> DarDeBajaAsync(int id)
    {
        var afiliado = await _context.Afiliados.FindAsync(id);
        if (afiliado == null) return Falla.NoEncontrado();

        if (!afiliado.isActive)
            return Falla.ReglaNegocio("El afiliado ya está dado de baja.");

        var fechasAbiertas = await _context.Consultas
            .Where(c => c.AfiliadoId == id &&
                        (c.Estado == EstadoConsulta.Pendiente || c.Estado == EstadoConsulta.Confirmado))
            .Select(c => c.FechaHora)
            .ToListAsync();

        var ahora = _reloj.GetLocalNow().DateTime;
        var futuras = fechasAbiertas.Count(f => f > ahora);
        var pasadas = fechasAbiertas.Count - futuras;

        if (futuras > 0 || pasadas > 0)
            return Falla.ReglaNegocio(MensajeConsultasSinCerrar(futuras, pasadas));

        afiliado.isActive = false;
        await _context.SaveChangesAsync();
        return Resultado.Exito();
    }

    public async Task<Resultado<Afiliado>> ReactivarAsync(int id)
    {
        var afiliado = await BuscarConPlanAsync(id);
        if (afiliado == null) return Falla.NoEncontrado();

        if (afiliado.isActive)
            return Falla.ReglaNegocio("El afiliado ya está activo.");

        afiliado.isActive = true;
        await _context.SaveChangesAsync();
        return afiliado;
    }

    private Task<Afiliado?> BuscarConPlanAsync(int id) =>
        _context.Afiliados
            .Include(a => a.Plan)
            .FirstOrDefaultAsync(a => a.Id == id);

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

    // También se compara contra dados de baja: si no, recrear a un afiliado le daría
    // un registro nuevo, sin historial ni uso de cupo.
    private async Task<Falla?> ValidarDniDisponibleAsync(string dni, int? idExcluido)
    {
        var existente = await _context.Afiliados
            .FirstOrDefaultAsync(a => a.DNI == dni && a.Id != idExcluido);

        if (existente == null) return null;

        var mensaje = existente.isActive
            ? $"Ya existe un afiliado con el DNI {dni}."
            : $"Ya existe un afiliado dado de baja con el DNI {dni}. Reactivalo en lugar de crear uno nuevo.";
        return Falla.Conflicto(mensaje);
    }
}
