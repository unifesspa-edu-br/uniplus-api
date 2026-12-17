using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaPartesERecebimentosDoEnvioAoInep : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "ordem_de_registro",
                schema: "selecao",
                table: "geracoes_de_envio_ao_inep",
                type: "bigint",
                nullable: false,
                defaultValue: 0L,
                comment: "Ordem atribuída pelo banco para desempatar envios do mesmo escopo.")
                .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn);

            migrationBuilder.CreateTable(
                name: "inscricoes_na_parte_do_envio",
                schema: "selecao",
                columns: table => new
                {
                    geracao_de_envio_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da geração do envio."),
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da inscrição enviada."),
                    numero_da_parte = table.Column<int>(type: "integer", nullable: false, comment: "Número da parte em que a inscrição foi enviada.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_inscricoes_na_parte_do_envio", x => new { x.geracao_de_envio_id, x.inscricao_id });
                    table.CheckConstraint("ck_inscricoes_na_parte_do_envio_numero", "numero_da_parte >= 1");
                    table.ForeignKey(
                        name: "fk_inscricoes_na_parte_do_envio_geracao",
                        column: x => x.geracao_de_envio_id,
                        principalSchema: "selecao",
                        principalTable: "geracoes_de_envio_ao_inep",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_inscricoes_na_parte_do_envio_inscricao",
                        column: x => x.inscricao_id,
                        principalSchema: "selecao",
                        principalTable: "inscricoes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Inscrições e respectivas partes de uma geração de envio ao INEP.");

            migrationBuilder.CreateTable(
                name: "recebimentos_de_parte_do_envio",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do recebimento."),
                    geracao_de_envio_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da geração do envio."),
                    numero_da_parte = table.Column<int>(type: "integer", nullable: false, comment: "Número da parte do envio."),
                    importacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da importação do retorno."),
                    recebido_por = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem recebeu o retorno."),
                    recebido_por_nome = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Nome de quem recebeu o retorno, no momento da ação."),
                    recebido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora do recebimento do retorno.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_recebimentos_de_parte_do_envio", x => x.id);
                    table.CheckConstraint("ck_recebimentos_de_parte_do_envio_numero", "numero_da_parte >= 1");
                    table.ForeignKey(
                        name: "fk_recebimentos_de_parte_do_envio_geracao",
                        column: x => x.geracao_de_envio_id,
                        principalSchema: "selecao",
                        principalTable: "geracoes_de_envio_ao_inep",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_recebimentos_de_parte_do_envio_importacao",
                        column: x => x.importacao_id,
                        principalSchema: "selecao",
                        principalTable: "importacoes_de_notas_do_enem",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Registros acrescentados para os retornos recebidos de cada parte do envio ao INEP.");

            migrationBuilder.CreateIndex(
                name: "ux_importacoes_de_notas_do_enem_arquivo_no_escopo",
                schema: "selecao",
                table: "importacoes_de_notas_do_enem",
                columns: new[] { "processo_seletivo_id", "etapa_processo_id", "edicao_codigo", "arquivo_hash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_geracoes_de_envio_ao_inep_ordem_de_registro",
                schema: "selecao",
                table: "geracoes_de_envio_ao_inep",
                column: "ordem_de_registro",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_inscricoes_na_parte_do_envio_inscricao_id",
                schema: "selecao",
                table: "inscricoes_na_parte_do_envio",
                column: "inscricao_id");

            migrationBuilder.CreateIndex(
                name: "ix_inscricoes_na_parte_do_envio_parte",
                schema: "selecao",
                table: "inscricoes_na_parte_do_envio",
                columns: new[] { "geracao_de_envio_id", "numero_da_parte" });

            migrationBuilder.CreateIndex(
                name: "ix_recebimentos_de_parte_do_envio_importacao_id",
                schema: "selecao",
                table: "recebimentos_de_parte_do_envio",
                column: "importacao_id");

            migrationBuilder.CreateIndex(
                name: "ux_recebimentos_de_parte_do_envio_envio_parte_importacao",
                schema: "selecao",
                table: "recebimentos_de_parte_do_envio",
                columns: new[] { "geracao_de_envio_id", "numero_da_parte", "importacao_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "inscricoes_na_parte_do_envio",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "recebimentos_de_parte_do_envio",
                schema: "selecao");

            migrationBuilder.DropIndex(
                name: "ux_importacoes_de_notas_do_enem_arquivo_no_escopo",
                schema: "selecao",
                table: "importacoes_de_notas_do_enem");

            migrationBuilder.DropIndex(
                name: "ux_geracoes_de_envio_ao_inep_ordem_de_registro",
                schema: "selecao",
                table: "geracoes_de_envio_ao_inep");

            migrationBuilder.DropColumn(
                name: "ordem_de_registro",
                schema: "selecao",
                table: "geracoes_de_envio_ao_inep");
        }
    }
}
