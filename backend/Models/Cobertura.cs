namespace ConsultasPlan.Models;

// Que exista la fila significa que el plan cubre la especialidad; los topes, si los hay, están en Limites.
public class Cobertura
{
    public int Id { get; set; }
    public int PlanId { get; set; }
    public Plan? Plan { get; set; }
    public int EspecialidadId { get; set; }
    public Especialidad? Especialidad { get; set; }
    public List<LimiteCobertura> Limites { get; set; } = new();
}
