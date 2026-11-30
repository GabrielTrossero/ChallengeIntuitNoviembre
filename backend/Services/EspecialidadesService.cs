using Microsoft.EntityFrameworkCore;
using ConsultasPlan.Data;
using ConsultasPlan.Models;
using ConsultasPlan.Services.Interfaces;

namespace ConsultasPlan.Services;

public class EspecialidadesService : IEspecialidadesService
{
    private readonly AppDbContext _context;

    public EspecialidadesService(AppDbContext context)
    {
        _context = context;
    }

    public Task<List<Especialidad>> ListarAsync() => _context.Especialidades.ToListAsync();
}
