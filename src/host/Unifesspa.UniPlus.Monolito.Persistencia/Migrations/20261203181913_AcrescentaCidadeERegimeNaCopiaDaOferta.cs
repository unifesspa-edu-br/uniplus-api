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
                nullable: false,
                comment: "Cidade do local da oferta, copiada da convocação que originou a matrícula.");

            migrationBuilder.AddColumn<string>(
                name: "oferta_regime_de_turno",
                schema: "ingresso",
                table: "matriculas",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                comment: "Regime de turno da oferta, copiado da convocação que originou a matrícula.");

            migrationBuilder.AddColumn<string>(
                name: "oferta_cidade_do_local",
                schema: "ingresso",
                table: "convocacoes",
                type: "character varying(250)",
                maxLength: 250,
                nullable: false,
                comment: "Cidade do local da oferta, copiada da oferta congelada na versão do processo seletivo que a chamada segue, na criação da convocação.");

            migrationBuilder.AddColumn<string>(
                name: "oferta_regime_de_turno",
                schema: "ingresso",
                table: "convocacoes",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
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
                WHERE oferta.id = distribuicao.oferta_curso_origem_id;

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM selecao.configuracoes_de_vagas
                               WHERE oferta_cidade_do_local IS NULL OR oferta_regime_de_turno IS NULL) THEN
                        RAISE EXCEPTION 'Não foi possível preencher a cidade e o regime de todas as ofertas.';
                    END IF;
                END $$;
                """);

            migrationBuilder.AlterColumn<string>(
                name: "oferta_cidade_do_local", schema: "selecao", table: "configuracoes_de_vagas",
                type: "character varying(250)", maxLength: 250, nullable: false,
                oldClrType: typeof(string), oldType: "character varying(250)", oldMaxLength: 250, oldNullable: true);
            migrationBuilder.AlterColumn<string>(
                name: "oferta_regime_de_turno", schema: "selecao", table: "configuracoes_de_vagas",
                type: "character varying(30)", maxLength: 30, nullable: false,
                oldClrType: typeof(string), oldType: "character varying(30)", oldMaxLength: 30, oldNullable: true);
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
