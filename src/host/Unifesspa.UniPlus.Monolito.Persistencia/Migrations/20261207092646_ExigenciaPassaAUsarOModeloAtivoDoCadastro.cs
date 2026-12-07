using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class ExigenciaPassaAUsarOModeloAtivoDoCadastro : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // A estrutura do envio de modelo por processo fica no banco, sem uso: nada se apaga (ADR-0188).
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // O Up não altera o banco, então não há o que desfazer.
        }
    }
}
