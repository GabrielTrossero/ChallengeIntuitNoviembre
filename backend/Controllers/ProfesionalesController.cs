using Microsoft.AspNetCore.Mvc;
using ConsultasPlan.Services.Interfaces;

namespace ConsultasPlan.Controllers;

[ApiController]
[Route("[controller]")]
public class ProfesionalesController : ControllerBase
{
    private readonly IProfesionalesService _profesionales;

    public ProfesionalesController(IProfesionalesService profesionales)
    {
        _profesionales = profesionales;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll() => Ok(await _profesionales.ListarAsync());
}
