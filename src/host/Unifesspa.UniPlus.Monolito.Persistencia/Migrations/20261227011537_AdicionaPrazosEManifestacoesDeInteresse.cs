using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaPrazosEManifestacoesDeInteresse : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // As tabelas novas referenciam tabelas em uso: passado o prazo do bloqueio, a migration falha sem mudar nada.
            migrationBuilder.Sql("SET LOCAL lock_timeout = '5s';");

            migrationBuilder.CreateTable(
                name: "prazos_manifestacao_interesse",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do prazo."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo da chamada."),
                    versao_configuracao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Versão da configuração do processo que valia quando a chamada teve o primeiro prazo. A alteração do prazo conserva a mesma versão."),
                    fase_chave = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, comment: "Nome-chave da fase organizada em chamadas cuja unidade responsável altera e consulta o prazo. A alteração do prazo conserva a mesma fase."),
                    numero_da_chamada = table.Column<int>(type: "integer", nullable: false, comment: "Número da chamada que recebe as confirmações, a partir de 1."),
                    inicio = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora em que o prazo começa. A confirmação feita nesse instante já vale."),
                    fim = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora em que o prazo termina. A confirmação feita nesse instante ainda vale."),
                    definido_por_conta = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem definiu ou alterou o prazo."),
                    definido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora em que o prazo foi registrado."),
                    substitui_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Prazo anterior da mesma chamada que este substitui. Vazio no primeiro prazo da chamada.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_prazos_manifestacao_interesse", x => x.id);
                    table.UniqueConstraint("uq_prazos_manifestacao_interesse_chamada", x => new { x.id, x.processo_seletivo_id, x.numero_da_chamada });
                    table.CheckConstraint("ck_prazos_manifestacao_interesse_chamada", "numero_da_chamada >= 1");
                    table.CheckConstraint("ck_prazos_manifestacao_interesse_periodo", "fim > inicio");
                    table.CheckConstraint("ck_prazos_manifestacao_interesse_substitui", "substitui_id <> id");
                    table.ForeignKey(
                        name: "fk_prazos_manifestacao_interesse_anterior",
                        columns: x => new { x.substitui_id, x.processo_seletivo_id, x.numero_da_chamada },
                        principalSchema: "selecao",
                        principalTable: "prazos_manifestacao_interesse",
                        principalColumns: new[] { "id", "processo_seletivo_id", "numero_da_chamada" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_prazos_manifestacao_interesse_processo",
                        column: x => x.processo_seletivo_id,
                        principalSchema: "selecao",
                        principalTable: "processos_seletivos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_prazos_manifestacao_interesse_versao",
                        columns: x => new { x.versao_configuracao_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "versoes_configuracao",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Prazos em que a pessoa confirma o interesse nas vagas remanescentes, por chamada do processo seletivo. Uma linha nunca muda nem é apagada: a alteração do prazo grava outra linha.");

            migrationBuilder.CreateTable(
                name: "manifestacoes_de_interesse",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da confirmação, mostrado no comprovante."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo da inscrição."),
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Inscrição que confirmou o interesse."),
                    prazo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Prazo que valia no instante da confirmação."),
                    numero_da_chamada = table.Column<int>(type: "integer", nullable: false, comment: "Número da chamada em que o interesse foi confirmado, a partir de 1."),
                    confirmada_por_conta = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta que confirmou o interesse."),
                    confirmada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora em que o sistema recebeu a confirmação.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_manifestacoes_de_interesse", x => x.id);
                    table.CheckConstraint("ck_manifestacoes_de_interesse_chamada", "numero_da_chamada >= 1");
                    table.ForeignKey(
                        name: "fk_manifestacoes_de_interesse_inscricao",
                        column: x => x.inscricao_id,
                        principalSchema: "selecao",
                        principalTable: "inscricoes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_manifestacoes_de_interesse_prazo",
                        columns: x => new { x.prazo_id, x.processo_seletivo_id, x.numero_da_chamada },
                        principalSchema: "selecao",
                        principalTable: "prazos_manifestacao_interesse",
                        principalColumns: new[] { "id", "processo_seletivo_id", "numero_da_chamada" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_manifestacoes_de_interesse_processo",
                        column: x => x.processo_seletivo_id,
                        principalSchema: "selecao",
                        principalTable: "processos_seletivos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Confirmações de interesse nas vagas remanescentes, no máximo uma por inscrição em cada chamada. Uma linha nunca muda nem é apagada.");

            migrationBuilder.CreateIndex(
                name: "ix_manifestacoes_de_interesse_prazo",
                schema: "selecao",
                table: "manifestacoes_de_interesse",
                columns: new[] { "prazo_id", "processo_seletivo_id", "numero_da_chamada" });

            migrationBuilder.CreateIndex(
                name: "ix_manifestacoes_de_interesse_processo_chamada",
                schema: "selecao",
                table: "manifestacoes_de_interesse",
                columns: new[] { "processo_seletivo_id", "numero_da_chamada", "id" });

            migrationBuilder.CreateIndex(
                name: "ux_manifestacoes_de_interesse_inscricao_chamada",
                schema: "selecao",
                table: "manifestacoes_de_interesse",
                columns: new[] { "inscricao_id", "numero_da_chamada" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_prazos_manifestacao_interesse_processo_chamada",
                schema: "selecao",
                table: "prazos_manifestacao_interesse",
                columns: new[] { "processo_seletivo_id", "numero_da_chamada" });

            migrationBuilder.CreateIndex(
                name: "ix_prazos_manifestacao_interesse_versao_processo",
                schema: "selecao",
                table: "prazos_manifestacao_interesse",
                columns: new[] { "versao_configuracao_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ux_prazos_manifestacao_interesse_primeiro",
                schema: "selecao",
                table: "prazos_manifestacao_interesse",
                columns: new[] { "processo_seletivo_id", "numero_da_chamada" },
                unique: true,
                filter: "substitui_id IS NULL");

            migrationBuilder.CreateIndex(
                name: "ux_prazos_manifestacao_interesse_substitui",
                schema: "selecao",
                table: "prazos_manifestacao_interesse",
                columns: new[] { "substitui_id", "processo_seletivo_id", "numero_da_chamada" },
                unique: true,
                filter: "substitui_id IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "manifestacoes_de_interesse",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "prazos_manifestacao_interesse",
                schema: "selecao");
        }
    }
}
