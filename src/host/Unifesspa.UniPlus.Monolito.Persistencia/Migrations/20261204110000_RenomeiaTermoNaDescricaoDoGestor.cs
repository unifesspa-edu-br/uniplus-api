using Microsoft.EntityFrameworkCore.Migrations;

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations;

public partial class RenomeiaTermoNaDescricaoDoGestor : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            UPDATE autorizacao.perfis
            SET descricao = 'Opera as concessões de acesso, mantém os perfis de acesso e publica o Termo de Confidencialidade e Responsabilidade.'
            WHERE governanca = 'GESTOR_DE_ACESSOS';
            """);

    protected override void Down(MigrationBuilder migrationBuilder)
    {
    }
}
