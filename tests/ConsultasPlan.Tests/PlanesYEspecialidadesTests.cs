using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using ConsultasPlan.Dtos;
using ConsultasPlan.Models;
using ConsultasPlan.Options;
using ConsultasPlan.Services;
using Microsoft.Extensions.Time.Testing;

namespace ConsultasPlan.Tests;

public class PlanesYEspecialidadesTests : IDisposable
{
    // Las mismas opciones que configura Program.cs para los controllers.
    private static readonly JsonSerializerOptions OpcionesApi = new(JsonSerializerDefaults.Web)
    {
        ReferenceHandler = ReferenceHandler.IgnoreCycles,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly BaseDeDatosEnMemoria _db = new();
    private readonly FakeTimeProvider _reloj = RelojDePrueba.EnHoraNegocio(new DateTime(2026, 6, 15, 12, 0, 0));

    public void Dispose() => _db.Dispose();

    private ConsultasService CrearServicioConsultas()
    {
        var context = _db.CrearContexto();
        return new(context,
            Microsoft.Extensions.Options.Options.Create(new ReglasConsultasOptions { HorasMinimasCancelacion = 24 }),
            _reloj,
            new CupoService(context, _reloj));
    }

    private AfiliadosService CrearServicioAfiliados()
    {
        var context = _db.CrearContexto();
        return new(context, _reloj, new CupoService(context, _reloj));
    }

    private static JsonObject ComoJson(object valor) =>
        JsonSerializer.SerializeToNode(valor, OpcionesApi)!.AsObject();

    private static void EsIdYNombre(JsonNode? nodo, string nombreEsperado)
    {
        var objeto = Assert.IsType<JsonObject>(nodo);
        Assert.Equal(new[] { "id", "nombre" }, objeto.Select(p => p.Key));
        Assert.Equal(nombreEsperado, (string?)objeto["nombre"]);
    }

    [Fact]
    public async Task Especialidades_Listar_DevuelveTodas()
    {
        _db.AgregarProfesional("Cardiología");

        var especialidades = await new EspecialidadesService(_db.CrearContexto()).ListarAsync();

        Assert.Equal(new[] { "Nutrición", "Cardiología" }, especialidades.Select(e => e.Nombre));
    }

    [Fact]
    public async Task Planes_Listar_DevuelveCadaPlanConSusCoberturasYLimites()
    {
        using (var context = _db.CrearContexto())
        {
            context.Planes.Add(new Plan { Nombre = "Plan Básico" });
            context.SaveChanges();
        }

        var planes = await new PlanesService(_db.CrearContexto()).ListarAsync();

        Assert.Equal(new[] { "Plan Integral", "Plan Básico" }, planes.Select(p => p.Nombre));
        var cobertura = Assert.Single(planes[0].Coberturas);
        Assert.Equal("Nutrición", cobertura.Especialidad.Nombre);
        Assert.Equal(
            new[]
            {
                (PeriodoLimite.Anual, (ModalidadConsulta?)ModalidadConsulta.Presencial, 6),
                (PeriodoLimite.Mensual, (ModalidadConsulta?)ModalidadConsulta.Presencial, 1)
            },
            cobertura.Limites.Select(l => (l.Periodo, l.Modalidad, l.Cantidad)));
        Assert.Empty(planes[1].Coberturas);
    }

    [Fact]
    public async Task Planes_Listar_FormaDeLaRespuesta()
    {
        var planes = await new PlanesService(_db.CrearContexto()).ListarAsync();

        var json = JsonSerializer.SerializeToNode(planes, OpcionesApi)!.AsArray();
        var plan = json.Single()!.AsObject();
        Assert.Equal(new[] { "id", "nombre", "coberturas" }, plan.Select(p => p.Key));
        var cobertura = plan["coberturas"]!.AsArray().Single()!.AsObject();
        EsIdYNombre(cobertura["especialidad"], "Nutrición");
        var limite = cobertura["limites"]!.AsArray()[0]!.AsObject();
        Assert.Equal(new[] { "id", "periodo", "modalidad", "cantidad" }, limite.Select(p => p.Key));
        Assert.Equal("Anual", (string?)limite["periodo"]);
        Assert.Equal("Presencial", (string?)limite["modalidad"]);
    }

    [Fact]
    public async Task Afiliados_AltaRecibeElPlanIntegralYLoDevuelveComoObjeto()
    {
        var resultado = await CrearServicioAfiliados().CrearAsync(new AfiliadoRequest
        {
            NombreCompleto = "Ana Prueba",
            Dni = "40111222",
            Email = "ana@test.com",
            Telefono = "1100000000"
        });

        Assert.True(resultado.EsExito);
        EsIdYNombre(ComoJson(resultado.Valor!)["plan"], "Plan Integral");
    }

    [Fact]
    public async Task Afiliados_ListarYObtener_DevuelvenElPlanComoObjeto()
    {
        var afiliado = _db.AgregarAfiliado();
        var servicio = CrearServicioAfiliados();

        var listado = await servicio.ListarAsync(incluirInactivos: false);
        var obtenido = await servicio.ObtenerAsync(afiliado.Id);

        EsIdYNombre(ComoJson(listado.Single())["plan"], "Plan Integral");
        EsIdYNombre(ComoJson(obtenido.Valor!)["plan"], "Plan Integral");
    }

    [Fact]
    public async Task Profesionales_Listar_DevuelveLaEspecialidadComoObjeto()
    {
        _db.AgregarProfesional("Nutrición");

        var profesionales = await new ProfesionalesService(_db.CrearContexto()).ListarAsync();

        EsIdYNombre(ComoJson(profesionales.Single())["especialidad"], "Nutrición");
    }

    [Fact]
    public async Task Consultas_CrearListarYObtener_DevuelvenEspecialidadYPlanComoObjetos()
    {
        var afiliado = _db.AgregarAfiliado();
        var profesional = _db.AgregarProfesional("Nutrición");
        var servicio = CrearServicioConsultas();

        var creada = await servicio.CrearAsync(new CrearConsultaRequest
        {
            AfiliadoId = afiliado.Id,
            ProfesionalId = profesional.Id,
            Modalidad = ModalidadConsulta.Presencial,
            FechaHora = new DateTime(2026, 7, 1, 10, 0, 0)
        });
        var listado = await CrearServicioConsultas().ListarAsync();
        var obtenida = await servicio.ObtenerAsync(creada.Valor!.Id);

        foreach (var consulta in new[] { creada.Valor!, listado.Single(), obtenida.Valor! })
        {
            var json = ComoJson(consulta);
            EsIdYNombre(json["profesional"]!["especialidad"], "Nutrición");
            EsIdYNombre(json["afiliado"]!["plan"], "Plan Integral");
        }
    }
}
