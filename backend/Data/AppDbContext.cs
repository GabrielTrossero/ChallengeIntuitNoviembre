using Microsoft.EntityFrameworkCore;
using ConsultasPlan.Models;

namespace ConsultasPlan.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Afiliado> Afiliados { get; set; }
    public DbSet<Consulta> Consultas { get; set; }
    public DbSet<Profesional> Profesionales { get; set; }
    public DbSet<Sede> Sedes { get; set; }
    public DbSet<Especialidad> Especialidades { get; set; }
    public DbSet<Plan> Planes { get; set; }
    public DbSet<Cobertura> Coberturas { get; set; }
    public DbSet<LimiteCobertura> LimitesCobertura { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Consulta>()
            .Property(c => c.Estado)
            .HasConversion<string>();

        modelBuilder.Entity<Consulta>()
            .Property(c => c.Modalidad)
            .HasConversion<string>();

        // Nada se borra físicamente (los afiliados tienen baja lógica): Restrict hace que la base
        // rechace un borrado que se llevaría el historial de consultas, en lugar de propagarlo.
        modelBuilder.Entity<Consulta>()
            .HasOne(c => c.Profesional)
            .WithMany()
            .HasForeignKey(c => c.ProfesionalId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Profesional>()
            .HasOne(p => p.Sede)
            .WithMany()
            .HasForeignKey(p => p.SedeId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Consulta>()
            .HasOne(c => c.Afiliado)
            .WithMany()
            .HasForeignKey(c => c.AfiliadoId)
            .OnDelete(DeleteBehavior.SetNull);

        // Para contar las consultas de un afiliado dentro de un período al calcular el cupo.
        modelBuilder.Entity<Consulta>()
            .HasIndex(c => new { c.AfiliadoId, c.FechaHora });

        modelBuilder.Entity<Afiliado>()
            .HasIndex(a => a.DNI)
            .IsUnique();

        modelBuilder.Entity<Afiliado>()
            .HasOne(a => a.Plan)
            .WithMany()
            .HasForeignKey(a => a.PlanId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Profesional>()
            .HasOne(p => p.Especialidad)
            .WithMany()
            .HasForeignKey(p => p.EspecialidadId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Especialidad>(especialidad =>
        {
            especialidad.ToTable(tabla => tabla.HasCheckConstraint("CK_Especialidades_Nombre", "TRIM(\"Nombre\") <> ''"));
            especialidad.HasIndex(e => e.Nombre).IsUnique();
        });

        modelBuilder.Entity<Plan>(plan =>
        {
            plan.ToTable(tabla => tabla.HasCheckConstraint("CK_Planes_Nombre", "TRIM(\"Nombre\") <> ''"));
            plan.HasIndex(p => p.Nombre).IsUnique();
        });

        modelBuilder.Entity<Cobertura>()
            .HasOne(c => c.Plan)
            .WithMany(p => p.Coberturas)
            .HasForeignKey(c => c.PlanId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Cobertura>()
            .HasOne(c => c.Especialidad)
            .WithMany()
            .HasForeignKey(c => c.EspecialidadId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Cobertura>()
            .HasIndex(c => new { c.PlanId, c.EspecialidadId })
            .IsUnique();

        // La unicidad de (CoberturaId, Periodo, Modalidad) no está acá: en SQLite dos NULL no
        // colisionan en un índice UNIQUE y EF no puede expresar uno sobre COALESCE(Modalidad, ''),
        // así que se crea por SQL en la migración PlanesYCoberturas.
        modelBuilder.Entity<LimiteCobertura>(limite =>
        {
            limite.ToTable(tabla =>
            {
                tabla.HasCheckConstraint("CK_LimitesCobertura_Periodo",
                    $"\"Periodo\" IN ({ValoresPermitidos<PeriodoLimite>()})");
                tabla.HasCheckConstraint("CK_LimitesCobertura_Modalidad",
                    $"\"Modalidad\" IS NULL OR \"Modalidad\" IN ({ValoresPermitidos<ModalidadConsulta>()})");
                tabla.HasCheckConstraint("CK_LimitesCobertura_Cantidad", "\"Cantidad\" > 0");
            });

            limite.Property(l => l.Periodo).HasConversion<string>();
            limite.Property(l => l.Modalidad).HasConversion<string>();

            limite.HasOne(l => l.Cobertura)
                .WithMany(c => c.Limites)
                .HasForeignKey(l => l.CoberturaId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    // Derivado del enum: si se agrega un valor, el modelo cambia y EF pide una migración
    // que actualice el CHECK, en lugar de que la base lo rechace sin aviso.
    private static string ValoresPermitidos<TEnum>() where TEnum : struct, Enum =>
        string.Join(", ", Enum.GetNames<TEnum>().Select(nombre => $"'{nombre}'"));
}
