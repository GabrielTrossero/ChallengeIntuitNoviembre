using ConsultasPlan.Dtos;
using ConsultasPlan.Models;
using ConsultasPlan.Options;
using ConsultasPlan.Services;
using Microsoft.Extensions.Time.Testing;

namespace ConsultasPlan.Tests;

public class ConsultasServiceTests : IDisposable
{
    private readonly BaseDeDatosEnMemoria _db = new();
    private readonly FakeTimeProvider _reloj = RelojDePrueba.EnHoraNegocio(new DateTime(2026, 6, 15, 12, 0, 0));
    private readonly Afiliado _afiliado;
    private readonly Profesional _profesional;

    public ConsultasServiceTests()
    {
        _afiliado = _db.AgregarAfiliado();
        _profesional = _db.AgregarProfesional();
    }

    public void Dispose() => _db.Dispose();

    private ConsultasService CrearServicio(int horasMinimasCancelacion = 24, TimeProvider? reloj = null)
    {
        var context = _db.CrearContexto();
        return new(context,
            Microsoft.Extensions.Options.Options.Create(
                new ReglasConsultasOptions { HorasMinimasCancelacion = horasMinimasCancelacion }),
            reloj ?? _reloj,
            new CupoService(context, reloj ?? _reloj));
    }

    private DateTime Ahora => _reloj.GetLocalNow().DateTime;

    private DateTime EnDias(int dias) => Ahora.Date.AddDays(dias).AddHours(10);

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
        request.FechaHora = Ahora.AddMinutes(-1);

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
        var consulta = AgregarConsulta(Ahora.AddHours(-1));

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
        var pasada = AgregarConsulta(Ahora.AddHours(-1), estadoFinal);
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
        var consulta = AgregarConsulta(Ahora.AddHours(25), estado);

        var resultado = await CrearServicio().CancelarAsync(consulta.Id);

        Assert.True(resultado.EsExito);
        Assert.Equal(EstadoConsulta.Cancelado, await EstadoGuardado(consulta.Id));
    }

    [Fact]
    public async Task Cancelar_ConMenosAnticipacionQueLaMinima_DevuelveReglaNegocio()
    {
        var consulta = AgregarConsulta(Ahora.AddHours(23));

        var resultado = await CrearServicio().CancelarAsync(consulta.Id);

        Assert.Equal(TipoFalla.ReglaNegocio, resultado.Falla?.Tipo);
        Assert.Equal("No se puede cancelar con menos de 24 horas de anticipación.", resultado.Falla?.Mensaje);
        Assert.Equal(EstadoConsulta.Pendiente, await EstadoGuardado(consulta.Id));
    }

    [Fact]
    public async Task Cancelar_UsaLaAnticipacionConfigurada()
    {
        var consulta = AgregarConsulta(Ahora.AddHours(30));

        var conMinimo48 = await CrearServicio(horasMinimasCancelacion: 48).CancelarAsync(consulta.Id);
        var conMinimo24 = await CrearServicio(horasMinimasCancelacion: 24).CancelarAsync(consulta.Id);

        Assert.Equal("No se puede cancelar con menos de 48 horas de anticipación.", conMinimo48.Falla?.Mensaje);
        Assert.True(conMinimo24.EsExito);
    }

    [Fact]
    public async Task MarcarInasistencia_ConsultaPasada_LaRegistra()
    {
        var consulta = AgregarConsulta(Ahora.AddHours(-1), EstadoConsulta.Confirmado);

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
        var consulta = AgregarConsulta(Ahora.AddMinutes(-1));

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
        var consulta = AgregarConsulta(new DateTime(Ahora.Year - 1, 6, 1, 10, 0, 0));

        var resultado = await CrearServicio().RegistrarAtencionAsync(consulta.Id);

        Assert.Equal("Solo se pueden registrar atenciones de consultas del año en curso.", resultado.Falla?.Mensaje);
    }

    // Servidor en UTC: a las 23:30 UTC son las 20:30 en el negocio, así que un turno
    // de las 22:00 todavía no pasó aunque el reloj del servidor ya lo haya superado.
    [Fact]
    public async Task ServidorEnUtc_TurnoPosteriorALaHoraDelNegocio_SeTrataComoFuturo()
    {
        var reloj = RelojDePrueba.EnUtc(new DateTime(2026, 6, 15, 23, 30, 0));
        var turno = new DateTime(2026, 6, 15, 22, 0, 0);
        var aConfirmar = AgregarConsulta(turno);
        var aMarcarInasistencia = AgregarConsulta(turno, EstadoConsulta.Confirmado);
        var request = RequestValido();
        request.FechaHora = turno.AddMinutes(30);

        var confirmacion = await CrearServicio(reloj: reloj).ConfirmarAsync(aConfirmar.Id);
        var inasistencia = await CrearServicio(reloj: reloj).MarcarInasistenciaAsync(aMarcarInasistencia.Id);
        var alta = await CrearServicio(reloj: reloj).CrearAsync(request);

        Assert.True(confirmacion.EsExito);
        Assert.Equal("No se puede registrar una inasistencia sobre una consulta futura.", inasistencia.Falla?.Mensaje);
        Assert.True(alta.EsExito);
    }

    // Corte de año: a las 01:00 UTC del 1/1 en el negocio todavía es 31/12 (22:00),
    // así que un turno del 31/12 sigue siendo del año en curso.
    [Fact]
    public async Task ServidorEnUtc_AtencionDel31DeDiciembreTrasLaMedianocheUtc_SeAcepta()
    {
        var reloj = RelojDePrueba.EnUtc(new DateTime(2027, 1, 1, 1, 0, 0));
        var consulta = AgregarConsulta(new DateTime(2026, 12, 31, 21, 0, 0), EstadoConsulta.Confirmado);

        var resultado = await CrearServicio(reloj: reloj).RegistrarAtencionAsync(consulta.Id);

        Assert.True(resultado.EsExito);
        Assert.Equal(EstadoConsulta.Atendido, await EstadoGuardado(consulta.Id));
    }

    // 13:00 UTC = 10:00 en el negocio: la anticipación se cuenta desde las 10:00.
    [Theory]
    [InlineData(12, true)]  // 26 hs; medida contra la hora UTC serían 23 hs y se rechazaría
    [InlineData(9, false)]  // 23 hs: sigue rechazándose
    public async Task ServidorEnUtc_AnticipacionParaCancelar_SeMideEnHoraDelNegocio(int horaDelTurno, bool sePuedeCancelar)
    {
        var reloj = RelojDePrueba.EnUtc(new DateTime(2026, 6, 15, 13, 0, 0));
        var consulta = AgregarConsulta(new DateTime(2026, 6, 16, horaDelTurno, 0, 0));

        var resultado = await CrearServicio(reloj: reloj).CancelarAsync(consulta.Id);

        Assert.Equal(sePuedeCancelar, resultado.EsExito);
    }

    [Fact]
    public async Task Crear_GuardaLaFechaDeCreacionEnUtc()
    {
        var resultado = await CrearServicio().CrearAsync(RequestValido());

        Assert.Equal(new DateTime(2026, 6, 15, 15, 0, 0), resultado.Valor!.FechaCreacion);
    }

    [Fact]
    public async Task Listar_CalculaLasAccionesDisponiblesDeCadaConsulta()
    {
        var futura = AgregarConsulta(EnDias(5));
        var pasada = AgregarConsulta(EnDias(-1));

        var consultas = await CrearServicio().ListarAsync();

        Assert.Equal(new[] { EstadoConsulta.Confirmado, EstadoConsulta.Cancelado },
            consultas.Single(c => c.Id == futura.Id).AccionesDisponibles);
        Assert.Equal(new[] { EstadoConsulta.Atendido, EstadoConsulta.Inasistencia },
            consultas.Single(c => c.Id == pasada.Id).AccionesDisponibles);
    }

    [Fact]
    public async Task Obtener_CalculaLasAccionesConElPlazoConfigurado()
    {
        var consulta = AgregarConsulta(Ahora.AddHours(30));

        var resultado = await CrearServicio(horasMinimasCancelacion: 48).ObtenerAsync(consulta.Id);

        Assert.Equal(new[] { EstadoConsulta.Confirmado }, resultado.Valor!.AccionesDisponibles);
    }

    [Fact]
    public async Task Crear_DevuelveLasAccionesDisponibles()
    {
        var resultado = await CrearServicio().CrearAsync(RequestValido());

        Assert.Equal(new[] { EstadoConsulta.Confirmado, EstadoConsulta.Cancelado }, resultado.Valor!.AccionesDisponibles);
    }

    [Fact]
    public async Task Confirmar_DevuelveLasAccionesDelNuevoEstado()
    {
        var consulta = AgregarConsulta(EnDias(5));

        var resultado = await CrearServicio().ConfirmarAsync(consulta.Id);

        Assert.Equal(new[] { EstadoConsulta.Cancelado }, resultado.Valor!.AccionesDisponibles);
    }

    [Fact]
    public async Task AccionesQueCierranLaConsulta_DevuelvenSinAccionesDisponibles()
    {
        var aCancelar = AgregarConsulta(EnDias(5));
        var aMarcarInasistencia = AgregarConsulta(EnDias(-1));
        var aAtender = AgregarConsulta(EnDias(-2));

        var cancelada = await CrearServicio().CancelarAsync(aCancelar.Id);
        var inasistencia = await CrearServicio().MarcarInasistenciaAsync(aMarcarInasistencia.Id);
        var atendida = await CrearServicio().RegistrarAtencionAsync(aAtender.Id);

        Assert.Empty(cancelada.Valor!.AccionesDisponibles!);
        Assert.Empty(inasistencia.Valor!.AccionesDisponibles!);
        Assert.Empty(atendida.Valor!.AccionesDisponibles!);
    }
}
