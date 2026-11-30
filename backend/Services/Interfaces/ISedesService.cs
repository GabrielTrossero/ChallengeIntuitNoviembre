using ConsultasPlan.Models;

namespace ConsultasPlan.Services.Interfaces;

public interface ISedesService
{
    Task<List<Sede>> ListarAsync();
}
