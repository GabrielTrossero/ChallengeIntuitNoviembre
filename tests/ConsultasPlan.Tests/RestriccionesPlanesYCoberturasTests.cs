using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ConsultasPlan.Models;

namespace ConsultasPlan.Tests;

public class RestriccionesPlanesYCoberturasTests : IDisposable
{
    private readonly BaseDeDatosEnMemoria _db = new();

    public void Dispose() => _db.Dispose();

    // Cobertura propia, sin límites, para no depender de los que carga la migración.
    private int CrearCobertura()
    {
        using var context = _db.CrearContexto();
        var cobertura = new Cobertura
        {
            PlanId = context.Planes.Single().Id,
            Especialidad = new Especialidad { Nombre = "Cardiología" }
        };
        context.Coberturas.Add(cobertura);
        context.SaveChanges();
        return cobertura.Id;
    }

    private void AgregarLimites(params LimiteCobertura[] limites)
    {
        using var context = _db.CrearContexto();
        context.LimitesCobertura.AddRange(limites);
        context.SaveChanges();
    }

    private static LimiteCobertura Limite(int coberturaId, PeriodoLimite periodo, ModalidadConsulta? modalidad, int cantidad = 1) =>
        new() { CoberturaId = coberturaId, Periodo = periodo, Modalidad = modalidad, Cantidad = cantidad };

    private static void FallaPor(string restriccion, Action accion)
    {
        var error = Assert.Throws<DbUpdateException>(accion);
        Assert.Contains(restriccion, error.InnerException!.Message);
    }

    [Fact]
    public void Limite_ConPeriodoInexistente_LoRechazaLaBase()
    {
        var cobertura = CrearCobertura();

        FallaPor("CK_LimitesCobertura_Periodo",
            () => AgregarLimites(Limite(cobertura, (PeriodoLimite)99, null)));
    }

    [Fact]
    public void Limite_ConModalidadInexistente_LoRechazaLaBase()
    {
        var cobertura = CrearCobertura();

        FallaPor("CK_LimitesCobertura_Modalidad",
            () => AgregarLimites(Limite(cobertura, PeriodoLimite.Anual, (ModalidadConsulta)99)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Limite_ConCantidadNoPositiva_LoRechazaLaBase(int cantidad)
    {
        var cobertura = CrearCobertura();

        FallaPor("CK_LimitesCobertura_Cantidad",
            () => AgregarLimites(Limite(cobertura, PeriodoLimite.Anual, null, cantidad)));
    }

    [Fact]
    public void Limite_RepetidoParaLaMismaModalidad_LoRechazaLaBase()
    {
        var cobertura = CrearCobertura();
        AgregarLimites(Limite(cobertura, PeriodoLimite.Anual, ModalidadConsulta.Presencial));

        FallaPor("IX_LimitesCobertura_CoberturaId_Periodo_Modalidad",
            () => AgregarLimites(Limite(cobertura, PeriodoLimite.Anual, ModalidadConsulta.Presencial, 2)));
    }

    [Fact]
    public void Limite_RepetidoParaTodasLasModalidades_LoRechazaLaBaseAunqueLaModalidadSeaNull()
    {
        var cobertura = CrearCobertura();
        AgregarLimites(Limite(cobertura, PeriodoLimite.Mensual, null));

        FallaPor("IX_LimitesCobertura_CoberturaId_Periodo_Modalidad",
            () => AgregarLimites(Limite(cobertura, PeriodoLimite.Mensual, null, 2)));
    }

    [Fact]
    public void Limites_DelMismoPeriodoConDistintaModalidad_SePermiten()
    {
        var cobertura = CrearCobertura();

        AgregarLimites(
            Limite(cobertura, PeriodoLimite.Anual, null),
            Limite(cobertura, PeriodoLimite.Anual, ModalidadConsulta.Presencial),
            Limite(cobertura, PeriodoLimite.Anual, ModalidadConsulta.Virtual),
            Limite(cobertura, PeriodoLimite.Mensual, null));

        using var context = _db.CrearContexto();
        Assert.Equal(4, context.LimitesCobertura.Count(l => l.CoberturaId == cobertura));
    }

    [Fact]
    public void Cobertura_RepetidaParaElMismoPlanYEspecialidad_LaRechazaLaBase()
    {
        using var context = _db.CrearContexto();
        var existente = context.Coberturas.Single();
        context.Coberturas.Add(new Cobertura { PlanId = existente.PlanId, EspecialidadId = existente.EspecialidadId });

        FallaPor("UNIQUE constraint failed: Coberturas.PlanId, Coberturas.EspecialidadId",
            () => context.SaveChanges());
    }

    [Fact]
    public void Especialidad_ConNombreRepetido_LaRechazaLaBase()
    {
        using var context = _db.CrearContexto();
        context.Especialidades.Add(new Especialidad { Nombre = "Nutrición" });

        FallaPor("UNIQUE constraint failed: Especialidades.Nombre", () => context.SaveChanges());
    }

    [Fact]
    public void Afiliado_ConDniRepetido_LoRechazaLaBase()
    {
        _db.AgregarAfiliado(dni: "30111222");

        FallaPor("UNIQUE constraint failed: Afiliados.DNI", () => _db.AgregarAfiliado(dni: "30111222"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Especialidad_ConNombreVacio_LaRechazaLaBase(string nombre)
    {
        using var context = _db.CrearContexto();
        context.Especialidades.Add(new Especialidad { Nombre = nombre });

        FallaPor("CK_Especialidades_Nombre", () => context.SaveChanges());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Plan_ConNombreVacio_LoRechazaLaBase(string nombre)
    {
        using var context = _db.CrearContexto();
        context.Planes.Add(new Plan { Nombre = nombre });

        FallaPor("CK_Planes_Nombre", () => context.SaveChanges());
    }

    // Nada se borra físicamente: la base rechaza el borrado en lugar de propagarlo en cascada.
    [Theory]
    [InlineData("Sedes")]
    [InlineData("Profesionales")]
    [InlineData("Especialidades")]
    [InlineData("Planes")]
    [InlineData("Coberturas")]
    public void Borrar_UnaFilaReferenciada_LoRechazaLaBase(string tabla)
    {
        var afiliado = _db.AgregarAfiliado();
        var profesional = _db.AgregarProfesional("Nutrición");
        _db.AgregarConsulta(afiliado.Id, profesional.Id, new DateTime(2026, 2, 1, 10, 0, 0), EstadoConsulta.Atendido);
        using var context = _db.CrearContexto();
        var borrado = "DELETE FROM \"" + tabla + "\"";

        var error = Assert.Throws<SqliteException>(() => context.Database.ExecuteSqlRaw(borrado));

        Assert.Contains("FOREIGN KEY constraint failed", error.Message);
        Assert.Equal(1, context.Consultas.Count());
        Assert.Equal(2, context.LimitesCobertura.Count());
    }

    [Theory]
    [InlineData(PeriodoLimite.Anual, "por año")]
    [InlineData(PeriodoLimite.Mensual, "por mes")]
    public void PeriodoLimite_Descripcion(PeriodoLimite periodo, string esperada) =>
        Assert.Equal(esperada, periodo.Descripcion());
}
