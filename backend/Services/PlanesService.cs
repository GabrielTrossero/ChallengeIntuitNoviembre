using Microsoft.EntityFrameworkCore;
using ConsultasPlan.Data;
using ConsultasPlan.Dtos;
using ConsultasPlan.Services.Interfaces;

namespace ConsultasPlan.Services;

public class PlanesService : IPlanesService
{
    private readonly AppDbContext _context;

    public PlanesService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<PlanResponse>> ListarAsync()
    {
        var planes = await _context.Planes
            .Include(p => p.Coberturas).ThenInclude(c => c.Especialidad)
            .Include(p => p.Coberturas).ThenInclude(c => c.Limites)
            .OrderBy(p => p.Id)
            .ToListAsync();

        return planes
            .Select(p => new PlanResponse(
                p.Id,
                p.Nombre,
                p.Coberturas
                    .OrderBy(c => c.Id)
                    .Select(c => new CoberturaResponse(
                        c.Id,
                        c.Especialidad!,
                        c.Limites
                            .OrderBy(l => l.Id)
                            .Select(l => new LimiteCoberturaResponse(l.Id, l.Periodo, l.Modalidad, l.Cantidad))
                            .ToList()))
                    .ToList()))
            .ToList();
    }
}
