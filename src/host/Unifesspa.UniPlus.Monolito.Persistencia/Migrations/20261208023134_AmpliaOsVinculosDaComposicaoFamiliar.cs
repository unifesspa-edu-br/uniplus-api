using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AmpliaOsVinculosDaComposicaoFamiliar : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            migrationBuilder.Sql(SqlDosVinculosDaComposicaoFamiliar.Up);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            migrationBuilder.Sql(SqlDosVinculosDaComposicaoFamiliar.Down);
    }
}
