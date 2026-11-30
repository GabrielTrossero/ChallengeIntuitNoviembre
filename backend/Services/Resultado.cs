namespace ConsultasPlan.Services;

public enum TipoFalla
{
    Validacion,
    ReglaNegocio,
    NoEncontrado,
    Conflicto
}

public sealed record Falla(TipoFalla Tipo, string? Mensaje, IReadOnlyDictionary<string, string>? Errores = null)
{
    public static Falla Validacion(Dictionary<string, string> errores) =>
        new(TipoFalla.Validacion, string.Join(" ", errores.Values), errores);

    public static Falla ReglaNegocio(string mensaje) => new(TipoFalla.ReglaNegocio, mensaje);

    // Sin mensaje cuando el recurso que no existe es el de la ruta: el 404 ya lo dice.
    public static Falla NoEncontrado(string? mensaje = null) => new(TipoFalla.NoEncontrado, mensaje);

    public static Falla Conflicto(string mensaje) => new(TipoFalla.Conflicto, mensaje);
}

public class Resultado
{
    protected Resultado(Falla? falla) => Falla = falla;

    public Falla? Falla { get; }
    public bool EsExito => Falla is null;

    public static Resultado Exito() => new(null);

    public static implicit operator Resultado(Falla falla) => new(falla);
}

public sealed class Resultado<T> : Resultado
{
    private Resultado(T? valor, Falla? falla) : base(falla) => Valor = valor;

    public T? Valor { get; }

    public static implicit operator Resultado<T>(T valor) => new(valor, null);
    public static implicit operator Resultado<T>(Falla falla) => new(default, falla);
}
