using ConsultasPlan.Dtos;

namespace ConsultasPlan.Services.Interfaces;

public interface IPlanesService
{
    Task<List<PlanResponse>> ListarAsync();
}
