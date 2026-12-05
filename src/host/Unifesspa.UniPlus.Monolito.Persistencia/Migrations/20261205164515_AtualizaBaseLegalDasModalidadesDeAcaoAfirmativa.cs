namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations;

using Microsoft.EntityFrameworkCore.Migrations;

public partial class AtualizaBaseLegalDasModalidadesDeAcaoAfirmativa : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            UPDATE configuracao.modalidades
            SET base_legal = CASE codigo
                WHEN 'AC_PCD' THEN 'Res. CONSEPE 967/2026, art. 1º'
                WHEN 'AC_I' THEN 'Res. CONSEPE 967/2026, art. 2º, I'
                WHEN 'AC_Q' THEN 'Res. CONSEPE 967/2026, art. 2º, II'
            END
            WHERE codigo IN ('AC_PCD', 'AC_I', 'AC_Q') AND base_legal LIKE '%532/2021%';

            UPDATE selecao.regras_do_catalogo catalogo
            SET base_legal = regra.base_legal, hash = regra.hash_novo
            FROM (VALUES
                ('DISTRIBUICAO_INSTITUCIONAL', '190f3b85b20e2e3e38c3f12c1580c4fb352bf3e4beb5e6f9ca51217280c0a6f0', 'Res. CONSEPE 967/2026, art. 1º e art. 2º, I e II (vagas PcD/Indígena/Quilombola); Portaria MEC 18/2012 art. 12 (reservas suplementares e outras ações afirmativas)'),
                ('DISTRIBUICAO_POR_ACRESCIMO_INDIGENA_E_QUILOMBOLA', '85ea92af8fc6e0d4a2e00ea468333d8e66c25bd7d09ca91270f441850bdf894d', 'Res. CONSEPE 967/2026, art. 2º, I e II (vagas por acréscimo para candidatos indígenas e quilombolas)'),
                ('DISTRIBUICAO_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA', '34a8534c10d64f6e561a312a3915255bbf6bc78a69473a34b2fc2d46a646c560', 'Res. CONSEPE 967/2026, art. 1º (reserva de vaga para pessoa com deficiência); Portaria MEC 18/2012 art. 12')
            ) AS regra(codigo, hash_novo, base_legal)
            WHERE catalogo.codigo = regra.codigo AND catalogo.versao = 'v1'
              AND catalogo.base_legal LIKE '%532/2021%';

            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
    }
}
