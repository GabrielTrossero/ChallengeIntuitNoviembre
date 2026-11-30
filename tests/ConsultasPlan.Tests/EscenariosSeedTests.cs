using ConsultasPlan.Data;
using ConsultasPlan.Dtos;
using ConsultasPlan.Models;
using ConsultasPlan.Options;
using ConsultasPlan.Services;
using Microsoft.Extensions.Time.Testing;

namespace ConsultasPlan.Tests;

// Los ocho escenarios que el seed arma para la política de cupo, con el resultado esperado
// de la tabla "Escenarios del seed" del documento técnico. El seed fecha las consultas en
// relación con "hoy": se fija a mediados de noviembre para que las de junio a octubre del
// escenario 2 queden en el pasado y quede margen para agendar en el mes y en el siguiente.
public class EscenariosSeedTests : IDisposable
{
    private readonly BaseDeDatosEnMemoria _db = new();
    private readonly FakeTimeProvider _reloj = RelojDePrueba.EnHoraNegocio(new DateTime(2026, 11, 15, 12, 0, 0));
    private readonly int _nutricionista;
    private readonly int _otraNutricionista;

    public EscenariosSeedTests()
    {
        using var context = _db.CrearContexto();
        DbSeeder.Seed(context, _reloj);
        _nutricionista = context.Profesionales.Single(p => p.NombreCompleto == "Lic. Julieta Arana").Id;
        _otraNutricionista = context.Profesionales.Single(p => p.NombreCompleto == "Lic. Tomás Ibarra").Id;
    }

    public void Dispose() => _db.Dispose();

    private int Afiliado(string dni)
    {
        using var context = _db.CrearContexto();
        return context.Afiliados.Single(a => a.DNI == dni).Id;
    }

    private Task<Resultado<Consulta>> Agendar(int afiliadoId, DateTime fechaHora, int? profesionalId = null)
    {
        var context = _db.CrearContexto();
        var servicio = new ConsultasService(context,
            Microsoft.Extensions.Options.Options.Create(new ReglasConsultasOptions { HorasMinimasCancelacion = 24 }),
            _reloj, new CupoService(context, _reloj));
        return servicio.CrearAsync(new CrearConsultaRequest
        {
            AfiliadoId = afiliadoId,
            ProfesionalId = profesionalId ?? _nutricionista,
            Modalidad = ModalidadConsulta.Presencial,
            FechaHora = fechaHora
        });
    }

    private async Task<List<CupoResponse>> Cupos(int afiliadoId, DateTime? fecha = null)
    {
        var resultado = await new CupoService(_db.CrearContexto(), _reloj).ConsultarAsync(afiliadoId, fecha);
        return resultado.Valor!;
    }

    private static void Rechazado(Resultado resultado, string mensaje)
    {
        Assert.Equal(TipoFalla.ReglaNegocio, resultado.Falla?.Tipo);
        Assert.Equal(mensaje, resultado.Falla!.Mensaje);
    }

    [Fact]
    public async Task Escenario1_SinConsultasDeNutricion_SePermite()
    {
        var resultado = await Agendar(Afiliado("28445123"), new DateTime(2026, 11, 20, 10, 0, 0));

        Assert.True(resultado.EsExito);
    }

    [Fact]
    public async Task Escenario2_CincoEnElAnio_LaSextaSePermiteYLaSeptimaNo()
    {
        var afiliado = Afiliado("31202456");

        var sexta = await Agendar(afiliado, new DateTime(2026, 11, 20, 10, 0, 0));
        var septima = await Agendar(afiliado, new DateTime(2026, 12, 10, 10, 0, 0));

        Assert.True(sexta.EsExito);
        Rechazado(septima, "Alcanzó el límite de 6 consultas de nutrición presencial por año (2026).");
    }

    [Fact]
    public async Task Escenario3_SeisEnElAnio_SeRechazaHastaElAnioSiguiente()
    {
        var afiliado = Afiliado("25789012");

        var esteAnio = await Agendar(afiliado, new DateTime(2026, 12, 10, 10, 0, 0));
        var anioSiguiente = await Agendar(afiliado, new DateTime(2027, 1, 12, 10, 0, 0));

        Rechazado(esteAnio, "Alcanzó el límite de 6 consultas de nutrición presencial por año (2026).");
        Assert.True(anioSiguiente.EsExito);
    }

    [Fact]
    public async Task Escenario4_UnaEnElMes_SeRechazaHastaElMesSiguiente()
    {
        var afiliado = Afiliado("35123789");

        var esteMes = await Agendar(afiliado, new DateTime(2026, 11, 20, 10, 0, 0));
        var mesSiguiente = await Agendar(afiliado, new DateTime(2026, 12, 3, 10, 0, 0));

        Rechazado(esteMes, "Alcanzó el límite de 1 consulta de nutrición presencial por mes (noviembre de 2026).");
        Assert.True(mesSiguiente.EsExito);
    }

    [Fact]
    public async Task Escenario5_VirtualYCancelada_NoCuentan()
    {
        var afiliado = Afiliado("29876543");

        var cuposOctubre = await Cupos(afiliado, new DateTime(2026, 10, 1));
        var resultado = await Agendar(afiliado, new DateTime(2026, 11, 20, 10, 0, 0));

        Assert.All(cuposOctubre, c => Assert.Equal(0, c.Usadas));
        Assert.True(resultado.EsExito);
    }

    [Fact]
    public async Task Escenario6_InasistenciaYPendiente_CuentanEnSusMeses()
    {
        var afiliado = Afiliado("33456789");

        // La inasistencia es de octubre (pasado, no se puede agendar ahí) y la pendiente, del 5 de diciembre.
        var cuposOctubre = await Cupos(afiliado, new DateTime(2026, 10, 1));
        var enDiciembre = await Agendar(afiliado, new DateTime(2026, 12, 15, 10, 0, 0));
        var enNoviembre = await Agendar(afiliado, new DateTime(2026, 11, 20, 10, 0, 0));

        Assert.Equal(new[] { (PeriodoLimite.Anual, 2), (PeriodoLimite.Mensual, 1) },
            cuposOctubre.Select(c => (c.Periodo, c.Usadas)));
        Rechazado(enDiciembre, "Alcanzó el límite de 1 consulta de nutrición presencial por mes (diciembre de 2026).");
        Assert.True(enNoviembre.EsExito);
    }

    [Fact]
    public async Task Escenario7_Bloqueado_SeRechazaPorBloqueo()
    {
        var resultado = await Agendar(Afiliado("27345678"), new DateTime(2026, 11, 20, 10, 0, 0));

        Rechazado(resultado, "El afiliado se encuentra bloqueado para agendar consultas.");
    }

    [Fact]
    public async Task Escenario8_NutricionDelAnioAnteriorYCardiologia_NoCuentan()
    {
        var afiliado = Afiliado("36901234");

        var cuposMarzo = await Cupos(afiliado, new DateTime(2026, 3, 1));
        var resultado = await Agendar(afiliado, new DateTime(2026, 11, 20, 10, 0, 0), _otraNutricionista);

        Assert.All(cuposMarzo, c => Assert.Equal(0, c.Usadas));
        Assert.True(resultado.EsExito);
    }
}
