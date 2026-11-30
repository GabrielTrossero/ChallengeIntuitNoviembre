namespace ConsultasPlan.Tests;

public class MigracionEliminarConsultasUsadasTests
{
    private const string ColumnasAfiliado =
        "\"Id\", \"NombreCompleto\", \"DNI\", \"Email\", \"Telefono\", \"PlanId\", \"Bloqueado\", \"FechaBloqueo\", \"createdAt\", \"isActive\"";

    private static BaseEsquemaInicial BaseEnPlanesYCoberturas()
    {
        var db = new BaseEsquemaInicial();
        db.AgregarSede(1);
        db.AgregarProfesional(1, "Nutrición");
        db.AgregarAfiliado(1, "30000001");
        db.AgregarAfiliado(2, "30000002");
        db.AgregarConsulta(1, afiliadoId: 2, profesionalId: 1);
        db.Inicializar();
        db.MigrarA(BaseEsquemaInicial.IdPlanesYCoberturas);
        return db;
    }

    private static List<string> ColumnasDeAfiliados(BaseEsquemaInicial db) =>
        db.Filas("SELECT name FROM pragma_table_info('Afiliados') ORDER BY cid");

    [Fact]
    public void Up_QuitaLaColumnaYConservaLosDemasDatos()
    {
        using var db = BaseEnPlanesYCoberturas();
        var afiliadosAntes = db.Filas($"SELECT {ColumnasAfiliado} FROM \"Afiliados\" ORDER BY \"Id\"");
        var consultasAntes = db.Filas("SELECT * FROM \"Consultas\" ORDER BY \"Id\"");

        db.MigrarA(BaseEsquemaInicial.IdEliminarConsultasUsadas);

        Assert.DoesNotContain("ConsultasUsadas", ColumnasDeAfiliados(db));
        Assert.Equal(afiliadosAntes, db.Filas($"SELECT {ColumnasAfiliado} FROM \"Afiliados\" ORDER BY \"Id\""));
        Assert.Equal(consultasAntes, db.Filas("SELECT * FROM \"Consultas\" ORDER BY \"Id\""));
        Assert.Empty(db.Filas("PRAGMA foreign_key_check"));
    }

    [Fact]
    public void Down_ReponeLaColumnaEnCeroYConservaLosDemasDatos()
    {
        using var db = BaseEnPlanesYCoberturas();
        db.MigrarA(BaseEsquemaInicial.IdEliminarConsultasUsadas);
        var afiliadosAntes = db.Filas($"SELECT {ColumnasAfiliado} FROM \"Afiliados\" ORDER BY \"Id\"");

        db.MigrarA(BaseEsquemaInicial.IdPlanesYCoberturas);

        Assert.Contains("ConsultasUsadas", ColumnasDeAfiliados(db));
        Assert.Equal(new[] { "0", "0" }, db.Filas("SELECT \"ConsultasUsadas\" FROM \"Afiliados\" ORDER BY \"Id\""));
        Assert.Equal(afiliadosAntes, db.Filas($"SELECT {ColumnasAfiliado} FROM \"Afiliados\" ORDER BY \"Id\""));
    }
}
