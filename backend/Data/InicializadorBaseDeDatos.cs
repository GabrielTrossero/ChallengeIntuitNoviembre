using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ConsultasPlan.Migrations;

namespace ConsultasPlan.Data;

public static class InicializadorBaseDeDatos
{
    // Tablas que creaba EnsureCreated antes de incorporar migraciones: su esquema es el de EsquemaInicial.
    private static readonly string[] TablasEsquemaInicial = ["Afiliados", "Consultas", "Profesionales", "Sedes"];

    public static void Inicializar(AppDbContext db)
    {
        MarcarEsquemaInicialSiCorresponde(db);
        VerificarDatosAntesDePlanesYCoberturas(db);
        db.Database.Migrate();
    }

    // PlanesYCoberturas convierte los textos de especialidad y plan en filas únicas y no vacías,
    // y hace único el DNI. Con datos que no cumplen eso, la migración fallaría con un error
    // genérico de SQLite (o crearía una especialidad aparte para "nutrición", sin cobertura):
    // se verifica antes para informar todos los problemas juntos.
    private static void VerificarDatosAntesDePlanesYCoberturas(AppDbContext db)
    {
        var idPlanesYCoberturas = typeof(PlanesYCoberturas).GetCustomAttribute<MigrationAttribute>()!.Id;
        if (!db.Database.GetPendingMigrations().Contains(idPlanesYCoberturas)) return;
        if (!ExisteTabla(db, "Afiliados") || !ExisteTabla(db, "Profesionales")) return;

        var problemas = new List<string>();

        var dniRepetidos = Consultar(db,
            "SELECT \"DNI\" AS \"Value\" FROM \"Afiliados\" GROUP BY \"DNI\" HAVING COUNT(*) > 1 ORDER BY \"DNI\"");
        if (dniRepetidos.Count > 0)
            problemas.Add($"DNI repetidos: {string.Join(", ", dniRepetidos)}.");

        var profesionalesSinEspecialidad = Consultar(db,
            "SELECT CAST(\"Id\" AS TEXT) AS \"Value\" FROM \"Profesionales\" WHERE TRIM(\"Especialidad\") = '' ORDER BY \"Id\"");
        if (profesionalesSinEspecialidad.Count > 0)
            problemas.Add($"Profesionales sin especialidad (Id): {string.Join(", ", profesionalesSinEspecialidad)}.");

        var afiliadosSinPlan = Consultar(db,
            "SELECT CAST(\"Id\" AS TEXT) AS \"Value\" FROM \"Afiliados\" WHERE TRIM(\"Plan\") = '' ORDER BY \"Id\"");
        if (afiliadosSinPlan.Count > 0)
            problemas.Add($"Afiliados sin plan (Id): {string.Join(", ", afiliadosSinPlan)}.");

        var especialidadesVariantes = VariantesPorMayusculas(db, "Profesionales", "Especialidad");
        if (especialidadesVariantes.Count > 0)
            problemas.Add($"Especialidades escritas de distintas formas: {string.Join("; ", especialidadesVariantes)}.");

        var planesVariantes = VariantesPorMayusculas(db, "Afiliados", "Plan");
        if (planesVariantes.Count > 0)
            problemas.Add($"Planes escritos de distintas formas: {string.Join("; ", planesVariantes)}.");

        if (problemas.Count == 0) return;

        throw new InvalidOperationException(
            "No se puede aplicar la migración PlanesYCoberturas. Corregí estos datos antes de volver a iniciar la API:\n- " +
            string.Join("\n- ", problemas));
    }

    // LOWER de SQLite solo pasa a minúsculas letras sin acento: "NUTRICIÓN" y "nutrición" no se detectan.
    private static List<string> VariantesPorMayusculas(AppDbContext db, string tabla, string columna) =>
        Consultar(db,
            $"SELECT GROUP_CONCAT(DISTINCT '\"' || TRIM(\"{columna}\") || '\"') AS \"Value\" FROM \"{tabla}\" " +
            $"WHERE TRIM(\"{columna}\") <> '' GROUP BY LOWER(TRIM(\"{columna}\")) " +
            $"HAVING COUNT(DISTINCT TRIM(\"{columna}\")) > 1 ORDER BY LOWER(TRIM(\"{columna}\"))");

    // SQL fijo, sin datos del usuario: no hay riesgo de inyección en el SqlQueryRaw.
    private static List<string> Consultar(AppDbContext db, string sql) =>
        db.Database.SqlQueryRaw<string>(sql).ToList();

    // Una base creada con EnsureCreated no tiene historial de migraciones: sin marcarla,
    // Migrate() intentaría crear de nuevo las tablas y fallaría. Se registra EsquemaInicial
    // como aplicada para que conserve sus datos y reciba solo las migraciones posteriores.
    private static void MarcarEsquemaInicialSiCorresponde(AppDbContext db)
    {
        var historial = db.GetService<IHistoryRepository>();
        if (historial.Exists()) return;

        var existentes = TablasEsquemaInicial.Where(tabla => ExisteTabla(db, tabla)).ToList();
        if (existentes.Count == 0) return;

        if (existentes.Count < TablasEsquemaInicial.Length)
        {
            var faltantes = TablasEsquemaInicial.Except(existentes);
            throw new InvalidOperationException(
                "La base de datos tiene un esquema incompleto y no tiene historial de migraciones. " +
                $"Faltan las tablas: {string.Join(", ", faltantes)}. Revisala o eliminala para que se cree de nuevo.");
        }

        var idEsquemaInicial = typeof(EsquemaInicial).GetCustomAttribute<MigrationAttribute>()!.Id;

        using var transaccion = db.Database.BeginTransaction();
        db.Database.ExecuteSqlRaw(historial.GetCreateScript());
        db.Database.ExecuteSqlRaw(historial.GetInsertScript(new HistoryRow(idEsquemaInicial, ProductInfo.GetVersion())));
        transaccion.Commit();
    }

    private static bool ExisteTabla(AppDbContext db, string tabla) =>
        db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS \"Value\" FROM sqlite_master WHERE type = 'table' AND name = {tabla}")
            .Single() > 0;
}
