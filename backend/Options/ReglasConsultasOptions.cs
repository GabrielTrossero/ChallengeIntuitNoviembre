namespace ConsultasPlan.Options;

/// <summary>
/// Reglas de negocio parametrizables de las consultas.
/// Se configuran en la sección "ReglasConsultas" de appsettings.json.
/// No tienen valores por defecto: se validan al arrancar y la aplicación
/// no levanta si falta alguna o es inválida.
/// </summary>
public class ReglasConsultasOptions
{
    public const string Seccion = "ReglasConsultas";

    /// <summary>Anticipación mínima, en horas, para poder cancelar una consulta.</summary>
    public int HorasMinimasCancelacion { get; set; }
}
