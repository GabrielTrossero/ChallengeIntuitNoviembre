using ConsultasPlan.Models;

namespace ConsultasPlan.Dtos;

// Campos anulables para que, si falta alguno, la validación manual responda
// { mensaje, errores } por campo en lugar del error genérico de ASP.NET.
public class CrearConsultaRequest
{
    public int? AfiliadoId { get; set; }
    public int? ProfesionalId { get; set; }
    public ModalidadConsulta? Modalidad { get; set; }
    public DateTime? FechaHora { get; set; }
    public string? Motivo { get; set; }
}
