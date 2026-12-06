using Microsoft.EntityFrameworkCore.Migrations;

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations;

public partial class AtualizaDependenciasDaModalidadeDaSegundaOpcao : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        UPDATE configuracao.dados_do_candidato
        SET dependencias = ARRAY['MODALIDADE']::text[]
        WHERE codigo = 'MODALIDADE_SEGUNDA_OPCAO' AND dependencias = '{}'::text[];
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        UPDATE configuracao.dados_do_candidato
        SET dependencias = '{}'::text[]
        WHERE codigo = 'MODALIDADE_SEGUNDA_OPCAO' AND dependencias = ARRAY['MODALIDADE']::text[];
        """);
}
