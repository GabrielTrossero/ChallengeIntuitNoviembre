using Microsoft.AspNetCore.Mvc;
using ConsultasPlan.Services.Interfaces;

namespace ConsultasPlan.Controllers;

[ApiController]
[Route("[controller]")]
public class SedesController : ControllerBase
{
    private readonly ISedesService _sedes;

    public SedesController(ISedesService sedes)
    {
        _sedes = sedes;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll() => Ok(await _sedes.ListarAsync());
}
