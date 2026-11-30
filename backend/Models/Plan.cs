using System.Text.Json.Serialization;

namespace ConsultasPlan.Models;

public class Plan
{
    // Plan que reciben los afiliados nuevos: el alta no permite elegirlo.
    public const string NombrePorDefecto = "Plan Integral";

    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;

    // Fuera del JSON para que el plan de un afiliado se serialice siempre como { id, nombre }:
    // las coberturas se exponen en GET /planes.
    [JsonIgnore]
    public List<Cobertura> Coberturas { get; set; } = new();
}
