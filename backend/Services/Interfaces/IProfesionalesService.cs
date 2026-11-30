using ConsultasPlan.Models;

namespace ConsultasPlan.Services.Interfaces;

public interface IProfesionalesService
{
    Task<List<Profesional>> ListarAsync();
}
