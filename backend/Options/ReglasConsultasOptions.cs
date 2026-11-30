namespace ConsultasPlan.Options;

// Sin valores por defecto a propósito: Program.cs las valida al arrancar y la
// aplicación no levanta si falta alguna o es inválida.
public class ReglasConsultasOptions
{
    public const string Seccion = "ReglasConsultas";

    public int HorasMinimasCancelacion { get; set; }
}
