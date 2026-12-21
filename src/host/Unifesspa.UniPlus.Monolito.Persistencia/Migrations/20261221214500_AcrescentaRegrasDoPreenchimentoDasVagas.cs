using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    public partial class AcrescentaRegrasDoPreenchimentoDasVagas : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $migration$
                DECLARE
                    regra record;
                BEGIN
                    FOR regra IN SELECT * FROM (VALUES
                        ('d0a00000-0000-7000-8000-000000000052'::uuid,
                         'OCUPACAO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA', 'v2', 'REGRA_OCUPACAO_VAGAS',
                         '{"ordem_de_ocupacao":["AC","LI_EP","LI_PCD","LI_Q","LI_PPI","LB_EP","LB_PCD","LB_Q","LB_PPI","AC_PCD"]}'::jsonb,
                         '["cada modalidade aparece uma única vez","a ordem cobre exatamente as modalidades da distribuição","o Quadro 3 do edital não é ordem de ocupação"]'::jsonb,
                         'Portaria Normativa MEC nº 18/2012, art. 14, § 3º, na redação da Portaria MEC nº 1.127/2024, para a ordem das cotas federais. Resolução CONSEPE nº 967/2026, art. 1º, para a reserva institucional AC_PCD. Decisão do CEPS de 21/12/2026, para a ocupação da AC_PCD após as cotas federais.',
                         '5daca3ecb2004f93f212fca171436b5506afa73a039b8cc76b5cb430c886bad4'),
                        ('d0a00000-0000-7000-8000-000000000053'::uuid,
                         'REMANEJAMENTO_NA_HORA', 'v1', 'REGRA_MOMENTO_REMANEJAMENTO', '{}'::jsonb,
                         '["a vaga sem candidato é remanejada antes de passar à modalidade seguinte","os destinos são tentados na ordem do quadro de remanejamento do processo"]'::jsonb,
                         'Decisão do CEPS de 21/12/2026: a vaga sem candidato é remanejada pelo quadro antes de passar à modalidade seguinte.',
                         'e7b580a87657f78722fe9772d2e314a760f2bd585502baf86fa9cc939b9ca8dc')
                    ) AS entradas(id, codigo, versao, tipo, declaracao, invariantes, base_legal, hash)
                    LOOP
                        IF EXISTS (SELECT 1 FROM selecao.regras_do_catalogo existente
                            WHERE existente.codigo = regra.codigo AND existente.versao = regra.versao
                              AND (existente.tipo IS DISTINCT FROM regra.tipo
                                OR existente.declaracao_da_regra IS DISTINCT FROM regra.declaracao
                                OR existente.invariantes IS DISTINCT FROM regra.invariantes
                                OR existente.base_legal IS DISTINCT FROM regra.base_legal
                                OR existente.hash IS DISTINCT FROM regra.hash)) THEN
                            RAISE EXCEPTION 'Definição divergente para a regra % versão %', regra.codigo, regra.versao;
                        END IF;
                        INSERT INTO selecao.regras_do_catalogo
                            (id, codigo, versao, tipo, declaracao_da_regra, invariantes, base_legal, hash, created_at, updated_at)
                        SELECT regra.id, regra.codigo, regra.versao, regra.tipo, regra.declaracao, regra.invariantes,
                               regra.base_legal, regra.hash, '2026-01-01 00:00:00+00'::timestamptz, NULL
                        WHERE NOT EXISTS (SELECT 1 FROM selecao.regras_do_catalogo existente
                            WHERE existente.codigo = regra.codigo AND existente.versao = regra.versao);
                    END LOOP;
                END
                $migration$;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM selecao.regras_do_catalogo
                WHERE (codigo = 'OCUPACAO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA' AND versao = 'v2')
                   OR (codigo = 'REMANEJAMENTO_NA_HORA' AND versao = 'v1');
                """);
        }
    }
}
