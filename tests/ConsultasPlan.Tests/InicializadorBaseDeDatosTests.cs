using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using ConsultasPlan.Data;
using ConsultasPlan.Models;

namespace ConsultasPlan.Tests;

public class InicializadorBaseDeDatosTests : IDisposable
{
    private static readonly (string, string)[] HistorialCompleto =
    {
        (BaseEsquemaInicial.IdEsquemaInicial, ProductInfo.GetVersion()),
        (BaseEsquemaInicial.IdPlanesYCoberturas, ProductInfo.GetVersion()),
        (BaseEsquemaInicial.IdEliminarConsultasUsadas, ProductInfo.GetVersion())
    };

    private readonly SqliteConnection _conexion;

    public InicializadorBaseDeDatosTests()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        _conexion.Open();
    }

    public void Dispose() => _conexion.Dispose();

    private AppDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conexion).Options);

    private void Inicializar()
    {
        using var context = CrearContexto();
        InicializadorBaseDeDatos.Inicializar(context);
    }

    private static List<(string MigrationId, string ProductVersion)> Historial(SqliteConnection conexion)
    {
        using var comando = conexion.CreateCommand();
        comando.CommandText = "SELECT MigrationId, ProductVersion FROM __EFMigrationsHistory ORDER BY MigrationId";
        using var lector = comando.ExecuteReader();
        var filas = new List<(string, string)>();
        while (lector.Read()) filas.Add((lector.GetString(0), lector.GetString(1)));
        return filas;
    }

    // Con el modelo actual: sirve para bases ya migradas.
    private static void CargarDatos(AppDbContext context, string dni = "30111222")
    {
        var afiliado = new Afiliado
        {
            NombreCompleto = "Afiliado existente",
            DNI = dni,
            Email = "existente@test.com",
            Telefono = "1100000000",
            PlanId = context.Planes.Single(p => p.Nombre == Plan.NombrePorDefecto).Id,
            createdAt = new DateTime(2026, 1, 1),
            isActive = true
        };
        var profesional = new Profesional
        {
            NombreCompleto = "Profesional existente",
            EspecialidadId = context.Especialidades.Single(e => e.Nombre == "Nutrición").Id,
            Sede = new Sede { Nombre = "Sede existente", Direccion = "Calle 123" }
        };
        var consulta = new Consulta
        {
            Afiliado = afiliado,
            Profesional = profesional,
            FechaHora = new DateTime(2026, 2, 1, 10, 0, 0),
            Modalidad = ModalidadConsulta.Presencial,
            FechaCreacion = new DateTime(2026, 1, 15),
            Motivo = "Control"
        };
        context.Consultas.Add(consulta);
        context.Entry(consulta).Property(c => c.Estado).CurrentValue = EstadoConsulta.Atendido;
        context.SaveChanges();
    }

    [Fact]
    public void BaseNueva_QuedaConTodasLasMigracionesAplicadas()
    {
        Inicializar();

        using var context = CrearContexto();
        Assert.Empty(context.Database.GetPendingMigrations());
        Assert.Equal(HistorialCompleto, Historial(_conexion));
        Assert.Empty(context.Afiliados);
    }

    [Fact]
    public void BaseCreadaConEnsureCreated_SeMarcaConEsquemaInicialYConservaLosDatos()
    {
        using var vieja = new BaseEsquemaInicial();
        vieja.AgregarSede(1);
        vieja.AgregarProfesional(1, "Nutrición");
        vieja.AgregarAfiliado(1, "30111222");
        vieja.AgregarConsulta(1, afiliadoId: 1, profesionalId: 1);

        vieja.Inicializar();

        Assert.Equal(HistorialCompleto, Historial(vieja.Conexion));
        using var verificacion = vieja.CrearContexto();
        Assert.Empty(verificacion.Database.GetPendingMigrations());
        var consulta = verificacion.Consultas
            .Include(c => c.Afiliado)
            .Include(c => c.Profesional).ThenInclude(p => p!.Sede)
            .Single();
        Assert.Equal("30111222", consulta.Afiliado!.DNI);
        Assert.Equal("Sede existente", consulta.Profesional!.Sede!.Nombre);
        Assert.Equal(EstadoConsulta.Atendido, consulta.Estado);
    }

    [Fact]
    public void BaseCreadaConEnsureCreated_DespuesDeMarcarlaSePuedeSeguirUsando()
    {
        using var vieja = new BaseEsquemaInicial();
        vieja.AgregarSede(1);
        vieja.AgregarProfesional(1, "Nutrición");
        vieja.AgregarAfiliado(1, "30111222");
        vieja.AgregarConsulta(1, afiliadoId: 1, profesionalId: 1);
        vieja.Inicializar();

        using (var context = vieja.CrearContexto()) CargarDatos(context, dni: "30111223");

        using var verificacion = vieja.CrearContexto();
        Assert.Equal(2, verificacion.Consultas.Count());
    }

    [Fact]
    public void BaseYaMigrada_InicializarDeNuevoNoCambiaNada()
    {
        Inicializar();
        using (var context = CrearContexto()) CargarDatos(context);
        var historialAntes = Historial(_conexion);

        Inicializar();

        Assert.Equal(historialAntes, Historial(_conexion));
        using var verificacion = CrearContexto();
        Assert.Equal(1, verificacion.Consultas.Count());
        Assert.Equal(1, verificacion.Afiliados.Count());
    }

    [Fact]
    public void BaseConEsquemaIncompletoSinHistorial_FallaIndicandoLasTablasFaltantes()
    {
        using (var context = CrearContexto())
            context.Database.ExecuteSqlRaw("CREATE TABLE \"Sedes\" (\"Id\" INTEGER NOT NULL CONSTRAINT \"PK_Sedes\" PRIMARY KEY AUTOINCREMENT)");

        var error = Assert.Throws<InvalidOperationException>(Inicializar);

        Assert.Contains("Afiliados, Consultas, Profesionales", error.Message);
    }

    [Fact]
    public void BaseConDniRepetidos_NoMigraYListaLosDniRepetidos()
    {
        using var vieja = new BaseEsquemaInicial();
        vieja.AgregarAfiliado(1, "30000005");
        vieja.AgregarAfiliado(2, "30000001");
        vieja.AgregarAfiliado(3, "30000005");
        vieja.AgregarAfiliado(4, "30000009");
        vieja.AgregarAfiliado(5, "30000001");
        vieja.AgregarAfiliado(6, "30000005");

        var error = Assert.Throws<InvalidOperationException>(vieja.Inicializar);

        Assert.Contains("DNI repetidos: 30000001, 30000005.", error.Message);
        Assert.DoesNotContain("30000009", error.Message);
        Assert.False(vieja.ExisteTabla("Planes"));
        Assert.Equal(6, vieja.Filas("SELECT * FROM \"Afiliados\"").Count);
    }

    [Fact]
    public void BaseConDniRepetidos_UnaVezCorregidosMigraNormalmente()
    {
        using var vieja = new BaseEsquemaInicial();
        vieja.AgregarAfiliado(1, "30000001");
        vieja.AgregarAfiliado(2, "30000001");
        Assert.Throws<InvalidOperationException>(vieja.Inicializar);

        vieja.Ejecutar("UPDATE \"Afiliados\" SET \"DNI\" = '30000002' WHERE \"Id\" = 2");
        vieja.Inicializar();

        Assert.Equal(HistorialCompleto, Historial(vieja.Conexion));
    }

    [Fact]
    public void BaseConTextosVacios_NoMigraYListaLosProfesionalesYAfiliados()
    {
        using var vieja = new BaseEsquemaInicial();
        vieja.AgregarSede(1);
        vieja.AgregarProfesional(1, "Nutrición");
        vieja.AgregarProfesional(2, "");
        vieja.AgregarProfesional(3, "   ");
        vieja.AgregarAfiliado(1, "30000001");
        vieja.AgregarAfiliado(2, "30000002", " ");

        var error = Assert.Throws<InvalidOperationException>(vieja.Inicializar);

        Assert.Contains("Profesionales sin especialidad (Id): 2, 3.", error.Message);
        Assert.Contains("Afiliados sin plan (Id): 2.", error.Message);
        Assert.False(vieja.ExisteTabla("Especialidades"));
    }

    [Fact]
    public void BaseConNombresQueDifierenEnMayusculas_NoMigraYListaLasVariantes()
    {
        using var vieja = new BaseEsquemaInicial();
        vieja.AgregarSede(1);
        vieja.AgregarProfesional(1, "Nutrición");
        vieja.AgregarProfesional(2, " nutrición");
        vieja.AgregarProfesional(3, "Cardiología");
        vieja.AgregarAfiliado(1, "30000001", "Plan Integral");
        vieja.AgregarAfiliado(2, "30000002", "PLAN INTEGRAL");

        var error = Assert.Throws<InvalidOperationException>(vieja.Inicializar);

        Assert.Contains("Especialidades escritas de distintas formas:", error.Message);
        Assert.Contains("\"Nutrición\"", error.Message);
        Assert.Contains("\"nutrición\"", error.Message);
        Assert.DoesNotContain("Cardiología", error.Message);
        Assert.Contains("Planes escritos de distintas formas:", error.Message);
        Assert.Contains("\"PLAN INTEGRAL\"", error.Message);
        Assert.False(vieja.ExisteTabla("Especialidades"));
    }

    [Fact]
    public void BaseConVariosProblemas_LosInformaTodosJuntos()
    {
        using var vieja = new BaseEsquemaInicial();
        vieja.AgregarSede(1);
        vieja.AgregarProfesional(1, "");
        vieja.AgregarAfiliado(1, "30000001");
        vieja.AgregarAfiliado(2, "30000001");

        var error = Assert.Throws<InvalidOperationException>(vieja.Inicializar);

        Assert.Contains("DNI repetidos: 30000001.", error.Message);
        Assert.Contains("Profesionales sin especialidad (Id): 1.", error.Message);
    }
}
