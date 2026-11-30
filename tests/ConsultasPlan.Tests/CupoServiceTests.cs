using System.Data.Common;
using System.Text.Json;
using System.Text.Json.Serialization;
using ConsultasPlan.Dtos;
using ConsultasPlan.Models;
using ConsultasPlan.Options;
using ConsultasPlan.Services;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Time.Testing;

namespace ConsultasPlan.Tests;

public class CupoServiceTests : IDisposable
{
    private readonly BaseDeDatosEnMemoria _db = new();
    private readonly FakeTimeProvider _reloj = RelojDePrueba.EnHoraNegocio(new DateTime(2026, 11, 15, 12, 0, 0));
    private readonly Afiliado _afiliado;
    private readonly Profesional _nutricionista;
    private readonly Profesional _cardiologo;

    public CupoServiceTests()
    {
        _afiliado = _db.AgregarAfiliado();
        _nutricionista = _db.AgregarProfesional("Nutrición");
        _cardiologo = _db.AgregarProfesional("Cardiología");
    }

    public void Dispose() => _db.Dispose();

    private ConsultasService CrearServicioConsultas(TimeProvider? reloj = null)
    {
        var context = _db.CrearContexto();
        return new ConsultasService(context,
            Microsoft.Extensions.Options.Options.Create(new ReglasConsultasOptions { HorasMinimasCancelacion = 24 }),
            reloj ?? _reloj, new CupoService(context, reloj ?? _reloj));
    }

    private CupoService CrearServicioCupo(TimeProvider? reloj = null) => new(_db.CrearContexto(), reloj ?? _reloj);

    private Task<Resultado<Consulta>> Agendar(
        DateTime fechaHora, Profesional? profesional = null,
        ModalidadConsulta modalidad = ModalidadConsulta.Presencial, Afiliado? afiliado = null) =>
        CrearServicioConsultas().CrearAsync(new CrearConsultaRequest
        {
            AfiliadoId = (afiliado ?? _afiliado).Id,
            ProfesionalId = (profesional ?? _nutricionista).Id,
            Modalidad = modalidad,
            FechaHora = fechaHora
        });

    private Consulta Existente(
        DateTime fechaHora, EstadoConsulta estado = EstadoConsulta.Atendido,
        ModalidadConsulta modalidad = ModalidadConsulta.Presencial, Profesional? profesional = null, Afiliado? afiliado = null) =>
        _db.AgregarConsulta((afiliado ?? _afiliado).Id, (profesional ?? _nutricionista).Id, fechaHora, estado, modalidad);

    private static void Rechazado(Resultado resultado, string mensaje)
    {
        Assert.Equal(TipoFalla.ReglaNegocio, resultado.Falla?.Tipo);
        Assert.Equal(mensaje, resultado.Falla!.Mensaje);
    }

    private const string LimiteMensualNoviembre =
        "Alcanzó el límite de 1 consulta de nutrición presencial por mes (noviembre de 2026).";

    [Fact]
    public async Task CorteDeMes_LaConsultaDelUltimoMinutoDelMesNoCuentaParaElSiguiente()
    {
        Existente(new DateTime(2026, 11, 30, 23, 59, 0), EstadoConsulta.Pendiente);

        var primeroDeDiciembre = await Agendar(new DateTime(2026, 12, 1, 0, 0, 0));
        var mismoMes = await Agendar(new DateTime(2026, 11, 30, 8, 0, 0));

        Assert.True(primeroDeDiciembre.EsExito);
        Rechazado(mismoMes, LimiteMensualNoviembre);
    }

    [Fact]
    public async Task CorteDeAnio_ElTopeAnualSeReiniciaElPrimeroDeEnero()
    {
        for (var mes = 6; mes <= 11; mes++)
            Existente(new DateTime(2026, mes, 3, 10, 0, 0), EstadoConsulta.Confirmado);

        var finDeAnio = await Agendar(new DateTime(2026, 12, 31, 23, 0, 0));
        var inicioDeAnio = await Agendar(new DateTime(2027, 1, 1, 0, 0, 0));

        Rechazado(finDeAnio, "Alcanzó el límite de 6 consultas de nutrición presencial por año (2026).");
        Assert.True(inicioDeAnio.EsExito);
    }

    [Fact]
    public async Task ServidorEnUtc_ElPeriodoDeHoyEsElDeLaHoraDelNegocio()
    {
        // 01:00 UTC del 1/12 son las 22:00 del 30/11 en Buenos Aires: el mes en curso es noviembre.
        var reloj = RelojDePrueba.EnUtc(new DateTime(2026, 12, 1, 1, 0, 0));
        Existente(new DateTime(2026, 11, 10, 10, 0, 0));

        var cupos = (await CrearServicioCupo(reloj).ConsultarAsync(_afiliado.Id, null)).Valor!;
        var listado = await new AfiliadosService(_db.CrearContexto(), reloj, CrearServicioCupo(reloj)).ListarAsync(false);

        var mensual = cupos.Single(c => c.Periodo == PeriodoLimite.Mensual);
        Assert.Equal((new DateTime(2026, 11, 1), new DateTime(2026, 12, 1), 1), (mensual.Desde, mensual.Hasta, mensual.Usadas));
        Assert.Equal(cupos.Select(c => (c.Periodo, c.Usadas, c.Desde)), listado.Single().Cupos.Select(c => (c.Periodo, c.Usadas, c.Desde)));
    }

    [Fact]
    public async Task Cancelar_LiberaElCupo()
    {
        var primera = await Agendar(new DateTime(2026, 12, 10, 10, 0, 0));
        var segundaAntes = await Agendar(new DateTime(2026, 12, 20, 10, 0, 0));

        await CrearServicioConsultas().CancelarAsync(primera.Valor!.Id);
        var segundaDespues = await Agendar(new DateTime(2026, 12, 20, 10, 0, 0));

        Rechazado(segundaAntes, "Alcanzó el límite de 1 consulta de nutrición presencial por mes (diciembre de 2026).");
        Assert.True(segundaDespues.EsExito);
    }

    [Fact]
    public async Task Inasistencia_ConsumeCupo()
    {
        Existente(new DateTime(2026, 11, 2, 10, 0, 0), EstadoConsulta.Inasistencia);

        var resultado = await Agendar(new DateTime(2026, 11, 20, 10, 0, 0));

        Rechazado(resultado, LimiteMensualNoviembre);
    }

    [Fact]
    public async Task Virtual_NoConsumeElCupoPresencialYNoTieneTope()
    {
        Existente(new DateTime(2026, 11, 2, 10, 0, 0), modalidad: ModalidadConsulta.Virtual);

        var presencial = await Agendar(new DateTime(2026, 11, 20, 10, 0, 0));
        var virtualConCupoAgotado = await Agendar(new DateTime(2026, 11, 25, 10, 0, 0), modalidad: ModalidadConsulta.Virtual);

        Assert.True(presencial.EsExito);
        Assert.True(virtualConCupoAgotado.EsExito);
    }

    [Fact]
    public async Task EspecialidadSinCobertura_NoTieneTope()
    {
        for (var dia = 2; dia <= 8; dia++)
            Existente(new DateTime(2026, 11, dia, 10, 0, 0), profesional: _cardiologo);

        var resultado = await Agendar(new DateTime(2026, 11, 20, 10, 0, 0), _cardiologo);
        var cupos = (await CrearServicioCupo().ConsultarAsync(_afiliado.Id, null)).Valor!;

        Assert.True(resultado.EsExito);
        Assert.All(cupos, c => Assert.Equal("Nutrición", c.Especialidad.Nombre));
    }

    [Fact]
    public async Task LimiteSinModalidad_CuentaTodasLasModalidades()
    {
        using (var context = _db.CrearContexto())
        {
            context.Coberturas.Add(new Cobertura
            {
                PlanId = _afiliado.PlanId,
                EspecialidadId = _cardiologo.EspecialidadId,
                Limites = { new LimiteCobertura { Periodo = PeriodoLimite.Mensual, Modalidad = null, Cantidad = 1 } }
            });
            context.SaveChanges();
        }
        Existente(new DateTime(2026, 11, 2, 10, 0, 0), modalidad: ModalidadConsulta.Virtual, profesional: _cardiologo);

        var presencial = await Agendar(new DateTime(2026, 11, 20, 10, 0, 0), _cardiologo);
        var nutricionVirtual = await Agendar(new DateTime(2026, 11, 20, 10, 0, 0), _nutricionista, ModalidadConsulta.Virtual);

        Rechazado(presencial, "Alcanzó el límite de 1 consulta de cardiología por mes (noviembre de 2026).");
        Assert.True(nutricionVirtual.EsExito);
    }

    [Fact]
    public async Task Bloqueado_SeInformaElBloqueoAunqueNoTengaCupo()
    {
        var bloqueado = _db.AgregarAfiliado(bloqueado: true);
        Existente(new DateTime(2026, 11, 2, 10, 0, 0), afiliado: bloqueado);

        var resultado = await Agendar(new DateTime(2026, 11, 20, 10, 0, 0), afiliado: bloqueado);

        Rechazado(resultado, "El afiliado se encuentra bloqueado para agendar consultas.");
    }

    [Fact]
    public async Task HorarioOcupado_SeInformaAntesQueElCupo()
    {
        Existente(new DateTime(2026, 11, 2, 10, 0, 0));
        Existente(new DateTime(2026, 11, 20, 10, 0, 0), EstadoConsulta.Pendiente, afiliado: _db.AgregarAfiliado());

        var resultado = await Agendar(new DateTime(2026, 11, 20, 10, 0, 0));

        Rechazado(resultado, "El profesional ya tiene una consulta en ese horario.");
    }

    [Fact]
    public async Task Consultar_DevuelveUsadasYDisponiblesDeCadaLimite()
    {
        Existente(new DateTime(2026, 9, 3, 10, 0, 0));
        Existente(new DateTime(2026, 11, 2, 10, 0, 0));
        Existente(new DateTime(2026, 12, 5, 10, 0, 0), EstadoConsulta.Pendiente);
        Existente(new DateTime(2026, 10, 5, 10, 0, 0), EstadoConsulta.Cancelado);
        Existente(new DateTime(2025, 11, 5, 10, 0, 0));

        var resultado = await CrearServicioCupo().ConsultarAsync(_afiliado.Id, null);

        Assert.True(resultado.EsExito);
        Assert.Equal(
            new[]
            {
                (PeriodoLimite.Anual, 6, 3, 3, new DateTime(2026, 1, 1), new DateTime(2027, 1, 1)),
                (PeriodoLimite.Mensual, 1, 1, 0, new DateTime(2026, 11, 1), new DateTime(2026, 12, 1))
            },
            resultado.Valor!.Select(c => (c.Periodo, c.Cantidad, c.Usadas, c.Disponibles, c.Desde, c.Hasta)));
        Assert.All(resultado.Valor!, c =>
        {
            Assert.Equal("Nutrición", c.Especialidad.Nombre);
            Assert.Equal(ModalidadConsulta.Presencial, c.Modalidad);
        });
    }

    [Fact]
    public async Task Consultar_ConFechaDeReferencia_UsaElPeriodoDeEsaFecha()
    {
        Existente(new DateTime(2026, 3, 3, 10, 0, 0));

        var cupos = (await CrearServicioCupo().ConsultarAsync(_afiliado.Id, new DateTime(2026, 3, 20))).Valor!;

        Assert.Equal(new[] { 1, 1 }, cupos.Select(c => c.Usadas));
        Assert.Equal(new DateTime(2026, 3, 1), cupos.Single(c => c.Periodo == PeriodoLimite.Mensual).Desde);
    }

    [Fact]
    public async Task Consultar_AfiliadoInexistente_DevuelveNoEncontrado()
    {
        var resultado = await CrearServicioCupo().ConsultarAsync(999, null);

        Assert.Equal(TipoFalla.NoEncontrado, resultado.Falla?.Tipo);
    }

    [Fact]
    public async Task Consultar_ConMasUsadasQueLaCantidad_DisponiblesNoEsNegativo()
    {
        Existente(new DateTime(2026, 11, 2, 10, 0, 0));
        Existente(new DateTime(2026, 11, 3, 10, 0, 0));

        var cupos = (await CrearServicioCupo().ConsultarAsync(_afiliado.Id, null)).Valor!;

        var mensual = cupos.Single(c => c.Periodo == PeriodoLimite.Mensual);
        Assert.Equal((2, 0), (mensual.Usadas, mensual.Disponibles));
    }

    [Fact]
    public async Task Listado_CalculaElCupoDeCadaAfiliadoConUnaCantidadFijaDeConsultas()
    {
        var otro = _db.AgregarAfiliado();
        var sinUso = _db.AgregarAfiliado();
        var conOtroPlan = _db.AgregarAfiliado();
        using (var context = _db.CrearContexto())
        {
            var planBasico = new Plan { Nombre = "Plan Básico" };
            context.Planes.Add(planBasico);
            context.SaveChanges();
            context.Afiliados.Find(conOtroPlan.Id)!.PlanId = planBasico.Id;
            context.SaveChanges();
        }
        Existente(new DateTime(2026, 11, 2, 10, 0, 0));
        Existente(new DateTime(2026, 4, 2, 10, 0, 0));
        Existente(new DateTime(2026, 11, 3, 10, 0, 0), afiliado: otro);
        Existente(new DateTime(2026, 11, 4, 10, 0, 0), afiliado: conOtroPlan);
        var contador = new ContadorDeConsultas();
        var contexto = _db.CrearContexto(contador);

        var listado = await new AfiliadosService(contexto, _reloj, new CupoService(contexto, _reloj)).ListarAsync(false);

        // Afiliados, coberturas y uso agrupado: no crece con la cantidad de afiliados.
        Assert.Equal(3, contador.Cantidad);
        var usadas = listado.ToDictionary(a => a.Id, a => a.Cupos.Select(c => c.Usadas).ToArray());
        Assert.Equal(new[] { 2, 1 }, usadas[_afiliado.Id]);
        Assert.Equal(new[] { 1, 1 }, usadas[otro.Id]);
        Assert.Equal(new[] { 0, 0 }, usadas[sinUso.Id]);
        Assert.Empty(usadas[conOtroPlan.Id]);
    }

    [Fact]
    public async Task Listado_DevuelveCuposEnLugarDeConsultasUsadas()
    {
        var opcionesApi = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            ReferenceHandler = ReferenceHandler.IgnoreCycles,
            Converters = { new JsonStringEnumConverter() }
        };

        var listado = await new AfiliadosService(_db.CrearContexto(), _reloj, CrearServicioCupo()).ListarAsync(false);
        var json = JsonSerializer.SerializeToNode(listado.Single(), opcionesApi)!.AsObject();

        Assert.Equal(
            new[] { "id", "nombreCompleto", "dni", "email", "telefono", "planId", "plan", "bloqueado",
                    "fechaBloqueo", "createdAt", "isActive", "cupos" },
            json.Select(p => p.Key));
        Assert.Equal("Mensual", (string?)json["cupos"]![1]!["periodo"]);
    }

    private sealed class ContadorDeConsultas : DbCommandInterceptor
    {
        public int Cantidad { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Cantidad++;
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
