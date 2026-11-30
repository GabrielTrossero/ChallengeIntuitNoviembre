using Microsoft.AspNetCore.Mvc;
using ConsultasPlan.Services;

namespace ConsultasPlan.Helpers;

public static class ResultadoExtensions
{
    public static IActionResult ARespuesta<T>(
        this ControllerBase controller, Resultado<T> resultado, Func<T, IActionResult>? alExito = null)
    {
        if (resultado.Falla is not null) return ARespuestaDeFalla(controller, resultado.Falla);
        return alExito is null ? controller.Ok(resultado.Valor) : alExito(resultado.Valor!);
    }

    public static IActionResult ARespuesta(
        this ControllerBase controller, Resultado resultado, Func<IActionResult> alExito) =>
        resultado.Falla is null ? alExito() : ARespuestaDeFalla(controller, resultado.Falla);

    private static IActionResult ARespuestaDeFalla(ControllerBase controller, Falla falla) => falla.Tipo switch
    {
        TipoFalla.Validacion => controller.BadRequest(new { mensaje = falla.Mensaje, errores = falla.Errores }),
        TipoFalla.ReglaNegocio => controller.BadRequest(new { mensaje = falla.Mensaje }),
        TipoFalla.NoEncontrado => falla.Mensaje is null
            ? controller.NotFound()
            : controller.NotFound(new { mensaje = falla.Mensaje }),
        TipoFalla.Conflicto => controller.Conflict(new { mensaje = falla.Mensaje }),
        _ => throw new ArgumentOutOfRangeException(nameof(falla), falla.Tipo, null)
    };
}
