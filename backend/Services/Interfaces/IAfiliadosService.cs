using ConsultasPlan.Dtos;
using ConsultasPlan.Models;

namespace ConsultasPlan.Services.Interfaces;

public interface IAfiliadosService
{
    Task<List<AfiliadoListadoResponse>> ListarAsync(bool incluirInactivos);
    Task<Resultado<Afiliado>> ObtenerAsync(int id);
    Task<Resultado<Afiliado>> CrearAsync(AfiliadoRequest request);
    Task<Resultado<Afiliado>> ActualizarAsync(int id, AfiliadoRequest request);
    Task<Resultado> DarDeBajaAsync(int id);
    Task<Resultado<Afiliado>> ReactivarAsync(int id);
}
