using ConsultasPlan.Dtos;
using ConsultasPlan.Models;
using ConsultasPlan.Services;
using Microsoft.Extensions.Time.Testing;

namespace ConsultasPlan.Tests;

public class AfiliadosServiceTests : IDisposable
{
    private readonly BaseDeDatosEnMemoria _db = new();
    private readonly FakeTimeProvider _reloj = RelojDePrueba.EnHoraNegocio(new DateTime(2026, 6, 15, 12, 0, 0));

    public void Dispose() => _db.Dispose();

    private DateTime Ahora => _reloj.GetLocalNow().DateTime;

    private AfiliadosService CrearServicio()
    {
        var context = _db.CrearContexto();
        return new(context, _reloj, new CupoService(context, _reloj));
    }

    private static AfiliadoRequest RequestValido(string dni = "40111222") => new()
    {
        NombreCompleto = "Ana Prueba",
        Dni = dni,
        Email = "ana@test.com",
        Telefono = "1100000000"
    };

    [Fact]
    public async Task Listar_PorDefecto_ExcluyeDadosDeBaja()
    {
        var activo = _db.AgregarAfiliado();
        _db.AgregarAfiliado(activo: false);

        var afiliados = await CrearServicio().ListarAsync(incluirInactivos: false);

        Assert.Equal(new[] { activo.Id }, afiliados.Select(a => a.Id));
    }

    [Fact]
    public async Task Listar_IncluyendoInactivos_DevuelveTodos()
    {
        _db.AgregarAfiliado();
        _db.AgregarAfiliado(activo: false);

        var afiliados = await CrearServicio().ListarAsync(incluirInactivos: true);

        Assert.Equal(2, afiliados.Count);
    }

    [Fact]
    public async Task Obtener_DadoDeBaja_LoDevuelve()
    {
        var inactivo = _db.AgregarAfiliado(activo: false);

        var resultado = await CrearServicio().ObtenerAsync(inactivo.Id);

        Assert.True(resultado.EsExito);
        Assert.Equal(inactivo.Id, resultado.Valor!.Id);
    }

    [Fact]
    public async Task Obtener_Inexistente_DevuelveNoEncontradoSinMensaje()
    {
        var resultado = await CrearServicio().ObtenerAsync(999);

        Assert.Equal(TipoFalla.NoEncontrado, resultado.Falla?.Tipo);
        Assert.Null(resultado.Falla?.Mensaje);
    }

    [Fact]
    public async Task Crear_ConCamposVacios_DevuelveUnErrorPorCampo()
    {
        var resultado = await CrearServicio().CrearAsync(new AfiliadoRequest { NombreCompleto = "  " });

        Assert.Equal(TipoFalla.Validacion, resultado.Falla?.Tipo);
        Assert.Equal(new[] { "nombreCompleto", "dni", "email", "telefono" }, resultado.Falla!.Errores!.Keys);
        Assert.Equal(string.Join(" ", resultado.Falla.Errores.Values), resultado.Falla.Mensaje);
    }

    [Fact]
    public async Task Crear_Valido_GuardaActivoConDatosRecortados()
    {
        var request = RequestValido(" 40111222 ");
        request.NombreCompleto = "  Ana Prueba  ";

        var resultado = await CrearServicio().CrearAsync(request);

        Assert.True(resultado.EsExito);
        using var context = _db.CrearContexto();
        var guardado = await context.Afiliados.FindAsync(resultado.Valor!.Id);
        Assert.Equal("Ana Prueba", guardado!.NombreCompleto);
        Assert.Equal("40111222", guardado.DNI);
        Assert.True(guardado.isActive);
    }

    [Fact]
    public async Task Crear_ConDniDeAfiliadoActivo_DevuelveConflicto()
    {
        _db.AgregarAfiliado(dni: "40111222");

        var resultado = await CrearServicio().CrearAsync(RequestValido(" 40111222 "));

        Assert.Equal(TipoFalla.Conflicto, resultado.Falla?.Tipo);
        Assert.Equal("Ya existe un afiliado con el DNI 40111222.", resultado.Falla?.Mensaje);
    }

    [Fact]
    public async Task Crear_ConDniDeAfiliadoDadoDeBaja_DevuelveConflictoSugiriendoReactivar()
    {
        _db.AgregarAfiliado(dni: "40111222", activo: false);

        var resultado = await CrearServicio().CrearAsync(RequestValido());

        Assert.Equal(TipoFalla.Conflicto, resultado.Falla?.Tipo);
        Assert.Contains("Reactivalo", resultado.Falla?.Mensaje);
    }

    [Fact]
    public async Task Actualizar_Inexistente_DevuelveNoEncontradoAntesQueValidar()
    {
        var resultado = await CrearServicio().ActualizarAsync(999, new AfiliadoRequest());

        Assert.Equal(TipoFalla.NoEncontrado, resultado.Falla?.Tipo);
    }

    [Fact]
    public async Task Actualizar_ConDatosInvalidos_DevuelveValidacion()
    {
        var afiliado = _db.AgregarAfiliado();

        var resultado = await CrearServicio().ActualizarAsync(afiliado.Id, new AfiliadoRequest { NombreCompleto = "Ana" });

        Assert.Equal(TipoFalla.Validacion, resultado.Falla?.Tipo);
        Assert.Equal(new[] { "dni", "email", "telefono" }, resultado.Falla!.Errores!.Keys);
    }

    [Fact]
    public async Task Actualizar_ConservandoSuDni_NoEsConflicto()
    {
        var afiliado = _db.AgregarAfiliado(dni: "40111222");

        var resultado = await CrearServicio().ActualizarAsync(afiliado.Id, RequestValido("40111222"));

        Assert.True(resultado.EsExito);
    }

    [Fact]
    public async Task Actualizar_ConDniDeOtroAfiliado_DevuelveConflicto()
    {
        _db.AgregarAfiliado(dni: "40111222");
        var afiliado = _db.AgregarAfiliado();

        var resultado = await CrearServicio().ActualizarAsync(afiliado.Id, RequestValido("40111222"));

        Assert.Equal(TipoFalla.Conflicto, resultado.Falla?.Tipo);
    }

    [Fact]
    public async Task DarDeBaja_Inexistente_DevuelveNoEncontrado()
    {
        var resultado = await CrearServicio().DarDeBajaAsync(999);

        Assert.Equal(TipoFalla.NoEncontrado, resultado.Falla?.Tipo);
    }

    [Fact]
    public async Task DarDeBaja_SinConsultasAbiertas_LoDesactiva()
    {
        var afiliado = _db.AgregarAfiliado();
        var profesional = _db.AgregarProfesional();
        _db.AgregarConsulta(afiliado.Id, profesional.Id, Ahora.AddDays(-10), EstadoConsulta.Atendido);
        _db.AgregarConsulta(afiliado.Id, profesional.Id, Ahora.AddDays(-5), EstadoConsulta.Inasistencia);
        _db.AgregarConsulta(afiliado.Id, profesional.Id, Ahora.AddDays(5), EstadoConsulta.Cancelado);

        var resultado = await CrearServicio().DarDeBajaAsync(afiliado.Id);

        Assert.True(resultado.EsExito);
        using var context = _db.CrearContexto();
        Assert.False((await context.Afiliados.FindAsync(afiliado.Id))!.isActive);
    }

    [Fact]
    public async Task DarDeBaja_YaDadoDeBaja_DevuelveReglaNegocio()
    {
        var afiliado = _db.AgregarAfiliado(activo: false);

        var resultado = await CrearServicio().DarDeBajaAsync(afiliado.Id);

        Assert.Equal(TipoFalla.ReglaNegocio, resultado.Falla?.Tipo);
        Assert.Equal("El afiliado ya está dado de baja.", resultado.Falla?.Mensaje);
    }

    [Theory]
    [InlineData(EstadoConsulta.Pendiente)]
    [InlineData(EstadoConsulta.Confirmado)]
    public async Task DarDeBaja_ConConsultaFuturaSinCerrar_PideCancelarla(EstadoConsulta estado)
    {
        var afiliado = _db.AgregarAfiliado();
        var profesional = _db.AgregarProfesional();
        _db.AgregarConsulta(afiliado.Id, profesional.Id, Ahora.AddDays(3), estado);

        var resultado = await CrearServicio().DarDeBajaAsync(afiliado.Id);

        Assert.Equal(TipoFalla.ReglaNegocio, resultado.Falla?.Tipo);
        Assert.Equal("El afiliado tiene 1 consulta futura pendiente o confirmada. Cancelala antes de darlo de baja.",
            resultado.Falla?.Mensaje);
        await AfiliadoSigueActivo(afiliado.Id);
    }

    [Fact]
    public async Task DarDeBaja_ConConsultasPasadasSinCerrar_PideRegistrarAtencionOInasistencia()
    {
        var afiliado = _db.AgregarAfiliado();
        var profesional = _db.AgregarProfesional();
        _db.AgregarConsulta(afiliado.Id, profesional.Id, Ahora.AddDays(-3), EstadoConsulta.Pendiente);
        _db.AgregarConsulta(afiliado.Id, profesional.Id, Ahora.AddDays(-2), EstadoConsulta.Confirmado);

        var resultado = await CrearServicio().DarDeBajaAsync(afiliado.Id);

        Assert.Equal(TipoFalla.ReglaNegocio, resultado.Falla?.Tipo);
        Assert.Equal("El afiliado tiene 2 consultas pasadas sin cerrar. Registrá la atención o la inasistencia antes de darlo de baja.",
            resultado.Falla?.Mensaje);
        await AfiliadoSigueActivo(afiliado.Id);
    }

    [Fact]
    public async Task DarDeBaja_ConConsultasFuturasYPasadasSinCerrar_DetallaAmbas()
    {
        var afiliado = _db.AgregarAfiliado();
        var profesional = _db.AgregarProfesional();
        _db.AgregarConsulta(afiliado.Id, profesional.Id, Ahora.AddDays(2), EstadoConsulta.Pendiente);
        _db.AgregarConsulta(afiliado.Id, profesional.Id, Ahora.AddDays(4), EstadoConsulta.Confirmado);
        _db.AgregarConsulta(afiliado.Id, profesional.Id, Ahora.AddDays(-2), EstadoConsulta.Pendiente);

        var resultado = await CrearServicio().DarDeBajaAsync(afiliado.Id);

        Assert.Equal(
            "El afiliado tiene 2 consultas futuras pendientes o confirmadas (deben cancelarse) y 1 consulta pasada sin cerrar " +
            "(debe registrarse la atención o la inasistencia). Resolvelas antes de darlo de baja.",
            resultado.Falla?.Mensaje);
    }

    [Fact]
    public async Task DarDeBaja_NoCuentaConsultasDeOtrosAfiliados()
    {
        var afiliado = _db.AgregarAfiliado();
        var otro = _db.AgregarAfiliado();
        var profesional = _db.AgregarProfesional();
        _db.AgregarConsulta(otro.Id, profesional.Id, Ahora.AddDays(3), EstadoConsulta.Pendiente);

        var resultado = await CrearServicio().DarDeBajaAsync(afiliado.Id);

        Assert.True(resultado.EsExito);
    }

    [Fact]
    public async Task Reactivar_DadoDeBaja_LoActiva()
    {
        var afiliado = _db.AgregarAfiliado(activo: false);

        var resultado = await CrearServicio().ReactivarAsync(afiliado.Id);

        Assert.True(resultado.EsExito);
        await AfiliadoSigueActivo(afiliado.Id);
    }

    [Fact]
    public async Task Reactivar_Activo_DevuelveReglaNegocio()
    {
        var afiliado = _db.AgregarAfiliado();

        var resultado = await CrearServicio().ReactivarAsync(afiliado.Id);

        Assert.Equal(TipoFalla.ReglaNegocio, resultado.Falla?.Tipo);
        Assert.Equal("El afiliado ya está activo.", resultado.Falla?.Mensaje);
    }

    [Fact]
    public async Task Reactivar_Inexistente_DevuelveNoEncontrado()
    {
        var resultado = await CrearServicio().ReactivarAsync(999);

        Assert.Equal(TipoFalla.NoEncontrado, resultado.Falla?.Tipo);
    }

    private async Task AfiliadoSigueActivo(int id)
    {
        using var context = _db.CrearContexto();
        Assert.True((await context.Afiliados.FindAsync(id))!.isActive);
    }
}
