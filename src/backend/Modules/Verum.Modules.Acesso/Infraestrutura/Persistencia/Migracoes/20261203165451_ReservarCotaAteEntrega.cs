using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Verum.Modules.Acesso.Infraestrutura.Persistencia.Migracoes
{
    /// <inheritdoc />
    public partial class ReservarCotaAteEntrega : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RESERVA_ATE",
                schema: "acesso",
                table: "REGISTRO_USO",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RESERVA_ATE",
                schema: "acesso",
                table: "REGISTRO_USO");
        }
    }
}
