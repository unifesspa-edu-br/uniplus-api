using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class DesativaOpcaoNaoInformadoDeCorOuRaca : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE configuracao.opcoes_dos_dados o SET ativo = false
                FROM configuracao.dados_do_candidato d
                WHERE o.dado_do_candidato_id = d.id AND d.codigo = 'COR_RACA' AND o.codigo = 'NAO_INFORMADO';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // ADR-0054: a reversão é feita por nova migration; reativar a opção devolveria à inscrição uma resposta que deixou de ser aceita.
        }
    }
}
