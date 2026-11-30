using Microsoft.EntityFrameworkCore;
using ConsultasPlan.Data;
using ConsultasPlan.Models;
using ConsultasPlan.Services.Interfaces;

namespace ConsultasPlan.Services;

public class SedesService : ISedesService
{
    private readonly AppDbContext _context;

    public SedesService(AppDbContext context)
    {
        _context = context;
    }

    public Task<List<Sede>> ListarAsync() => _context.Sedes.ToListAsync();
}
