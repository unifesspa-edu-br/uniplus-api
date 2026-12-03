using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AcrescentaCidadeERegimeNaCopiaDaOferta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "oferta_cidade_do_local",
                schema: "ingresso",
                table: "matriculas",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true,
                comment: "Cidade do local da oferta, copiada da convocação que originou a matrícula.");

            migrationBuilder.AddColumn<string>(
                name: "oferta_regime_de_turno",
                schema: "ingresso",
                table: "matriculas",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true,
                comment: "Regime de turno da oferta, copiado da convocação que originou a matrícula.");

            migrationBuilder.AddColumn<string>(
                name: "oferta_cidade_do_local",
                schema: "ingresso",
                table: "convocacoes",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true,
                comment: "Cidade do local da oferta, copiada da oferta congelada na versão do processo seletivo que a chamada segue, na criação da convocação.");

            migrationBuilder.AddColumn<string>(
                name: "oferta_regime_de_turno",
                schema: "ingresso",
                table: "convocacoes",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true,
                comment: "Regime de turno da oferta, copiado da oferta congelada na versão do processo seletivo que a chamada segue, na criação da convocação.");

            migrationBuilder.AddColumn<string>(
                name: "oferta_cidade_do_local",
                schema: "selecao",
                table: "configuracoes_de_vagas",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true,
                comment: "Cidade do local da oferta, copiada do cadastro na definição da distribuição e na publicação.");

            migrationBuilder.AddColumn<string>(
                name: "oferta_regime_de_turno",
                schema: "selecao",
                table: "configuracoes_de_vagas",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true,
                comment: "Regime de turno da oferta, copiado do cadastro na definição da distribuição e na publicação.");

            migrationBuilder.Sql("""
                UPDATE selecao.configuracoes_de_vagas AS distribuicao
                SET oferta_cidade_do_local = local.cidade_nome,
                    oferta_regime_de_turno = oferta.regime_de_turno
                FROM configuracao.ofertas_de_curso AS oferta
                JOIN configuracao.locais_de_oferta AS local ON local.id = oferta.local_oferta_id
                WHERE oferta.id = distribuicao.oferta_curso_origem_id
                  AND distribuicao.oferta_curso_codigo IS NOT NULL;

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM selecao.configuracoes_de_vagas
                               WHERE oferta_curso_codigo IS NOT NULL
                                 AND (oferta_cidade_do_local IS NULL OR oferta_regime_de_turno IS NULL)) THEN
                        RAISE EXCEPTION 'Não foi possível preencher a cidade e o regime de todas as ofertas.';
                    END IF;
                END $$;

                UPDATE ingresso.convocacoes AS convocacao
                SET oferta_cidade_do_local = origem.cidade,
                    oferta_regime_de_turno = origem.regime
                FROM (
                    SELECT c.id, min(d.oferta_cidade_do_local) AS cidade,
                           min(d.oferta_regime_de_turno) AS regime
                    FROM ingresso.convocacoes AS c
                    JOIN selecao.inscricoes AS inscricao ON inscricao.id = c.inscricao_id
                    JOIN selecao.configuracoes_de_vagas AS d
                      ON d.processo_seletivo_id = inscricao.processo_seletivo_id
                     AND d.oferta_curso_codigo = c.oferta_curso_codigo
                     AND d.oferta_curso_nome = c.oferta_curso_nome
                     AND d.oferta_curso_grau = c.oferta_curso_grau
                     AND d.oferta_unidade_ofertante_nome = c.oferta_unidade_ofertante_nome
                     AND d.oferta_turnos = c.oferta_turnos
                    GROUP BY c.id
                    HAVING count(DISTINCT d.oferta_curso_origem_id) = 1
                ) AS origem
                WHERE convocacao.id = origem.id;

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM ingresso.convocacoes
                               WHERE oferta_cidade_do_local IS NULL OR oferta_regime_de_turno IS NULL) THEN
                        RAISE EXCEPTION 'Não foi possível identificar uma única oferta para preencher a cidade e o regime de todas as convocações.';
                    END IF;
                END $$;

                UPDATE ingresso.matriculas AS matricula
                SET oferta_cidade_do_local = convocacao.oferta_cidade_do_local,
                    oferta_regime_de_turno = convocacao.oferta_regime_de_turno
                FROM ingresso.convocacoes AS convocacao
                WHERE convocacao.id = matricula.convocacao_id;

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM ingresso.matriculas
                               WHERE oferta_cidade_do_local IS NULL OR oferta_regime_de_turno IS NULL) THEN
                        RAISE EXCEPTION 'Não foi possível preencher a cidade e o regime de todas as matrículas a partir das convocações.';
                    END IF;
                END $$;

                ALTER TABLE ingresso.convocacoes
                    ALTER COLUMN oferta_cidade_do_local SET NOT NULL,
                    ALTER COLUMN oferta_regime_de_turno SET NOT NULL;
                ALTER TABLE ingresso.matriculas
                    ALTER COLUMN oferta_cidade_do_local SET NOT NULL,
                    ALTER COLUMN oferta_regime_de_turno SET NOT NULL;
                """);


        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "oferta_cidade_do_local",
                schema: "ingresso",
                table: "matriculas");

            migrationBuilder.DropColumn(
                name: "oferta_regime_de_turno",
                schema: "ingresso",
                table: "matriculas");

            migrationBuilder.DropColumn(
                name: "oferta_cidade_do_local",
                schema: "ingresso",
                table: "convocacoes");

            migrationBuilder.DropColumn(
                name: "oferta_regime_de_turno",
                schema: "ingresso",
                table: "convocacoes");

            migrationBuilder.DropColumn(
                name: "oferta_cidade_do_local",
                schema: "selecao",
                table: "configuracoes_de_vagas");

            migrationBuilder.DropColumn(
                name: "oferta_regime_de_turno",
                schema: "selecao",
                table: "configuracoes_de_vagas");
        }
    }
}
