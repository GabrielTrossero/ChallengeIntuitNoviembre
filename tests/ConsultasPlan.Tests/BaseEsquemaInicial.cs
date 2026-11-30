using System.Reflection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ConsultasPlan.Data;
using ConsultasPlan.Migrations;

namespace ConsultasPlan.Tests;

// Base como las que creaba EnsureCreated antes de incorporar migraciones: esquema de
// EsquemaInicial sin historial. Los datos se cargan por SQL porque el modelo actual ya no
// coincide con ese esquema (especialidad y plan eran texto).
public sealed class BaseEsquemaInicial : IDisposable
{
    public static readonly string IdEsquemaInicial =
        typeof(EsquemaInicial).GetCustomAttribute<MigrationAttribute>()!.Id;

    public static readonly string IdPlanesYCoberturas =
        typeof(PlanesYCoberturas).GetCustomAttribute<MigrationAttribute>()!.Id;

    public static readonly string IdEliminarConsultasUsadas =
        typeof(EliminarConsultasUsadas).GetCustomAttribute<MigrationAttribute>()!.Id;

    public SqliteConnection Conexion { get; }

    public BaseEsquemaInicial()
    {
        Conexion = new SqliteConnection("DataSource=:memory:");
        Conexion.Open();
        using var context = CrearContexto();
        context.GetService<IMigrator>().Migrate(IdEsquemaInicial);
        Ejecutar("DROP TABLE \"__EFMigrationsHistory\"");
    }

    public void Dispose() => Conexion.Dispose();

    public AppDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(Conexion).Options);

    public void Inicializar()
    {
        using var context = CrearContexto();
        InicializadorBaseDeDatos.Inicializar(context);
    }

    public void MigrarA(string idMigracion)
    {
        using var context = CrearContexto();
        context.GetService<IMigrator>().Migrate(idMigracion);
    }

    public void AgregarSede(int id, string nombre = "Sede existente") =>
        Ejecutar($"INSERT INTO \"Sedes\" VALUES ({id}, '{nombre}', 'Calle 123')");

    public void AgregarProfesional(int id, string especialidad, int sedeId = 1) =>
        Ejecutar($"INSERT INTO \"Profesionales\" VALUES ({id}, 'Profesional {id}', '{especialidad}', {sedeId})");

    public void AgregarAfiliado(int id, string dni, string plan = "Plan Integral") =>
        Ejecutar("INSERT INTO \"Afiliados\" (\"Id\", \"NombreCompleto\", \"DNI\", \"Email\", \"Telefono\", \"Plan\", " +
                 "\"ConsultasUsadas\", \"Bloqueado\", \"FechaBloqueo\", \"createdAt\", \"isActive\") " +
                 $"VALUES ({id}, 'Afiliado {id}', '{dni}', 'afiliado{id}@test.com', '11000000{id:00}', '{plan}', " +
                 $"{id % 3}, {id % 2}, '2026-04-0{id % 9 + 1} 00:00:00', '2025-12-0{id % 9 + 1} 00:00:00', 1)");

    public void AgregarConsulta(int id, int afiliadoId, int profesionalId) =>
        Ejecutar("INSERT INTO \"Consultas\" VALUES " +
                 $"({id}, {afiliadoId}, {profesionalId}, '2026-02-01 10:00:00', 'Atendido', 'Presencial', '2026-01-15 00:00:00', 'Control')");

    public void Ejecutar(string sql)
    {
        using var comando = Conexion.CreateCommand();
        comando.CommandText = sql;
        comando.ExecuteNonQuery();
    }

    // Cada fila como texto con sus columnas separadas por "|": las comparaciones quedan legibles.
    public List<string> Filas(string sql)
    {
        using var comando = Conexion.CreateCommand();
        comando.CommandText = sql;
        using var lector = comando.ExecuteReader();
        var filas = new List<string>();
        while (lector.Read())
            filas.Add(string.Join("|", Enumerable.Range(0, lector.FieldCount).Select(i => lector.IsDBNull(i) ? "NULL" : lector.GetValue(i).ToString())));
        return filas;
    }

    public bool ExisteTabla(string tabla) =>
        Filas($"SELECT name FROM sqlite_master WHERE type = 'table' AND name = '{tabla}'").Count > 0;
}
