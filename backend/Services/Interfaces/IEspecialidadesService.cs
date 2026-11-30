using ConsultasPlan.Models;

namespace ConsultasPlan.Services.Interfaces;

public interface IEspecialidadesService
{
    Task<List<Especialidad>> ListarAsync();
}
