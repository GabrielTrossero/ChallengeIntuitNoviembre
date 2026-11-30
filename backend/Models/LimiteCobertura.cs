namespace ConsultasPlan.Models;

public class LimiteCobertura
{
    public int Id { get; set; }
    public int CoberturaId { get; set; }
    public Cobertura? Cobertura { get; set; }
    public PeriodoLimite Periodo { get; set; }

    // Null: el límite cuenta las consultas de todas las modalidades.
    public ModalidadConsulta? Modalidad { get; set; }

    public int Cantidad { get; set; }
}
