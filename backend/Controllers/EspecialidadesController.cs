using Microsoft.AspNetCore.Mvc;
using ConsultasPlan.Services.Interfaces;

namespace ConsultasPlan.Controllers;

[ApiController]
[Route("[controller]")]
public class EspecialidadesController : ControllerBase
{
    private readonly IEspecialidadesService _especialidades;

    public EspecialidadesController(IEspecialidadesService especialidades)
    {
        _especialidades = especialidades;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll() => Ok(await _especialidades.ListarAsync());
}
