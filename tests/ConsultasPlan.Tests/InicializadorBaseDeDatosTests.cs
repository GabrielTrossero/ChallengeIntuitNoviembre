using System.Reflection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ConsultasPlan.Data;
using ConsultasPlan.Migrations;
using ConsultasPlan.Models;

namespace ConsultasPlan.Tests;

public class InicializadorBaseDeDatosTests : IDisposable
{
    private static readonly string IdEsquemaInicial =
        typeof(EsquemaInicial).GetCustomAttribute<MigrationAttribute>()!.Id;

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

    private List<(string MigrationId, string ProductVersion)> Historial()
    {
        using var comando = _conexion.CreateCommand();
        comando.CommandText = "SELECT MigrationId, ProductVersion FROM __EFMigrationsHistory ORDER BY MigrationId";
        using var lector = comando.ExecuteReader();
        var filas = new List<(string, string)>();
        while (lector.Read()) filas.Add((lector.GetString(0), lector.GetString(1)));
        return filas;
    }

    private void CargarDatos(string dni = "30111222")
    {
        using var context = CrearContexto();
        var afiliado = new Afiliado
        {
            NombreCompleto = "Afiliado existente",
            DNI = dni,
            Email = "existente@test.com",
            Telefono = "1100000000",
            createdAt = new DateTime(2026, 1, 1),
            isActive = true
        };
        var profesional = new Profesional
        {
            NombreCompleto = "Profesional existente",
            Especialidad = "Nutrición",
            Sede = new Sede { Nombre = "Sede existente", Direccion = "Calle 123" }
        };
        context.Consultas.Add(new Consulta
        {
            Afiliado = afiliado,
            Profesional = profesional,
            FechaHora = new DateTime(2026, 2, 1, 10, 0, 0),
            Estado = EstadoConsulta.Atendido,
            Modalidad = ModalidadConsulta.Presencial,
            FechaCreacion = new DateTime(2026, 1, 15),
            Motivo = "Control"
        });
        context.SaveChanges();
    }

    [Fact]
    public void BaseNueva_QuedaConTodasLasMigracionesAplicadas()
    {
        Inicializar();

        using var context = CrearContexto();
        Assert.Empty(context.Database.GetPendingMigrations());
        Assert.Equal(new[] { (IdEsquemaInicial, ProductInfo.GetVersion()) }, Historial());
        Assert.Empty(context.Afiliados);
    }

    [Fact]
    public void BaseCreadaConEnsureCreated_SeMarcaConEsquemaInicialYConservaLosDatos()
    {
        using (var context = CrearContexto()) context.Database.EnsureCreated();
        CargarDatos();

        Inicializar();

        Assert.Equal(new[] { (IdEsquemaInicial, ProductInfo.GetVersion()) }, Historial());
        using var verificacion = CrearContexto();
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
        using (var context = CrearContexto()) context.Database.EnsureCreated();
        CargarDatos();
        Inicializar();

        CargarDatos(dni: "30111223");

        using var verificacion = CrearContexto();
        Assert.Equal(2, verificacion.Consultas.Count());
    }

    [Fact]
    public void BaseYaMigrada_InicializarDeNuevoNoCambiaNada()
    {
        Inicializar();
        CargarDatos();
        var historialAntes = Historial();

        Inicializar();

        Assert.Equal(historialAntes, Historial());
        using var context = CrearContexto();
        Assert.Equal(1, context.Consultas.Count());
        Assert.Equal(1, context.Afiliados.Count());
    }

    [Fact]
    public void BaseConEsquemaIncompletoSinHistorial_FallaIndicandoLasTablasFaltantes()
    {
        using (var context = CrearContexto())
            context.Database.ExecuteSqlRaw("CREATE TABLE \"Sedes\" (\"Id\" INTEGER NOT NULL CONSTRAINT \"PK_Sedes\" PRIMARY KEY AUTOINCREMENT)");

        var error = Assert.Throws<InvalidOperationException>(Inicializar);

        Assert.Contains("Afiliados, Consultas, Profesionales", error.Message);
    }
}
