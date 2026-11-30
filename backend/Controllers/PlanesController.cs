using Microsoft.AspNetCore.Mvc;
using ConsultasPlan.Services.Interfaces;

namespace ConsultasPlan.Controllers;

[ApiController]
[Route("[controller]")]
public class PlanesController : ControllerBase
{
    private readonly IPlanesService _planes;

    public PlanesController(IPlanesService planes)
    {
        _planes = planes;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll() => Ok(await _planes.ListarAsync());
}
