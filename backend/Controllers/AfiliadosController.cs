using Microsoft.AspNetCore.Mvc;
using ConsultasPlan.Dtos;
using ConsultasPlan.Helpers;
using ConsultasPlan.Services.Interfaces;

namespace ConsultasPlan.Controllers;

[ApiController]
[Route("[controller]")]
public class AfiliadosController : ControllerBase
{
    private readonly IAfiliadosService _afiliados;
    private readonly ICupoService _cupo;

    public AfiliadosController(IAfiliadosService afiliados, ICupoService cupo)
    {
        _afiliados = afiliados;
        _cupo = cupo;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] bool incluirInactivos = false) =>
        Ok(await _afiliados.ListarAsync(incluirInactivos));

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id) =>
        this.ARespuesta(await _afiliados.ObtenerAsync(id));

    // Sin fecha, el cupo es el de hoy en hora del negocio.
    [HttpGet("{id}/cupos")]
    public async Task<IActionResult> GetCupos(int id, [FromQuery] DateTime? fecha) =>
        this.ARespuesta(await _cupo.ConsultarAsync(id, fecha));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] AfiliadoRequest request) =>
        this.ARespuesta(await _afiliados.CrearAsync(request),
            afiliado => CreatedAtAction(nameof(GetById), new { id = afiliado.Id }, afiliado));

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, [FromBody] AfiliadoRequest request) =>
        this.ARespuesta(await _afiliados.ActualizarAsync(id, request));

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id) =>
        this.ARespuesta(await _afiliados.DarDeBajaAsync(id), NoContent);

    [HttpPost("{id}/reactivar")]
    public async Task<IActionResult> Reactivar(int id) =>
        this.ARespuesta(await _afiliados.ReactivarAsync(id));
}
