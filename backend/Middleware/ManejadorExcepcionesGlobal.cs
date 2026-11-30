using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;

namespace ConsultasPlan.Middleware;

public sealed class ManejadorExcepcionesGlobal : IExceptionHandler
{
    private readonly ILogger<ManejadorExcepcionesGlobal> _logger;

    public ManejadorExcepcionesGlobal(ILogger<ManejadorExcepcionesGlobal> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        // Mismo identificador que ASP.NET pone en sus ProblemDetails, para que el código
        // que ve el usuario sea el que se busca en los logs.
        var traceId = Activity.Current?.Id ?? context.TraceIdentifier;

        _logger.LogError(exception, "Error no controlado en {Metodo} {Ruta}. TraceId: {TraceId}",
            context.Request.Method, context.Request.Path, traceId);

        // Nunca se devuelven detalles de la excepción, ni siquiera en Development: el
        // detalle queda en el log y el usuario recibe el código para reportarlo.
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(new
        {
            mensaje = "Ocurrió un error inesperado. Si el problema persiste, comunicate con soporte " +
                      $"indicando el código {traceId}.",
            traceId
        }, cancellationToken);
        return true;
    }
}
