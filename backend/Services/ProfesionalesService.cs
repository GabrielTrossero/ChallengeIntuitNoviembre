using Microsoft.EntityFrameworkCore;
using ConsultasPlan.Data;
using ConsultasPlan.Models;
using ConsultasPlan.Services.Interfaces;

namespace ConsultasPlan.Services;

public class ProfesionalesService : IProfesionalesService
{
    private readonly AppDbContext _context;

    public ProfesionalesService(AppDbContext context)
    {
        _context = context;
    }

    public Task<List<Profesional>> ListarAsync() =>
        _context.Profesionales
            .Include(p => p.Sede)
            .Include(p => p.Especialidad)
            .ToListAsync();
}
