using Microsoft.AspNetCore.Mvc;
using ConsultasPlan.Dtos;
using ConsultasPlan.Helpers;
using ConsultasPlan.Services.Interfaces;

namespace ConsultasPlan.Controllers;

[ApiController]
[Route("[controller]")]
public class ConsultasController : ControllerBase
{
    private readonly IConsultasService _consultas;

    public ConsultasController(IConsultasService consultas)
    {
        _consultas = consultas;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll() => Ok(await _consultas.ListarAsync());

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id) =>
        this.ARespuesta(await _consultas.ObtenerAsync(id));

    [HttpPost]
    public async Task<IActionResult> CrearConsulta([FromBody] CrearConsultaRequest request) =>
        this.ARespuesta(await _consultas.CrearAsync(request),
            consulta => CreatedAtAction(nameof(GetById), new { id = consulta.Id }, consulta));

    [HttpPost("{id}/confirmar")]
    public async Task<IActionResult> ConfirmarConsulta(int id) =>
        this.ARespuesta(await _consultas.ConfirmarAsync(id));

    [HttpPost("{id}/cancelar")]
    public async Task<IActionResult> CancelarConsulta(int id) =>
        this.ARespuesta(await _consultas.CancelarAsync(id));

    [HttpPost("{id}/inasistencia")]
    public async Task<IActionResult> MarcarInasistencia(int id) =>
        this.ARespuesta(await _consultas.MarcarInasistenciaAsync(id));

    [HttpPost("{id}/atencion")]
    public async Task<IActionResult> RegistrarAtencion(int id) =>
        this.ARespuesta(await _consultas.RegistrarAtencionAsync(id));
}
