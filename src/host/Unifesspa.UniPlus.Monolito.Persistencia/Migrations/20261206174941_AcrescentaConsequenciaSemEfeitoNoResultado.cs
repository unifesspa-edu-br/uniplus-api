using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AcrescentaConsequenciaSemEfeitoNoResultado : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_regras_de_comprovacao_consequencia_do_descumprimento",
                schema: "selecao",
                table: "regras_de_comprovacao");

            migrationBuilder.DropCheckConstraint(
                name: "ck_formularios_processo_consequencia_da_falta_de_envio",
                schema: "selecao",
                table: "formularios_processo");

            migrationBuilder.DropCheckConstraint(
                name: "ck_documentos_exigidos_consequencia_do_descumprimento",
                schema: "selecao",
                table: "documentos_exigidos");

            migrationBuilder.DropCheckConstraint(
                name: "ck_bancas_requeridas_consequencia_da_ausencia",
                schema: "selecao",
                table: "bancas_requeridas");

            migrationBuilder.DropCheckConstraint(
                name: "ck_bancas_da_etapa_consequencia_da_ausencia",
                schema: "selecao",
                table: "bancas_da_etapa");

            migrationBuilder.AlterColumn<string>(
                name: "consequencia_do_descumprimento",
                schema: "selecao",
                table: "regras_de_comprovacao",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true,
                comment: "Códigos: ELIMINA_DO_PROCESSO, RETIRA_A_MODALIDADE, RETIRA_O_ACRESCIMO, SEM_EFEITO_NO_RESULTADO.",
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldNullable: true,
                oldComment: "Códigos: ELIMINA_DO_PROCESSO, RETIRA_A_MODALIDADE, RETIRA_O_ACRESCIMO.");

            migrationBuilder.AlterColumn<string>(
                name: "consequencia_da_falta_de_envio",
                schema: "selecao",
                table: "formularios_processo",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true,
                comment: "Consequência própria da falta de envio do formulário pelo candidato, nula quando o edital não a declara. Códigos: ELIMINA_DO_PROCESSO, RETIRA_A_MODALIDADE, RETIRA_O_ACRESCIMO, SEM_EFEITO_NO_RESULTADO.",
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldNullable: true,
                oldComment: "Consequência própria da falta de envio do formulário pelo candidato, nula quando o edital não a declara. Códigos: ELIMINA_DO_PROCESSO, RETIRA_A_MODALIDADE, RETIRA_O_ACRESCIMO.");

            migrationBuilder.AlterColumn<string>(
                name: "consequencia_do_descumprimento",
                schema: "selecao",
                table: "documentos_exigidos",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true,
                comment: "O que acontece com o candidato quando o documento não é enviado ou é indeferido; vazio quando não declarado. Códigos: ELIMINA_DO_PROCESSO, RETIRA_A_MODALIDADE, RETIRA_O_ACRESCIMO, SEM_EFEITO_NO_RESULTADO.",
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldNullable: true,
                oldComment: "O que acontece com o candidato quando o documento é indeferido; vazio quando a exigência não determina resultado. Códigos: ELIMINA_DO_PROCESSO, RETIRA_A_MODALIDADE, RETIRA_O_ACRESCIMO.");

            migrationBuilder.AlterColumn<string>(
                name: "consequencia_da_ausencia",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true,
                comment: "Consequência própria da ausência do candidato à banca. Códigos: ELIMINA_DO_PROCESSO, RETIRA_A_MODALIDADE, RETIRA_O_ACRESCIMO, SEM_EFEITO_NO_RESULTADO.",
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldNullable: true,
                oldComment: "Consequência própria da ausência do candidato à banca. Códigos: ELIMINA_DO_PROCESSO, RETIRA_A_MODALIDADE, RETIRA_O_ACRESCIMO.");

            migrationBuilder.AlterColumn<string>(
                name: "consequencia_da_ausencia",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true,
                comment: "Consequência própria da ausência do candidato à banca. Códigos: ELIMINA_DO_PROCESSO, RETIRA_A_MODALIDADE, RETIRA_O_ACRESCIMO, SEM_EFEITO_NO_RESULTADO.",
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldNullable: true,
                oldComment: "Consequência própria da ausência do candidato à banca. Códigos: ELIMINA_DO_PROCESSO, RETIRA_A_MODALIDADE, RETIRA_O_ACRESCIMO.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_regras_de_comprovacao_consequencia_do_descumprimento",
                schema: "selecao",
                table: "regras_de_comprovacao",
                sql: "consequencia_do_descumprimento IS NULL OR consequencia_do_descumprimento IN ('ELIMINA_DO_PROCESSO', 'RETIRA_A_MODALIDADE', 'RETIRA_O_ACRESCIMO', 'SEM_EFEITO_NO_RESULTADO')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_formularios_processo_consequencia_da_falta_de_envio",
                schema: "selecao",
                table: "formularios_processo",
                sql: "consequencia_da_falta_de_envio IS NULL OR consequencia_da_falta_de_envio IN ('ELIMINA_DO_PROCESSO', 'RETIRA_A_MODALIDADE', 'RETIRA_O_ACRESCIMO', 'SEM_EFEITO_NO_RESULTADO')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_documentos_exigidos_consequencia_do_descumprimento",
                schema: "selecao",
                table: "documentos_exigidos",
                sql: "consequencia_do_descumprimento IS NULL OR consequencia_do_descumprimento IN ('ELIMINA_DO_PROCESSO', 'RETIRA_A_MODALIDADE', 'RETIRA_O_ACRESCIMO', 'SEM_EFEITO_NO_RESULTADO')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_requeridas_consequencia_da_ausencia",
                schema: "selecao",
                table: "bancas_requeridas",
                sql: "consequencia_da_ausencia IS NULL OR consequencia_da_ausencia IN ('ELIMINA_DO_PROCESSO', 'RETIRA_A_MODALIDADE', 'RETIRA_O_ACRESCIMO', 'SEM_EFEITO_NO_RESULTADO')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_da_etapa_consequencia_da_ausencia",
                schema: "selecao",
                table: "bancas_da_etapa",
                sql: "consequencia_da_ausencia IS NULL OR consequencia_da_ausencia IN ('ELIMINA_DO_PROCESSO', 'RETIRA_A_MODALIDADE', 'RETIRA_O_ACRESCIMO', 'SEM_EFEITO_NO_RESULTADO')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_regras_de_comprovacao_consequencia_do_descumprimento",
                schema: "selecao",
                table: "regras_de_comprovacao");

            migrationBuilder.DropCheckConstraint(
                name: "ck_formularios_processo_consequencia_da_falta_de_envio",
                schema: "selecao",
                table: "formularios_processo");

            migrationBuilder.DropCheckConstraint(
                name: "ck_documentos_exigidos_consequencia_do_descumprimento",
                schema: "selecao",
                table: "documentos_exigidos");

            migrationBuilder.DropCheckConstraint(
                name: "ck_bancas_requeridas_consequencia_da_ausencia",
                schema: "selecao",
                table: "bancas_requeridas");

            migrationBuilder.DropCheckConstraint(
                name: "ck_bancas_da_etapa_consequencia_da_ausencia",
                schema: "selecao",
                table: "bancas_da_etapa");

            migrationBuilder.AlterColumn<string>(
                name: "consequencia_do_descumprimento",
                schema: "selecao",
                table: "regras_de_comprovacao",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true,
                comment: "Códigos: ELIMINA_DO_PROCESSO, RETIRA_A_MODALIDADE, RETIRA_O_ACRESCIMO.",
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldNullable: true,
                oldComment: "Códigos: ELIMINA_DO_PROCESSO, RETIRA_A_MODALIDADE, RETIRA_O_ACRESCIMO, SEM_EFEITO_NO_RESULTADO.");

            migrationBuilder.AlterColumn<string>(
                name: "consequencia_da_falta_de_envio",
                schema: "selecao",
                table: "formularios_processo",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true,
                comment: "Consequência própria da falta de envio do formulário pelo candidato, nula quando o edital não a declara. Códigos: ELIMINA_DO_PROCESSO, RETIRA_A_MODALIDADE, RETIRA_O_ACRESCIMO.",
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldNullable: true,
                oldComment: "Consequência própria da falta de envio do formulário pelo candidato, nula quando o edital não a declara. Códigos: ELIMINA_DO_PROCESSO, RETIRA_A_MODALIDADE, RETIRA_O_ACRESCIMO, SEM_EFEITO_NO_RESULTADO.");

            migrationBuilder.AlterColumn<string>(
                name: "consequencia_do_descumprimento",
                schema: "selecao",
                table: "documentos_exigidos",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true,
                comment: "O que acontece com o candidato quando o documento é indeferido; vazio quando a exigência não determina resultado. Códigos: ELIMINA_DO_PROCESSO, RETIRA_A_MODALIDADE, RETIRA_O_ACRESCIMO.",
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldNullable: true,
                oldComment: "O que acontece com o candidato quando o documento não é enviado ou é indeferido; vazio quando não declarado. Códigos: ELIMINA_DO_PROCESSO, RETIRA_A_MODALIDADE, RETIRA_O_ACRESCIMO, SEM_EFEITO_NO_RESULTADO.");

            migrationBuilder.AlterColumn<string>(
                name: "consequencia_da_ausencia",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true,
                comment: "Consequência própria da ausência do candidato à banca. Códigos: ELIMINA_DO_PROCESSO, RETIRA_A_MODALIDADE, RETIRA_O_ACRESCIMO.",
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldNullable: true,
                oldComment: "Consequência própria da ausência do candidato à banca. Códigos: ELIMINA_DO_PROCESSO, RETIRA_A_MODALIDADE, RETIRA_O_ACRESCIMO, SEM_EFEITO_NO_RESULTADO.");

            migrationBuilder.AlterColumn<string>(
                name: "consequencia_da_ausencia",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true,
                comment: "Consequência própria da ausência do candidato à banca. Códigos: ELIMINA_DO_PROCESSO, RETIRA_A_MODALIDADE, RETIRA_O_ACRESCIMO.",
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldNullable: true,
                oldComment: "Consequência própria da ausência do candidato à banca. Códigos: ELIMINA_DO_PROCESSO, RETIRA_A_MODALIDADE, RETIRA_O_ACRESCIMO, SEM_EFEITO_NO_RESULTADO.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_regras_de_comprovacao_consequencia_do_descumprimento",
                schema: "selecao",
                table: "regras_de_comprovacao",
                sql: "consequencia_do_descumprimento IS NULL OR consequencia_do_descumprimento IN ('ELIMINA_DO_PROCESSO', 'RETIRA_A_MODALIDADE', 'RETIRA_O_ACRESCIMO')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_formularios_processo_consequencia_da_falta_de_envio",
                schema: "selecao",
                table: "formularios_processo",
                sql: "consequencia_da_falta_de_envio IS NULL OR consequencia_da_falta_de_envio IN ('ELIMINA_DO_PROCESSO', 'RETIRA_A_MODALIDADE', 'RETIRA_O_ACRESCIMO')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_documentos_exigidos_consequencia_do_descumprimento",
                schema: "selecao",
                table: "documentos_exigidos",
                sql: "consequencia_do_descumprimento IS NULL OR consequencia_do_descumprimento IN ('ELIMINA_DO_PROCESSO', 'RETIRA_A_MODALIDADE', 'RETIRA_O_ACRESCIMO')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_requeridas_consequencia_da_ausencia",
                schema: "selecao",
                table: "bancas_requeridas",
                sql: "consequencia_da_ausencia IS NULL OR consequencia_da_ausencia IN ('ELIMINA_DO_PROCESSO', 'RETIRA_A_MODALIDADE', 'RETIRA_O_ACRESCIMO')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_da_etapa_consequencia_da_ausencia",
                schema: "selecao",
                table: "bancas_da_etapa",
                sql: "consequencia_da_ausencia IS NULL OR consequencia_da_ausencia IN ('ELIMINA_DO_PROCESSO', 'RETIRA_A_MODALIDADE', 'RETIRA_O_ACRESCIMO')");
        }
    }
}
