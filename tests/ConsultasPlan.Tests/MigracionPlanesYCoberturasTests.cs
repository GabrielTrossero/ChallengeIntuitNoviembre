using Microsoft.EntityFrameworkCore;
using ConsultasPlan.Data;
using ConsultasPlan.Models;

namespace ConsultasPlan.Tests;

public class MigracionPlanesYCoberturasTests
{
    private static List<string> LimitesDeNutricionDelPlanIntegral(BaseEsquemaInicial db) =>
        db.Filas("""
            SELECT l."Periodo", l."Modalidad", l."Cantidad"
            FROM "LimitesCobertura" l
            JOIN "Coberturas" c ON c."Id" = l."CoberturaId"
            JOIN "Planes" p ON p."Id" = c."PlanId"
            JOIN "Especialidades" e ON e."Id" = c."EspecialidadId"
            WHERE p."Nombre" = 'Plan Integral' AND e."Nombre" = 'Nutrición'
            ORDER BY l."Id"
            """);

    [Fact]
    public void BaseExistente_CreaEspecialidadesYPlanesDesdeLosTextosRecortados()
    {
        using var db = new BaseEsquemaInicial();
        db.AgregarSede(1);
        db.AgregarProfesional(1, "Nutrición");
        db.AgregarProfesional(2, "Cardiología");
        db.AgregarProfesional(3, "  Nutrición ");
        db.AgregarProfesional(4, "Pediatría ");
        db.AgregarAfiliado(1, "30000001", "Plan Integral");
        db.AgregarAfiliado(2, "30000002", "Plan Básico ");
        db.AgregarAfiliado(3, "30000003", " Plan Integral");

        db.Inicializar();

        Assert.Equal(new[] { "1|Nutrición", "2|Cardiología", "3|Pediatría" },
            db.Filas("SELECT \"Id\", \"Nombre\" FROM \"Especialidades\" ORDER BY \"Id\""));
        Assert.Equal(new[] { "1|Plan Integral", "2|Plan Básico" },
            db.Filas("SELECT \"Id\", \"Nombre\" FROM \"Planes\" ORDER BY \"Id\""));
        Assert.Equal(new[] { "1|Nutrición", "2|Cardiología", "3|Nutrición", "4|Pediatría" },
            db.Filas("SELECT p.\"Id\", e.\"Nombre\" FROM \"Profesionales\" p JOIN \"Especialidades\" e ON e.\"Id\" = p.\"EspecialidadId\" ORDER BY p.\"Id\""));
        Assert.Equal(new[] { "1|Plan Integral", "2|Plan Básico", "3|Plan Integral" },
            db.Filas("SELECT a.\"Id\", p.\"Nombre\" FROM \"Afiliados\" a JOIN \"Planes\" p ON p.\"Id\" = a.\"PlanId\" ORDER BY a.\"Id\""));
    }

    [Fact]
    public void BaseExistente_ConservaLosDemasDatosYLasRelaciones()
    {
        using var db = new BaseEsquemaInicial();
        db.AgregarSede(1);
        db.AgregarSede(2, "Otra sede");
        db.AgregarProfesional(1, "Nutrición", sedeId: 2);
        db.AgregarProfesional(2, "Cardiología");
        db.AgregarAfiliado(1, "30000001");
        db.AgregarAfiliado(2, "30000002");
        db.AgregarConsulta(1, afiliadoId: 2, profesionalId: 1);
        db.AgregarConsulta(2, afiliadoId: 1, profesionalId: 2);
        // Sin ConsultasUsadas: Inicializar aplica también EliminarConsultasUsadas, que la quita.
        const string columnasAfiliado = "\"Id\", \"NombreCompleto\", \"DNI\", \"Email\", \"Telefono\", " +
                                        "\"Bloqueado\", \"FechaBloqueo\", \"createdAt\", \"isActive\"";
        var afiliadosAntes = db.Filas($"SELECT {columnasAfiliado} FROM \"Afiliados\" ORDER BY \"Id\"");
        var profesionalesAntes = db.Filas("SELECT \"Id\", \"NombreCompleto\", \"SedeId\" FROM \"Profesionales\" ORDER BY \"Id\"");
        // Columnas explícitas: al reconstruir la tabla, EF cambia su orden.
        const string columnasConsulta = "\"Id\", \"AfiliadoId\", \"ProfesionalId\", \"FechaHora\", \"Estado\", " +
                                        "\"Modalidad\", \"FechaCreacion\", \"Motivo\"";
        var consultasAntes = db.Filas($"SELECT {columnasConsulta} FROM \"Consultas\" ORDER BY \"Id\"");
        var sedesAntes = db.Filas("SELECT * FROM \"Sedes\" ORDER BY \"Id\"");

        db.Inicializar();

        Assert.Equal(afiliadosAntes, db.Filas($"SELECT {columnasAfiliado} FROM \"Afiliados\" ORDER BY \"Id\""));
        Assert.Equal(profesionalesAntes, db.Filas("SELECT \"Id\", \"NombreCompleto\", \"SedeId\" FROM \"Profesionales\" ORDER BY \"Id\""));
        Assert.Equal(consultasAntes, db.Filas($"SELECT {columnasConsulta} FROM \"Consultas\" ORDER BY \"Id\""));
        Assert.Equal(sedesAntes, db.Filas("SELECT * FROM \"Sedes\" ORDER BY \"Id\""));
        Assert.Empty(db.Filas("PRAGMA foreign_key_check"));

        using var context = db.CrearContexto();
        var consulta = context.Consultas
            .Include(c => c.Afiliado).ThenInclude(a => a!.Plan)
            .Include(c => c.Profesional).ThenInclude(p => p!.Especialidad)
            .Single(c => c.Id == 1);
        Assert.Equal("30000002", consulta.Afiliado!.DNI);
        Assert.Equal("Plan Integral", consulta.Afiliado.Plan!.Nombre);
        Assert.Equal("Nutrición", consulta.Profesional!.Especialidad!.Nombre);
    }

    [Fact]
    public void BaseExistente_CargaLaCoberturaDeNutricionReutilizandoLaEspecialidadExistente()
    {
        using var db = new BaseEsquemaInicial();
        db.AgregarSede(1);
        db.AgregarProfesional(1, "Nutrición");
        db.AgregarAfiliado(1, "30000001");

        db.Inicializar();

        Assert.Single(db.Filas("SELECT * FROM \"Especialidades\" WHERE \"Nombre\" = 'Nutrición'"));
        Assert.Equal(new[] { "Anual|Presencial|6", "Mensual|Presencial|1" }, LimitesDeNutricionDelPlanIntegral(db));
    }

    [Fact]
    public void BaseExistenteSinNutricionNiPlanIntegral_LosCreaConLaCobertura()
    {
        using var db = new BaseEsquemaInicial();
        db.AgregarSede(1);
        db.AgregarProfesional(1, "Cardiología");
        db.AgregarAfiliado(1, "30000001", "Plan Básico");

        db.Inicializar();

        Assert.Equal(new[] { "Cardiología", "Nutrición" },
            db.Filas("SELECT \"Nombre\" FROM \"Especialidades\" ORDER BY \"Id\""));
        Assert.Equal(new[] { "Plan Básico", "Plan Integral" },
            db.Filas("SELECT \"Nombre\" FROM \"Planes\" ORDER BY \"Id\""));
        Assert.Equal(new[] { "Anual|Presencial|6", "Mensual|Presencial|1" }, LimitesDeNutricionDelPlanIntegral(db));
    }

    [Fact]
    public void BaseNueva_CargaElPlanIntegralConLaCoberturaDeNutricionYSusLimites()
    {
        using var db = new BaseDeDatosEnMemoria();
        using var context = db.CrearContexto();

        var plan = context.Planes
            .Include(p => p.Coberturas).ThenInclude(c => c.Especialidad)
            .Include(p => p.Coberturas).ThenInclude(c => c.Limites)
            .Single();

        Assert.Equal("Plan Integral", plan.Nombre);
        var cobertura = Assert.Single(plan.Coberturas);
        Assert.Equal("Nutrición", cobertura.Especialidad!.Nombre);
        Assert.Equal(
            new[]
            {
                (PeriodoLimite.Anual, (ModalidadConsulta?)ModalidadConsulta.Presencial, 6),
                (PeriodoLimite.Mensual, (ModalidadConsulta?)ModalidadConsulta.Presencial, 1)
            },
            cobertura.Limites.OrderBy(l => l.Id).Select(l => (l.Periodo, l.Modalidad, l.Cantidad)));
    }

    [Fact]
    public void BaseNueva_ElSeedReutilizaLoQueCargoLaMigracionSinDuplicarlo()
    {
        using var db = new BaseDeDatosEnMemoria();
        using (var context = db.CrearContexto())
            DbSeeder.Seed(context, RelojDePrueba.EnHoraNegocio(new DateTime(2026, 6, 15, 12, 0, 0)));

        using var verificacion = db.CrearContexto();
        Assert.Equal(
            new[] { "Nutrición", "Clínica Médica", "Pediatría", "Cardiología", "Traumatología" },
            verificacion.Especialidades.OrderBy(e => e.Id).Select(e => e.Nombre));
        Assert.Equal(new[] { "Plan Integral" }, verificacion.Planes.Select(p => p.Nombre));
        Assert.Equal(1, verificacion.Coberturas.Count());
        Assert.Equal(2, verificacion.LimitesCobertura.Count());
        Assert.Equal(
            new[] { "Lic. Julieta Arana", "Lic. Tomás Ibarra" },
            verificacion.Profesionales.Where(p => p.Especialidad!.Nombre == "Nutrición").OrderBy(p => p.Id).Select(p => p.NombreCompleto));
        Assert.All(verificacion.Afiliados.Include(a => a.Plan), a => Assert.Equal("Plan Integral", a.Plan!.Nombre));
    }

    [Fact]
    public void Down_VuelveALosTextosYPermiteMigrarDeNuevo()
    {
        using var db = new BaseEsquemaInicial();
        db.AgregarSede(1);
        db.AgregarProfesional(1, " Nutrición ");
        db.AgregarProfesional(2, "Cardiología");
        db.AgregarAfiliado(1, "30000001", "Plan Básico");
        db.AgregarConsulta(1, afiliadoId: 1, profesionalId: 2);
        db.Inicializar();

        db.MigrarA(BaseEsquemaInicial.IdEsquemaInicial);

        Assert.Equal(new[] { "1|Nutrición", "2|Cardiología" },
            db.Filas("SELECT \"Id\", \"Especialidad\" FROM \"Profesionales\" ORDER BY \"Id\""));
        Assert.Equal(new[] { "1|Plan Básico" }, db.Filas("SELECT \"Id\", \"Plan\" FROM \"Afiliados\""));
        Assert.False(db.ExisteTabla("Especialidades"));
        Assert.False(db.ExisteTabla("LimitesCobertura"));
        Assert.Single(db.Filas("SELECT * FROM \"Consultas\""));
        Assert.Empty(db.Filas("PRAGMA foreign_key_check"));

        db.Inicializar();

        Assert.Equal(new[] { "1|Nutrición", "2|Cardiología" },
            db.Filas("SELECT p.\"Id\", e.\"Nombre\" FROM \"Profesionales\" p JOIN \"Especialidades\" e ON e.\"Id\" = p.\"EspecialidadId\" ORDER BY p.\"Id\""));
    }
}
