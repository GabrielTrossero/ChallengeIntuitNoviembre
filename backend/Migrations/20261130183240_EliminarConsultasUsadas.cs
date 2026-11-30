using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ConsultasPlan.Migrations
{
    /// <inheritdoc />
    public partial class EliminarConsultasUsadas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ConsultasUsadas",
                table: "Afiliados");
        }

        // El valor anterior no se puede reconstruir: era un número cargado a mano, sin relación con
        // las consultas, y ninguna regla lo usaba. Se repone la columna en 0 para que el esquema
        // vuelva a ser el de PlanesYCoberturas.
        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ConsultasUsadas",
                table: "Afiliados",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }
    }
}
