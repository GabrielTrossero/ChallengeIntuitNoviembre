using ConsultasPlan.Models;

namespace ConsultasPlan.Dtos;

// Los mismos campos que la entidad (con los mismos nombres, para no cambiar el JSON) más el cupo
// calculado a la fecha del listado, que no se guarda en el afiliado.
public record AfiliadoListadoResponse(
    int Id,
    string NombreCompleto,
    string DNI,
    string Email,
    string Telefono,
    int PlanId,
    Plan? Plan,
    bool Bloqueado,
    DateTime? FechaBloqueo,
    DateTime createdAt,
    bool isActive,
    IReadOnlyList<CupoResponse> Cupos);
