using ConsultasPlan.Models;

namespace ConsultasPlan.Dtos;

// Un límite de la cobertura del plan con su uso en el período que contiene la fecha de referencia.
// Modalidad null: el límite cuenta las consultas de todas las modalidades. Hasta es exclusivo.
public record CupoResponse(
    Especialidad Especialidad,
    ModalidadConsulta? Modalidad,
    PeriodoLimite Periodo,
    int Cantidad,
    int Usadas,
    int Disponibles,
    DateTime Desde,
    DateTime Hasta);
