using Microsoft.EntityFrameworkCore;
using ConsultasPlan.Data;
using ConsultasPlan.Dtos;
using ConsultasPlan.Models;
using ConsultasPlan.Services.Interfaces;

namespace ConsultasPlan.Services;

// El uso del cupo no se guarda: se calcula desde las consultas, así cancelar un turno lo libera
// sin tener que mantener un contador sincronizado con los cambios de estado.
public class CupoService : ICupoService
{
    // Cancelado no está: una consulta cancelada libera el cupo.
    private static readonly EstadoConsulta[] EstadosQueConsumenCupo =
    {
        EstadoConsulta.Pendiente,
        EstadoConsulta.Confirmado,
        EstadoConsulta.Atendido,
        EstadoConsulta.Inasistencia
    };

    // Fijos en lugar de tomarlos de la cultura: el texto no depende de cómo esté configurado el servidor.
    private static readonly string[] Meses =
    {
        "enero", "febrero", "marzo", "abril", "mayo", "junio",
        "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"
    };

    private readonly AppDbContext _context;
    private readonly TimeProvider _reloj;

    public CupoService(AppDbContext context, TimeProvider reloj)
    {
        _context = context;
        _reloj = reloj;
    }

    // Si el plan no tiene cobertura para la especialidad, no hay tope: Coberturas solo lista
    // las especialidades con condiciones.
    public async Task<Resultado> VerificarAsync(
        Afiliado afiliado, Profesional profesional, ModalidadConsulta modalidad, DateTime fechaHora)
    {
        var cupos = (await CalcularAsync(new[] { afiliado }, fechaHora))[afiliado.Id];

        var agotado = cupos.FirstOrDefault(c =>
            c.Especialidad.Id == profesional.EspecialidadId &&
            (c.Modalidad == null || c.Modalidad == modalidad) &&
            c.Usadas >= c.Cantidad);

        return agotado == null ? Resultado.Exito() : Falla.ReglaNegocio(MensajeLimiteAlcanzado(agotado));
    }

    public async Task<Resultado<List<CupoResponse>>> ConsultarAsync(int afiliadoId, DateTime? fechaReferencia)
    {
        var afiliado = await _context.Afiliados.FindAsync(afiliadoId);
        if (afiliado == null) return Falla.NoEncontrado();

        var fecha = fechaReferencia ?? _reloj.GetLocalNow().DateTime;
        return (await CalcularAsync(new[] { afiliado }, fecha))[afiliado.Id];
    }

    // Dos consultas en total sin importar cuántos afiliados sean: las coberturas de sus planes
    // y el uso agrupado por afiliado, especialidad, modalidad y mes.
    public async Task<Dictionary<int, List<CupoResponse>>> CalcularAsync(
        IReadOnlyCollection<Afiliado> afiliados, DateTime fechaReferencia)
    {
        var planIds = afiliados.Select(a => a.PlanId).Distinct().ToList();
        var coberturas = await _context.Coberturas
            .Include(c => c.Especialidad)
            .Include(c => c.Limites)
            .Where(c => planIds.Contains(c.PlanId))
            .OrderBy(c => c.Id)
            .ToListAsync();

        // Todos los períodos son meses o años calendario: agrupar por mes alcanza para sumar
        // el uso de cualquiera de ellos, y la consulta abarca la ventana más amplia.
        var ventanas = Enum.GetValues<PeriodoLimite>().Select(p => p.Ventana(fechaReferencia)).ToList();
        var desde = ventanas.Min(v => v.Desde);
        var hasta = ventanas.Max(v => v.Hasta);
        var afiliadoIds = afiliados.Select(a => a.Id).ToList();

        var uso = await _context.Consultas
            .Where(c => c.AfiliadoId != null && afiliadoIds.Contains(c.AfiliadoId.Value) &&
                        EstadosQueConsumenCupo.Contains(c.Estado) &&
                        c.FechaHora >= desde && c.FechaHora < hasta)
            .GroupBy(c => new
            {
                AfiliadoId = c.AfiliadoId!.Value,
                c.Profesional!.EspecialidadId,
                c.Modalidad,
                c.FechaHora.Year,
                c.FechaHora.Month
            })
            .Select(g => new UsoMensual(g.Key.AfiliadoId, g.Key.EspecialidadId, g.Key.Modalidad,
                new DateTime(g.Key.Year, g.Key.Month, 1), g.Count()))
            .ToListAsync();

        return afiliados.ToDictionary(
            a => a.Id,
            a => coberturas
                .Where(c => c.PlanId == a.PlanId)
                .SelectMany(c => c.Limites
                    .OrderBy(l => l.Periodo).ThenBy(l => l.Id)
                    .Select(l => CalcularCupo(c.Especialidad!, l, fechaReferencia,
                        uso.Where(u => u.AfiliadoId == a.Id && u.EspecialidadId == c.EspecialidadId))))
                .ToList());
    }

    private static CupoResponse CalcularCupo(
        Especialidad especialidad, LimiteCobertura limite, DateTime fechaReferencia, IEnumerable<UsoMensual> usoDeLaEspecialidad)
    {
        var (desde, hasta) = limite.Periodo.Ventana(fechaReferencia);
        var usadas = usoDeLaEspecialidad
            .Where(u => (limite.Modalidad == null || u.Modalidad == limite.Modalidad) && u.Mes >= desde && u.Mes < hasta)
            .Sum(u => u.Cantidad);

        // Usadas puede superar la cantidad (por ejemplo, si el límite se redujo después): disponibles no baja de 0.
        return new CupoResponse(especialidad, limite.Modalidad, limite.Periodo, limite.Cantidad,
            usadas, Math.Max(limite.Cantidad - usadas, 0), desde, hasta);
    }

    private static string MensajeLimiteAlcanzado(CupoResponse cupo)
    {
        var consultas = cupo.Cantidad == 1 ? "1 consulta" : $"{cupo.Cantidad} consultas";
        var modalidad = cupo.Modalidad == null ? "" : $" {cupo.Modalidad.Value.ToString().ToLowerInvariant()}";
        var periodo = cupo.Periodo == PeriodoLimite.Mensual
            ? $"{Meses[cupo.Desde.Month - 1]} de {cupo.Desde.Year}"
            : cupo.Desde.Year.ToString();

        return $"Alcanzó el límite de {consultas} de {cupo.Especialidad.Nombre.ToLowerInvariant()}{modalidad} " +
               $"{cupo.Periodo.Descripcion()} ({periodo}).";
    }

    private sealed record UsoMensual(int AfiliadoId, int EspecialidadId, ModalidadConsulta Modalidad, DateTime Mes, int Cantidad);
}
