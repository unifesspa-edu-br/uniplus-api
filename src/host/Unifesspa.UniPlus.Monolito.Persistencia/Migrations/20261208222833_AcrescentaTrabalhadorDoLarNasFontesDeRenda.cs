using Microsoft.EntityFrameworkCore.Migrations;

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations;

public partial class AcrescentaTrabalhadorDoLarNasFontesDeRenda : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            INSERT INTO configuracao.opcoes_dos_dados
                (id, dado_do_candidato_id, codigo, descricao, ordem, ativo, created_at)
            SELECT
                'fa70d000-0000-7000-8000-000000000158', d.id, 'TRABALHADOR_DO_LAR', 'Trabalhador(a) do lar', 11, true, '2026-01-01 00:00:00+00'
            FROM configuracao.dados_do_candidato d
            WHERE d.codigo = 'CATEGORIA_RENDA_MEMBRO_FAMILIA'
                AND NOT EXISTS (
                    SELECT 1 FROM configuracao.opcoes_dos_dados o
                    WHERE o.dado_do_candidato_id = d.id AND o.codigo = 'TRABALHADOR_DO_LAR')
            ON CONFLICT (dado_do_candidato_id, codigo) DO NOTHING;
            """);

    protected override void Down(MigrationBuilder migrationBuilder)
    {
    }
}
