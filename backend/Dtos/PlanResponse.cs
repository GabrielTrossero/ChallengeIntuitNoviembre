using ConsultasPlan.Models;

namespace ConsultasPlan.Dtos;

// Respuesta propia en lugar de la entidad: Plan oculta sus coberturas en el JSON para que,
// dentro de un afiliado, el plan se vea como { id, nombre }.
public record PlanResponse(int Id, string Nombre, IReadOnlyList<CoberturaResponse> Coberturas);

public record CoberturaResponse(int Id, Especialidad Especialidad, IReadOnlyList<LimiteCoberturaResponse> Limites);

// Modalidad null: el límite cuenta las consultas de todas las modalidades.
public record LimiteCoberturaResponse(int Id, PeriodoLimite Periodo, ModalidadConsulta? Modalidad, int Cantidad);
