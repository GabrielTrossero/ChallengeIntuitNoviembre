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
        db.Database.Migrate();
    }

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
