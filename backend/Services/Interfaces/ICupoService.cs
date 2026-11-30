using ConsultasPlan.Dtos;
using ConsultasPlan.Models;

namespace ConsultasPlan.Services.Interfaces;

public interface ICupoService
{
    Task<Resultado> VerificarAsync(Afiliado afiliado, Profesional profesional, ModalidadConsulta modalidad, DateTime fechaHora);

    // Sin fecha de referencia se usa el día de hoy en hora del negocio.
    Task<Resultado<List<CupoResponse>>> ConsultarAsync(int afiliadoId, DateTime? fechaReferencia);

    Task<Dictionary<int, List<CupoResponse>>> CalcularAsync(IReadOnlyCollection<Afiliado> afiliados, DateTime fechaReferencia);
}
