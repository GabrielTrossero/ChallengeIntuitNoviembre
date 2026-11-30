using ConsultasPlan.Dtos;
using ConsultasPlan.Models;
using ConsultasPlan.Options;
using ConsultasPlan.Services;

namespace ConsultasPlan.Tests;

// Las fechas son relativas a DateTime.Now porque el servicio todavía lee el reloj del sistema.
public class ConsultasServiceTests : IDisposable
{
    private readonly BaseDeDatosEnMemoria _db = new();
    private readonly Afiliado _afiliado;
    private readonly Profesional _profesional;

    public ConsultasServiceTests()
    {
        _afiliado = _db.AgregarAfiliado();
        _profesional = _db.AgregarProfesional();
    }

    public void Dispose() => _db.Dispose();

    private ConsultasService CrearServicio(int horasMinimasCancelacion = 24) =>
        new(_db.CrearContexto(),
            Microsoft.Extensions.Options.Options.Create(
                new ReglasConsultasOptions { HorasMinimasCancelacion = horasMinimasCancelacion }),
            TimeProvider.System);

    private static DateTime EnDias(int dias) => DateTime.Today.AddDays(dias).AddHours(10);

    private CrearConsultaRequest RequestValido() => new()
    {
        AfiliadoId = _afiliado.Id,
        ProfesionalId = _profesional.Id,
        Modalidad = ModalidadConsulta.Presencial,
        FechaHora = EnDias(5),
        Motivo = "  Control  "
    };

    private Consulta AgregarConsulta(DateTime fechaHora, EstadoConsulta estado = EstadoConsulta.Pendiente) =>
        _db.AgregarConsulta(_afiliado.Id, _profesional.Id, fechaHora, estado);

    private async Task<EstadoConsulta> EstadoGuardado(int id)
    {
        using var context = _db.CrearContexto();
        return (await context.Consultas.FindAsync(id))!.Estado;
    }

    [Fact]
    public async Task Crear_ConRequestVacio_DevuelveUnErrorPorCampoObligatorio()
    {
        var resultado = await CrearServicio().CrearAsync(new CrearConsultaRequest());

        Assert.Equal(TipoFalla.Validacion, resultado.Falla?.Tipo);
        Assert.Equal(new[] { "afiliadoId", "profesionalId", "modalidad", "fechaHora" }, resultado.Falla!.Errores!.Keys);
    }

    [Fact]
    public async Task Crear_ConIdsNoPositivos_LosTrataComoFaltantes()
    {
        var request = RequestValido();
        request.AfiliadoId = 0;
        request.ProfesionalId = -1;

        var resultado = await CrearServicio().CrearAsync(request);

        Assert.Equal("El afiliado es obligatorio.", resultado.Falla?.Errores?["afiliadoId"]);
        Assert.Equal("El profesional es obligatorio.", resultado.Falla?.Errores?["profesionalId"]);
    }

    [Fact]
    public async Task Crear_ConModalidadInexistente_DevuelveErrorDeModalidad()
    {
        var request = RequestValido();
        request.Modalidad = (ModalidadConsulta)7;

        var resultado = await CrearServicio().CrearAsync(request);

        Assert.Equal("La modalidad no es válida.", resultado.Falla?.Errores?["modalidad"]);
    }

    [Fact]
    public async Task Crear_ConFechaPasada_DevuelveErrorDeFecha()
    {
        var request = RequestValido();
        request.FechaHora = DateTime.Now.AddMinutes(-1);

        var resultado = await CrearServicio().CrearAsync(request);

        Assert.Equal(TipoFalla.Validacion, resultado.Falla?.Tipo);
        Assert.Equal("La fecha y hora debe ser posterior al momento actual.", resultado.Falla?.Errores?["fechaHora"]);
    }

    [Fact]
    public async Task Crear_ConAfiliadoInexistente_DevuelveNoEncontradoConMensaje()
    {
        var request = RequestValido();
        request.AfiliadoId = 999;

        var resultado = await CrearServicio().CrearAsync(request);

        Assert.Equal(TipoFalla.NoEncontrado, resultado.Falla?.Tipo);
        Assert.Equal("Afiliado no encontrado.", resultado.Falla?.Mensaje);
    }

    [Fact]
    public async Task Crear_ConAfiliadoDadoDeBaja_DevuelveReglaNegocio()
    {
        var request = RequestValido();
        request.AfiliadoId = _db.AgregarAfiliado(activo: false).Id;

        var resultado = await CrearServicio().CrearAsync(request);

        Assert.Equal(TipoFalla.ReglaNegocio, resultado.Falla?.Tipo);
        Assert.Equal("El afiliado está dado de baja y no puede agendar consultas.", resultado.Falla?.Mensaje);
    }

    [Fact]
    public async Task Crear_ConAfiliadoBloqueado_DevuelveReglaNegocio()
    {
        var request = RequestValido();
        request.AfiliadoId = _db.AgregarAfiliado(bloqueado: true).Id;

        var resultado = await CrearServicio().CrearAsync(request);

        Assert.Equal(TipoFalla.ReglaNegocio, resultado.Falla?.Tipo);
        Assert.Equal("El afiliado se encuentra bloqueado para agendar consultas.", resultado.Falla?.Mensaje);
    }

    [Fact]
    public async Task Crear_ConProfesionalInexistente_DevuelveNoEncontradoConMensaje()
    {
        var request = RequestValido();
        request.ProfesionalId = 999;

        var resultado = await CrearServicio().CrearAsync(request);

        Assert.Equal(TipoFalla.NoEncontrado, resultado.Falla?.Tipo);
        Assert.Equal("Profesional no encontrado.", resultado.Falla?.Mensaje);
    }

    [Fact]
    public async Task Crear_ConProfesionalOcupadoEnEseHorario_DevuelveReglaNegocio()
    {
        AgregarConsulta(EnDias(5), EstadoConsulta.Confirmado);

        var resultado = await CrearServicio().CrearAsync(RequestValido());

        Assert.Equal(TipoFalla.ReglaNegocio, resultado.Falla?.Tipo);
        Assert.Equal("El profesional ya tiene una consulta en ese horario.", resultado.Falla?.Mensaje);
    }

    [Fact]
    public async Task Crear_EnHorarioDeUnaConsultaCancelada_LaPermite()
    {
        AgregarConsulta(EnDias(5), EstadoConsulta.Cancelado);

        var resultado = await CrearServicio().CrearAsync(RequestValido());

        Assert.True(resultado.EsExito);
    }

    [Fact]
    public async Task Crear_Valida_QuedaPendienteConMotivoRecortado()
    {
        var resultado = await CrearServicio().CrearAsync(RequestValido());

        Assert.True(resultado.EsExito);
        using var context = _db.CrearContexto();
        var guardada = await context.Consultas.FindAsync(resultado.Valor!.Id);
        Assert.Equal(EstadoConsulta.Pendiente, guardada!.Estado);
        Assert.Equal("Control", guardada.Motivo);
    }

    [Fact]
    public async Task Obtener_Inexistente_DevuelveNoEncontradoSinMensaje()
    {
        var resultado = await CrearServicio().ObtenerAsync(999);

        Assert.Equal(TipoFalla.NoEncontrado, resultado.Falla?.Tipo);
        Assert.Null(resultado.Falla?.Mensaje);
    }

    [Fact]
    public async Task Obtener_Existente_IncluyeAfiliadoYProfesional()
    {
        var consulta = AgregarConsulta(EnDias(5));

        var resultado = await CrearServicio().ObtenerAsync(consulta.Id);

        Assert.NotNull(resultado.Valor!.Afiliado);
        Assert.NotNull(resultado.Valor.Profesional);
    }

    [Fact]
    public async Task Confirmar_PendienteFutura_LaConfirma()
    {
        var consulta = AgregarConsulta(EnDias(5));

        var resultado = await CrearServicio().ConfirmarAsync(consulta.Id);

        Assert.True(resultado.EsExito);
        Assert.Equal(EstadoConsulta.Confirmado, await EstadoGuardado(consulta.Id));
    }

    [Fact]
    public async Task Confirmar_PendientePasada_DevuelveReglaNegocio()
    {
        var consulta = AgregarConsulta(DateTime.Now.AddHours(-1));

        var resultado = await CrearServicio().ConfirmarAsync(consulta.Id);

        Assert.Equal("No se puede confirmar una consulta cuya fecha ya pasó.", resultado.Falla?.Mensaje);
        Assert.Equal(EstadoConsulta.Pendiente, await EstadoGuardado(consulta.Id));
    }

    [Fact]
    public async Task Confirmar_YaConfirmada_DevuelveTransicionInvalida()
    {
        var consulta = AgregarConsulta(EnDias(5), EstadoConsulta.Confirmado);

        var resultado = await CrearServicio().ConfirmarAsync(consulta.Id);

        Assert.Equal("No se puede pasar una consulta en estado Confirmado a Confirmado.", resultado.Falla?.Mensaje);
    }

    [Theory]
    [InlineData(EstadoConsulta.Cancelado)]
    [InlineData(EstadoConsulta.Atendido)]
    [InlineData(EstadoConsulta.Inasistencia)]
    public async Task Acciones_SobreConsultaCerrada_DevuelvenTransicionInvalida(EstadoConsulta estadoFinal)
    {
        var futura = AgregarConsulta(EnDias(5), estadoFinal);
        var pasada = AgregarConsulta(DateTime.Now.AddHours(-1), estadoFinal);
        var servicio = CrearServicio();

        var resultados = new[]
        {
            (Destino: EstadoConsulta.Confirmado, Resultado: await servicio.ConfirmarAsync(futura.Id)),
            (Destino: EstadoConsulta.Cancelado, Resultado: await servicio.CancelarAsync(futura.Id)),
            (Destino: EstadoConsulta.Inasistencia, Resultado: await servicio.MarcarInasistenciaAsync(pasada.Id)),
            (Destino: EstadoConsulta.Atendido, Resultado: await servicio.RegistrarAtencionAsync(pasada.Id))
        };

        foreach (var (destino, resultado) in resultados)
        {
            Assert.Equal(TipoFalla.ReglaNegocio, resultado.Falla?.Tipo);
            Assert.Equal($"No se puede pasar una consulta en estado {estadoFinal} a {destino}.", resultado.Falla?.Mensaje);
        }
    }

    [Fact]
    public async Task Acciones_SobreConsultaInexistente_DevuelvenNoEncontradoSinMensaje()
    {
        var servicio = CrearServicio();

        foreach (var resultado in new[]
                 {
                     await servicio.ConfirmarAsync(999),
                     await servicio.CancelarAsync(999),
                     await servicio.MarcarInasistenciaAsync(999),
                     await servicio.RegistrarAtencionAsync(999)
                 })
        {
            Assert.Equal(TipoFalla.NoEncontrado, resultado.Falla?.Tipo);
            Assert.Null(resultado.Falla?.Mensaje);
        }
    }

    [Theory]
    [InlineData(EstadoConsulta.Pendiente)]
    [InlineData(EstadoConsulta.Confirmado)]
    public async Task Cancelar_ConMasAnticipacionQueLaMinima_LaCancela(EstadoConsulta estado)
    {
        var consulta = AgregarConsulta(DateTime.Now.AddHours(25), estado);

        var resultado = await CrearServicio().CancelarAsync(consulta.Id);

        Assert.True(resultado.EsExito);
        Assert.Equal(EstadoConsulta.Cancelado, await EstadoGuardado(consulta.Id));
    }

    [Fact]
    public async Task Cancelar_ConMenosAnticipacionQueLaMinima_DevuelveReglaNegocio()
    {
        var consulta = AgregarConsulta(DateTime.Now.AddHours(23));

        var resultado = await CrearServicio().CancelarAsync(consulta.Id);

        Assert.Equal(TipoFalla.ReglaNegocio, resultado.Falla?.Tipo);
        Assert.Equal("No se puede cancelar con menos de 24 horas de anticipación.", resultado.Falla?.Mensaje);
        Assert.Equal(EstadoConsulta.Pendiente, await EstadoGuardado(consulta.Id));
    }

    [Fact]
    public async Task Cancelar_UsaLaAnticipacionConfigurada()
    {
        var consulta = AgregarConsulta(DateTime.Now.AddHours(30));

        var conMinimo48 = await CrearServicio(horasMinimasCancelacion: 48).CancelarAsync(consulta.Id);
        var conMinimo24 = await CrearServicio(horasMinimasCancelacion: 24).CancelarAsync(consulta.Id);

        Assert.Equal("No se puede cancelar con menos de 48 horas de anticipación.", conMinimo48.Falla?.Mensaje);
        Assert.True(conMinimo24.EsExito);
    }

    [Fact]
    public async Task MarcarInasistencia_ConsultaPasada_LaRegistra()
    {
        var consulta = AgregarConsulta(DateTime.Now.AddHours(-1), EstadoConsulta.Confirmado);

        var resultado = await CrearServicio().MarcarInasistenciaAsync(consulta.Id);

        Assert.True(resultado.EsExito);
        Assert.Equal(EstadoConsulta.Inasistencia, await EstadoGuardado(consulta.Id));
    }

    [Fact]
    public async Task MarcarInasistencia_ConsultaFutura_DevuelveReglaNegocio()
    {
        var consulta = AgregarConsulta(EnDias(5));

        var resultado = await CrearServicio().MarcarInasistenciaAsync(consulta.Id);

        Assert.Equal("No se puede registrar una inasistencia sobre una consulta futura.", resultado.Falla?.Mensaje);
    }

    [Fact]
    public async Task RegistrarAtencion_ConsultaPasadaDelAnio_LaRegistra()
    {
        var consulta = AgregarConsulta(DateTime.Now.AddMinutes(-1));

        var resultado = await CrearServicio().RegistrarAtencionAsync(consulta.Id);

        Assert.True(resultado.EsExito);
        Assert.Equal(EstadoConsulta.Atendido, await EstadoGuardado(consulta.Id));
    }

    [Fact]
    public async Task RegistrarAtencion_ConsultaFutura_DevuelveReglaNegocio()
    {
        var consulta = AgregarConsulta(EnDias(5));

        var resultado = await CrearServicio().RegistrarAtencionAsync(consulta.Id);

        Assert.Equal("No se puede registrar la atención de una consulta futura.", resultado.Falla?.Mensaje);
    }

    [Fact]
    public async Task RegistrarAtencion_ConsultaDelAnioAnterior_DevuelveReglaNegocio()
    {
        var consulta = AgregarConsulta(new DateTime(DateTime.Now.Year - 1, 6, 1, 10, 0, 0));

        var resultado = await CrearServicio().RegistrarAtencionAsync(consulta.Id);

        Assert.Equal("Solo se pueden registrar atenciones de consultas del año en curso.", resultado.Falla?.Mensaje);
    }
}
