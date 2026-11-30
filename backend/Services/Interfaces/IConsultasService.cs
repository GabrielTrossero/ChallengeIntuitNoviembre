using ConsultasPlan.Dtos;
using ConsultasPlan.Models;

namespace ConsultasPlan.Services.Interfaces;

public interface IConsultasService
{
    Task<List<Consulta>> ListarAsync();
    Task<Resultado<Consulta>> ObtenerAsync(int id);
    Task<Resultado<Consulta>> CrearAsync(CrearConsultaRequest request);
    Task<Resultado<Consulta>> ConfirmarAsync(int id);
    Task<Resultado<Consulta>> CancelarAsync(int id);
    Task<Resultado<Consulta>> MarcarInasistenciaAsync(int id);
    Task<Resultado<Consulta>> RegistrarAtencionAsync(int id);
}
