using Microsoft.EntityFrameworkCore.Migrations;

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations;

public partial class AcrescentaQuatroFontesDeRendaDaFamilia : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            INSERT INTO configuracao.opcoes_dos_dados
                (id, dado_do_candidato_id, codigo, descricao, ordem, ativo, created_at)
            VALUES
                ('fa70d000-0000-7000-8000-000000000143', 'fa700000-0000-7000-8000-000000000069', 'TRABALHO_INFORMAL_OU_ESPORADICO', 'Trabalho informal ou esporádico', 7, true, '2026-01-01 00:00:00+00'),
                ('fa70d000-0000-7000-8000-000000000144', 'fa700000-0000-7000-8000-000000000069', 'COMERCIANTE_OU_EMPRESARIO', 'Comerciante ou empresário', 8, true, '2026-01-01 00:00:00+00'),
                ('fa70d000-0000-7000-8000-000000000145', 'fa700000-0000-7000-8000-000000000069', 'MEI', 'Microempreendedor individual (MEI)', 9, true, '2026-01-01 00:00:00+00'),
                ('fa70d000-0000-7000-8000-000000000146', 'fa700000-0000-7000-8000-000000000069', 'PENSAO_ALIMENTICIA_OU_AUXILIO_TERCEIROS', 'Pensão alimentícia ou auxílio financeiro de terceiros', 10, true, '2026-01-01 00:00:00+00')
            ON CONFLICT (dado_do_candidato_id, codigo) DO NOTHING;
            """);

    protected override void Down(MigrationBuilder migrationBuilder)
    {
    }
}
