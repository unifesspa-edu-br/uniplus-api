using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations;

public partial class ClassificaNomesDoCandidatoComoIdentificador : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Só altera itens sem ato da proteção; em produção e homologação, o ato existente preserva as linhas.
        migrationBuilder.Sql("""
            UPDATE configuracao.dados_do_candidato AS dado
            SET classificacao_protecao = 'IDENTIFICADOR'
            WHERE dado.codigo IN ('NOME', 'NOME_SOCIAL')
              AND dado.classificacao_protecao = 'PESSOAL'
              AND dado.semeado_pelo_sistema
              AND dado.protecao_situacao = 'PENDENTE'
              AND NOT EXISTS (SELECT 1 FROM configuracao.atos_da_protecao_do_catalogo AS ato
                              WHERE ato.cadastro = 'DADO_DO_CANDIDATO' AND ato.item_codigo = dado.codigo);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            UPDATE configuracao.dados_do_candidato AS dado
            SET classificacao_protecao = 'PESSOAL'
            WHERE dado.codigo IN ('NOME', 'NOME_SOCIAL')
              AND dado.classificacao_protecao = 'IDENTIFICADOR'
              AND dado.semeado_pelo_sistema
              AND dado.protecao_situacao = 'PENDENTE'
              AND NOT EXISTS (SELECT 1 FROM configuracao.atos_da_protecao_do_catalogo AS ato
                              WHERE ato.cadastro = 'DADO_DO_CANDIDATO' AND ato.item_codigo = dado.codigo);
            """);
    }
}
