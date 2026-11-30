using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ConsultasPlan.Migrations
{
    // Reordenada a mano respecto de lo que genera EF: en una base con datos, especialidades y
    // planes se crean a partir de los textos existentes (InicializadorBaseDeDatos verifica antes
    // que no haya vacíos ni nombres que difieran solo en mayúsculas) y cada fila se asocia por
    // nombre antes de borrar las columnas de texto. En una base nueva esos pasos no encuentran filas y solo
    // quedan "Plan Integral", "Nutrición" y la cobertura con sus límites.
    /// <inheritdoc />
    public partial class PlanesYCoberturas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Especialidades",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Nombre = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Especialidades", x => x.Id);
                    table.CheckConstraint("CK_Especialidades_Nombre", "TRIM(\"Nombre\") <> ''");
                });

            migrationBuilder.CreateTable(
                name: "Planes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Nombre = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Planes", x => x.Id);
                    table.CheckConstraint("CK_Planes_Nombre", "TRIM(\"Nombre\") <> ''");
                });

            migrationBuilder.CreateTable(
                name: "Coberturas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PlanId = table.Column<int>(type: "INTEGER", nullable: false),
                    EspecialidadId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Coberturas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Coberturas_Especialidades_EspecialidadId",
                        column: x => x.EspecialidadId,
                        principalTable: "Especialidades",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Coberturas_Planes_PlanId",
                        column: x => x.PlanId,
                        principalTable: "Planes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LimitesCobertura",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CoberturaId = table.Column<int>(type: "INTEGER", nullable: false),
                    Periodo = table.Column<string>(type: "TEXT", nullable: false),
                    Modalidad = table.Column<string>(type: "TEXT", nullable: true),
                    Cantidad = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LimitesCobertura", x => x.Id);
                    table.CheckConstraint("CK_LimitesCobertura_Cantidad", "\"Cantidad\" > 0");
                    table.CheckConstraint("CK_LimitesCobertura_Modalidad", "\"Modalidad\" IS NULL OR \"Modalidad\" IN ('Presencial', 'Virtual')");
                    table.CheckConstraint("CK_LimitesCobertura_Periodo", "\"Periodo\" IN ('Anual', 'Mensual')");
                    table.ForeignKey(
                        name: "FK_LimitesCobertura_Coberturas_CoberturaId",
                        column: x => x.CoberturaId,
                        principalTable: "Coberturas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Especialidades_Nombre",
                table: "Especialidades",
                column: "Nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Planes_Nombre",
                table: "Planes",
                column: "Nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Coberturas_EspecialidadId",
                table: "Coberturas",
                column: "EspecialidadId");

            migrationBuilder.CreateIndex(
                name: "IX_Coberturas_PlanId_EspecialidadId",
                table: "Coberturas",
                columns: new[] { "PlanId", "EspecialidadId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LimitesCobertura_CoberturaId",
                table: "LimitesCobertura",
                column: "CoberturaId");

            // COALESCE para que dos límites "todas las modalidades" (NULL) del mismo período
            // choquen: en un UNIQUE común SQLite considera distintos a dos NULL. EF no lo
            // modela, así que si una migración futura reconstruye LimitesCobertura hay que
            // volver a crearlo.
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX \"IX_LimitesCobertura_CoberturaId_Periodo_Modalidad\" " +
                "ON \"LimitesCobertura\" (\"CoberturaId\", \"Periodo\", COALESCE(\"Modalidad\", ''));");

            migrationBuilder.AddColumn<int>(
                name: "EspecialidadId",
                table: "Profesionales",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PlanId",
                table: "Afiliados",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            // Ordenadas por primera aparición para que los ids sigan el orden de carga.
            migrationBuilder.Sql(
                """
                INSERT INTO "Especialidades" ("Nombre")
                SELECT TRIM("Especialidad") FROM "Profesionales"
                GROUP BY TRIM("Especialidad")
                ORDER BY MIN("Id");
                """);

            migrationBuilder.Sql(
                """
                INSERT INTO "Planes" ("Nombre")
                SELECT TRIM("Plan") FROM "Afiliados"
                GROUP BY TRIM("Plan")
                ORDER BY MIN("Id");
                """);

            migrationBuilder.Sql(
                """
                INSERT INTO "Planes" ("Nombre")
                SELECT 'Plan Integral'
                WHERE NOT EXISTS (SELECT 1 FROM "Planes" WHERE "Nombre" = 'Plan Integral');
                """);

            migrationBuilder.Sql(
                """
                INSERT INTO "Especialidades" ("Nombre")
                SELECT 'Nutrición'
                WHERE NOT EXISTS (SELECT 1 FROM "Especialidades" WHERE "Nombre" = 'Nutrición');
                """);

            migrationBuilder.Sql(
                """
                UPDATE "Profesionales"
                SET "EspecialidadId" = (
                    SELECT "Id" FROM "Especialidades"
                    WHERE "Especialidades"."Nombre" = TRIM("Profesionales"."Especialidad"));
                """);

            migrationBuilder.Sql(
                """
                UPDATE "Afiliados"
                SET "PlanId" = (
                    SELECT "Id" FROM "Planes"
                    WHERE "Planes"."Nombre" = TRIM("Afiliados"."Plan"));
                """);

            migrationBuilder.Sql(
                """
                INSERT INTO "Coberturas" ("PlanId", "EspecialidadId")
                SELECT "Planes"."Id", "Especialidades"."Id"
                FROM "Planes", "Especialidades"
                WHERE "Planes"."Nombre" = 'Plan Integral' AND "Especialidades"."Nombre" = 'Nutrición';
                """);

            migrationBuilder.Sql(
                """
                INSERT INTO "LimitesCobertura" ("CoberturaId", "Periodo", "Modalidad", "Cantidad")
                SELECT "Coberturas"."Id", "Limite"."Periodo", 'Presencial', "Limite"."Cantidad"
                FROM "Coberturas"
                JOIN "Planes" ON "Planes"."Id" = "Coberturas"."PlanId"
                JOIN "Especialidades" ON "Especialidades"."Id" = "Coberturas"."EspecialidadId"
                CROSS JOIN (SELECT 'Anual' AS "Periodo", 6 AS "Cantidad"
                            UNION ALL SELECT 'Mensual', 1) AS "Limite"
                WHERE "Planes"."Nombre" = 'Plan Integral' AND "Especialidades"."Nombre" = 'Nutrición';
                """);

            migrationBuilder.DropColumn(
                name: "Especialidad",
                table: "Profesionales");

            migrationBuilder.DropColumn(
                name: "Plan",
                table: "Afiliados");

            migrationBuilder.CreateIndex(
                name: "IX_Profesionales_EspecialidadId",
                table: "Profesionales",
                column: "EspecialidadId");

            migrationBuilder.CreateIndex(
                name: "IX_Afiliados_PlanId",
                table: "Afiliados",
                column: "PlanId");

            migrationBuilder.AddForeignKey(
                name: "FK_Afiliados_Planes_PlanId",
                table: "Afiliados",
                column: "PlanId",
                principalTable: "Planes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Profesionales_Especialidades_EspecialidadId",
                table: "Profesionales",
                column: "EspecialidadId",
                principalTable: "Especialidades",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Antes en cascada (código base): borrar una sede o un profesional se llevaba sus
            // consultas. Nada se borra físicamente, así que la base pasa a rechazarlo.
            migrationBuilder.DropForeignKey(
                name: "FK_Consultas_Profesionales_ProfesionalId",
                table: "Consultas");

            migrationBuilder.DropForeignKey(
                name: "FK_Profesionales_Sedes_SedeId",
                table: "Profesionales");

            migrationBuilder.AddForeignKey(
                name: "FK_Consultas_Profesionales_ProfesionalId",
                table: "Consultas",
                column: "ProfesionalId",
                principalTable: "Profesionales",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Profesionales_Sedes_SedeId",
                table: "Profesionales",
                column: "SedeId",
                principalTable: "Sedes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // InicializadorBaseDeDatos verifica antes de migrar que no haya DNI repetidos,
            // para informarlos en lugar de que este índice falle con un error genérico.
            migrationBuilder.CreateIndex(
                name: "IX_Afiliados_DNI",
                table: "Afiliados",
                column: "DNI",
                unique: true);

            // El índice compuesto empieza por AfiliadoId: reemplaza al de la clave foránea.
            migrationBuilder.DropIndex(
                name: "IX_Consultas_AfiliadoId",
                table: "Consultas");

            migrationBuilder.CreateIndex(
                name: "IX_Consultas_AfiliadoId_FechaHora",
                table: "Consultas",
                columns: new[] { "AfiliadoId", "FechaHora" });
        }

        // Vuelve a los textos a partir de las tablas. Se pierden las coberturas y sus límites,
        // que antes de esta migración no tenían dónde guardarse.
        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Especialidad",
                table: "Profesionales",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Plan",
                table: "Afiliados",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql(
                """
                UPDATE "Profesionales"
                SET "Especialidad" = (
                    SELECT "Nombre" FROM "Especialidades"
                    WHERE "Especialidades"."Id" = "Profesionales"."EspecialidadId");
                """);

            migrationBuilder.Sql(
                """
                UPDATE "Afiliados"
                SET "Plan" = (
                    SELECT "Nombre" FROM "Planes"
                    WHERE "Planes"."Id" = "Afiliados"."PlanId");
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_Afiliados_Planes_PlanId",
                table: "Afiliados");

            migrationBuilder.DropForeignKey(
                name: "FK_Profesionales_Especialidades_EspecialidadId",
                table: "Profesionales");

            migrationBuilder.DropIndex(
                name: "IX_Profesionales_EspecialidadId",
                table: "Profesionales");

            migrationBuilder.DropIndex(
                name: "IX_Afiliados_PlanId",
                table: "Afiliados");

            migrationBuilder.DropColumn(
                name: "EspecialidadId",
                table: "Profesionales");

            migrationBuilder.DropColumn(
                name: "PlanId",
                table: "Afiliados");

            // EF reconstruye Profesionales y Afiliados (sin las claves foráneas) recién al final de
            // la migración: hasta entonces siguen referenciando a Especialidades y Planes, y con
            // las claves foráneas activas SQLite no deja borrar esas tablas.
            migrationBuilder.Sql("PRAGMA foreign_keys = 0;", suppressTransaction: true);

            migrationBuilder.DropTable(
                name: "LimitesCobertura");

            migrationBuilder.DropTable(
                name: "Coberturas");

            migrationBuilder.DropTable(
                name: "Especialidades");

            migrationBuilder.DropTable(
                name: "Planes");

            migrationBuilder.Sql("PRAGMA foreign_keys = 1;", suppressTransaction: true);

            migrationBuilder.DropIndex(
                name: "IX_Afiliados_DNI",
                table: "Afiliados");

            migrationBuilder.DropIndex(
                name: "IX_Consultas_AfiliadoId_FechaHora",
                table: "Consultas");

            migrationBuilder.CreateIndex(
                name: "IX_Consultas_AfiliadoId",
                table: "Consultas",
                column: "AfiliadoId");

            migrationBuilder.DropForeignKey(
                name: "FK_Consultas_Profesionales_ProfesionalId",
                table: "Consultas");

            migrationBuilder.DropForeignKey(
                name: "FK_Profesionales_Sedes_SedeId",
                table: "Profesionales");

            migrationBuilder.AddForeignKey(
                name: "FK_Consultas_Profesionales_ProfesionalId",
                table: "Consultas",
                column: "ProfesionalId",
                principalTable: "Profesionales",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Profesionales_Sedes_SedeId",
                table: "Profesionales",
                column: "SedeId",
                principalTable: "Sedes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
