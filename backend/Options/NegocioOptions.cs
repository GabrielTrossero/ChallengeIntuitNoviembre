namespace ConsultasPlan.Options;

// Sin valor por defecto a propósito, igual que ReglasConsultasOptions: Program.cs
// valida al arrancar que la zona exista y la aplicación no levanta si no.
public class NegocioOptions
{
    public const string Seccion = "Negocio";

    // Id IANA (ej. "America/Argentina/Buenos_Aires"): .NET 8 lo resuelve también en Windows.
    public string ZonaHoraria { get; set; } = string.Empty;
}
