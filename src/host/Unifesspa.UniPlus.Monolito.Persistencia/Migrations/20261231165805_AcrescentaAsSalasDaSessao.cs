using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AcrescentaAsSalasDaSessao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "discussao_convites",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true,
                comment: "Situação dos convites da sala da discussão. Códigos: POR_ENVIAR, ENVIADOS, ENVIADOS_SEM_TODA_A_BANCA, NAO_ENVIADOS.");

            migrationBuilder.AddColumn<string>(
                name: "discussao_evento_id",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "character varying(1024)",
                maxLength: 1024,
                nullable: true,
                comment: "Identificador do evento da sala da discussão.");

            migrationBuilder.AddColumn<bool>(
                name: "discussao_gravacao_confirmada",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "boolean",
                nullable: true,
                comment: "Gravação confirmada na sala da discussão.");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "discussao_proxima_tentativa_em",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "timestamp with time zone",
                nullable: true,
                comment: "Instante da próxima tentativa da sala da discussão.");

            migrationBuilder.AddColumn<bool>(
                name: "discussao_restricao_confirmada",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "boolean",
                nullable: true,
                comment: "Restrição de acesso confirmada na sala da discussão.");

            migrationBuilder.AddColumn<string>(
                name: "discussao_sala_id",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "character varying(1024)",
                maxLength: 1024,
                nullable: true,
                comment: "Identificador da sala da discussão.");

            migrationBuilder.AddColumn<string>(
                name: "discussao_situacao",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true,
                comment: "Situação da sala da discussão. Códigos: POR_CRIAR, AGUARDANDO_CONFERENCIA, CONFIGURANDO, PRONTA, NAO_CRIADA, POR_CANCELAR, CANCELADA, LINK_INFORMADO.");

            migrationBuilder.AddColumn<int>(
                name: "discussao_tentativas",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "integer",
                nullable: true,
                comment: "Tentativas de operação da sala da discussão.");

            migrationBuilder.AddColumn<string>(
                name: "entrevista_convites",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true,
                comment: "Situação dos convites da sala da entrevista. Códigos: POR_ENVIAR, ENVIADOS, ENVIADOS_SEM_TODA_A_BANCA, NAO_ENVIADOS.");

            migrationBuilder.AddColumn<string>(
                name: "entrevista_evento_id",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "character varying(1024)",
                maxLength: 1024,
                nullable: true,
                comment: "Identificador do evento da sala da entrevista.");

            migrationBuilder.AddColumn<bool>(
                name: "entrevista_gravacao_confirmada",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "boolean",
                nullable: true,
                comment: "Gravação confirmada na sala da entrevista.");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "entrevista_proxima_tentativa_em",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "timestamp with time zone",
                nullable: true,
                comment: "Instante da próxima tentativa da sala da entrevista.");

            migrationBuilder.AddColumn<bool>(
                name: "entrevista_restricao_confirmada",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "boolean",
                nullable: true,
                comment: "Restrição de acesso confirmada na sala da entrevista.");

            migrationBuilder.AddColumn<string>(
                name: "entrevista_sala_id",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "character varying(1024)",
                maxLength: 1024,
                nullable: true,
                comment: "Identificador da sala da entrevista.");

            migrationBuilder.AddColumn<string>(
                name: "entrevista_situacao",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true,
                comment: "Situação da sala da entrevista. Códigos: POR_CRIAR, AGUARDANDO_CONFERENCIA, CONFIGURANDO, PRONTA, NAO_CRIADA, POR_CANCELAR, CANCELADA, LINK_INFORMADO.");

            migrationBuilder.AddColumn<int>(
                name: "entrevista_tentativas",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "integer",
                nullable: true,
                comment: "Tentativas de operação da sala da entrevista.");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "salas_posse_ate",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "timestamp with time zone",
                nullable: true,
                comment: "Prazo da posse do trabalho das salas.");

            migrationBuilder.AddColumn<Guid>(
                name: "salas_posse_id",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "uuid",
                nullable: true,
                comment: "Identificador da posse do trabalho das salas.");

            migrationBuilder.AddColumn<int>(
                name: "salas_revisao",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "integer",
                nullable: true,
                comment: "Revisão do trabalho das salas.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sessoes_da_banca_discussao_convites",
                schema: "selecao",
                table: "sessoes_da_banca",
                sql: "discussao_convites IN ('POR_ENVIAR', 'ENVIADOS', 'ENVIADOS_SEM_TODA_A_BANCA', 'NAO_ENVIADOS')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sessoes_da_banca_discussao_situacao",
                schema: "selecao",
                table: "sessoes_da_banca",
                sql: "discussao_situacao IN ('POR_CRIAR', 'AGUARDANDO_CONFERENCIA', 'CONFIGURANDO', 'PRONTA', 'NAO_CRIADA', 'POR_CANCELAR', 'CANCELADA', 'LINK_INFORMADO')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sessoes_da_banca_entrevista_convites",
                schema: "selecao",
                table: "sessoes_da_banca",
                sql: "entrevista_convites IN ('POR_ENVIAR', 'ENVIADOS', 'ENVIADOS_SEM_TODA_A_BANCA', 'NAO_ENVIADOS')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sessoes_da_banca_entrevista_situacao",
                schema: "selecao",
                table: "sessoes_da_banca",
                sql: "entrevista_situacao IN ('POR_CRIAR', 'AGUARDANDO_CONFERENCIA', 'CONFIGURANDO', 'PRONTA', 'NAO_CRIADA', 'POR_CANCELAR', 'CANCELADA', 'LINK_INFORMADO')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sessoes_da_banca_salas",
                schema: "selecao",
                table: "sessoes_da_banca",
                sql: "num_nonnulls(entrevista_situacao, entrevista_convites, entrevista_restricao_confirmada, entrevista_gravacao_confirmada, entrevista_tentativas, discussao_situacao, discussao_convites, discussao_restricao_confirmada, discussao_gravacao_confirmada, discussao_tentativas, salas_revisao) IN (0, 11) AND (salas_revisao IS NOT NULL OR num_nonnulls(entrevista_evento_id, entrevista_sala_id, entrevista_proxima_tentativa_em, discussao_evento_id, discussao_sala_id, discussao_proxima_tentativa_em, salas_posse_id, salas_posse_ate) = 0) AND (forma <> 'PRESENCIAL' OR salas_revisao IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sessoes_da_banca_salas_numeros",
                schema: "selecao",
                table: "sessoes_da_banca",
                sql: "entrevista_tentativas >= 0 AND discussao_tentativas >= 0 AND salas_revisao >= 1");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sessoes_da_banca_salas_posse",
                schema: "selecao",
                table: "sessoes_da_banca",
                sql: "num_nonnulls(salas_posse_id, salas_posse_ate) IN (0, 2)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_sessoes_da_banca_discussao_convites",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sessoes_da_banca_discussao_situacao",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sessoes_da_banca_entrevista_convites",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sessoes_da_banca_entrevista_situacao",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sessoes_da_banca_salas",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sessoes_da_banca_salas_numeros",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sessoes_da_banca_salas_posse",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropColumn(
                name: "discussao_convites",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropColumn(
                name: "discussao_evento_id",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropColumn(
                name: "discussao_gravacao_confirmada",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropColumn(
                name: "discussao_proxima_tentativa_em",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropColumn(
                name: "discussao_restricao_confirmada",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropColumn(
                name: "discussao_sala_id",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropColumn(
                name: "discussao_situacao",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropColumn(
                name: "discussao_tentativas",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropColumn(
                name: "entrevista_convites",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropColumn(
                name: "entrevista_evento_id",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropColumn(
                name: "entrevista_gravacao_confirmada",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropColumn(
                name: "entrevista_proxima_tentativa_em",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropColumn(
                name: "entrevista_restricao_confirmada",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropColumn(
                name: "entrevista_sala_id",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropColumn(
                name: "entrevista_situacao",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropColumn(
                name: "entrevista_tentativas",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropColumn(
                name: "salas_posse_ate",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropColumn(
                name: "salas_posse_id",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropColumn(
                name: "salas_revisao",
                schema: "selecao",
                table: "sessoes_da_banca");
        }
    }
}
