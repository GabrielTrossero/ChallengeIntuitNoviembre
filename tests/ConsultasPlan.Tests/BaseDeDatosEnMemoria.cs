using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ConsultasPlan.Data;
using ConsultasPlan.Models;

namespace ConsultasPlan.Tests;

// SQLite en memoria en lugar del proveedor InMemory de EF: valida restricciones y
// traduce las consultas a SQL igual que en producción. La base vive mientras la
// conexión esté abierta, por eso todos los contextos comparten la misma.
public sealed class BaseDeDatosEnMemoria : IDisposable
{
    private readonly SqliteConnection _conexion;
    private int _ultimoDni = 30000000;
    private static readonly DateTime FechaAuditoria = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public BaseDeDatosEnMemoria()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        _conexion.Open();
        using var context = CrearContexto();
        InicializadorBaseDeDatos.Inicializar(context);
    }

    public AppDbContext CrearContexto(params IInterceptor[] interceptores) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conexion).AddInterceptors(interceptores).Options);

    public Afiliado AgregarAfiliado(string? dni = null, bool activo = true, bool bloqueado = false)
    {
        using var context = CrearContexto();
        var afiliado = new Afiliado
        {
            NombreCompleto = "Afiliado de prueba",
            DNI = dni ?? (++_ultimoDni).ToString(),
            Email = "afiliado@test.com",
            Telefono = "1100000000",
            PlanId = context.Planes.Single(p => p.Nombre == Plan.NombrePorDefecto).Id,
            Bloqueado = bloqueado,
            createdAt = FechaAuditoria,
            isActive = activo
        };
        context.Afiliados.Add(afiliado);
        context.SaveChanges();
        return afiliado;
    }

    public Profesional AgregarProfesional(string especialidad = "Clínica Médica")
    {
        using var context = CrearContexto();
        var profesional = new Profesional
        {
            NombreCompleto = "Profesional de prueba",
            Especialidad = context.Especialidades.SingleOrDefault(e => e.Nombre == especialidad)
                ?? new Especialidad { Nombre = especialidad },
            Sede = new Sede { Nombre = "Sede de prueba", Direccion = "Calle 123" }
        };
        context.Profesionales.Add(profesional);
        context.SaveChanges();
        return profesional;
    }

    public Consulta AgregarConsulta(int afiliadoId, int profesionalId, DateTime fechaHora, EstadoConsulta estado,
        ModalidadConsulta modalidad = ModalidadConsulta.Presencial)
    {
        using var context = CrearContexto();
        var consulta = new Consulta
        {
            AfiliadoId = afiliadoId,
            ProfesionalId = profesionalId,
            FechaHora = fechaHora,
            Modalidad = modalidad,
            FechaCreacion = FechaAuditoria,
            Motivo = "Prueba"
        };
        context.Consultas.Add(consulta);
        // Prepara el escenario como datos ya existentes, sin pasar por las reglas de la entidad.
        context.Entry(consulta).Property(c => c.Estado).CurrentValue = estado;
        context.SaveChanges();
        return consulta;
    }

    public void Dispose() => _conexion.Dispose();
}
